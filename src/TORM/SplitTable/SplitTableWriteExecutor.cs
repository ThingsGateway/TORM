namespace TORM;

/// <summary>普通插入、返回标识及批量插入共用分组、初始化、租约和同库事务边界。</summary>
internal static class SplitTableWriteExecutor
{
    /// <summary>先准备全部物理表再开启自有事务，避免 MySQL 建表隐式提交拆开整批数据写入。</summary>
    internal static async Task<SplitTableWriteResult> ExecuteAsync<T>(EntityInfo info, AdoProvider ado,
        string baseName, IReadOnlyList<T> entities, ISplitTableService? timeService,
        IRowCountSplitTableService? rowService, CodeFirstBase? codeFirst,
        Func<IReadOnlyList<T>, string, CancellationToken, Task<SplitTableWriteResult>> execute,
        CancellationToken cancellationToken, Func<CancellationToken, Task<int>>? modifyExisting = null) where T : class
    {
        if (entities.Count == 0 && modifyExisting == null)
            return new SplitTableWriteResult(0, 0);
        var chunks = new List<SplitTableWriteChunk<T>>();
        var reservations = new List<IRowCountTableReservation>();
        var ownTransaction = false;
        var succeeded = false;
        SplitTableWriteCoordinator? coordination = null;
        try
        {
            if (rowService != null)
                coordination = await SplitTableWriteCoordinator.AcquireAsync(ado, baseName, cancellationToken).ConfigureAwait(false);
            var groups = timeService != null
                ? SplitTableHelper.GroupByTable(info, entities, timeService, baseName)
                : new Dictionary<string, List<T>> { [baseName] = entities.ToList() };
            foreach (var group in groups)
            {
                if (rowService != null)
                {
                    var leases = await rowService.ReserveTablesAsync(group.Key, group.Value.Count, ado, cancellationToken).ConfigureAwait(false)
                        ?? throw new InvalidOperationException("Split reservation service returned no allocation.");
                    reservations.AddRange(leases);
                    ValidateReservations(leases, group.Value.Count);
                    var offset = 0;
                    foreach (var lease in leases)
                    {
                        var data = group.Value.GetRange(offset, lease.Count);
                        chunks.Add(new SplitTableWriteChunk<T>(lease.TableName, data, lease));
                        offset += lease.Count;
                    }
                }
                else
                    chunks.Add(new SplitTableWriteChunk<T>(group.Key, group.Value, null));
            }
            foreach (var chunk in chunks)
                if (codeFirst != null)
                    await codeFirst.EnsureTableAsync(chunk.Table, info, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            ownTransaction = ado.Transaction == null && (chunks.Count > 0 || modifyExisting != null);
            if (ownTransaction)
                await ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            if (ado.Transaction != null)
                coordination?.Enlist(ado);
            var result = new SplitTableWriteResult(modifyExisting == null ? 0 : await modifyExisting(cancellationToken).ConfigureAwait(false), 0);
            foreach (var chunk in chunks)
            {
                chunk.Reservation?.Enlist(ado);
                var written = await execute(chunk.Entities, chunk.Table, cancellationToken).ConfigureAwait(false);
                chunk.Reservation?.Complete(written.Affected, ado);
                result = new SplitTableWriteResult(result.Affected + written.Affected, written.Identity);
            }
            if (ownTransaction)
                await ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
            succeeded = true;
            return result;
        }
        catch
        {
            if (ownTransaction && ado.Transaction != null)
                try { await ado.RollbackTransactionAsync(CancellationToken.None).ConfigureAwait(false); }
                catch (Exception rollbackError) { System.Diagnostics.Debug.WriteLine(rollbackError); }
            throw;
        }
        finally
        {
            Exception? cleanupError = null;
            foreach (var reservation in reservations)
            {
                try { reservation?.ReleasePending(); }
                catch (Exception error) { cleanupError ??= error; }
            }
            if (coordination != null)
            {
                try { await coordination.DisposeAsync().ConfigureAwait(false); }
                catch (Exception error) { cleanupError ??= error; }
            }
            if (succeeded && cleanupError != null)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(cleanupError).Throw();
        }
    }

    /// <summary>执行前核对完整分配，防止自定义服务少分配、重复租约或非法条数造成静默漏写。</summary>
    private static void ValidateReservations(IReadOnlyList<IRowCountTableReservation> reservations, int requested)
    {
        long allocated = 0;
        var seen = new HashSet<IRowCountTableReservation>(ReferenceEqualityComparer.Instance);
        foreach (var reservation in reservations)
        {
            if (reservation == null || string.IsNullOrWhiteSpace(reservation.TableName) || reservation.Count <= 0 || !seen.Add(reservation))
                throw new InvalidOperationException("Split reservation service returned an invalid allocation.");
            allocated += reservation.Count;
        }
        if (allocated != requested)
            throw new InvalidOperationException($"Split reservation service allocated {allocated} rows for {requested} inputs.");
    }
}

/// <summary>执行器需要的物理表、输入切片和可选容量租约。</summary>
internal sealed record SplitTableWriteChunk<T>(string Table, IReadOnlyList<T> Entities, IRowCountTableReservation? Reservation);

/// <summary>同时携带真实影响行数和最后一次写入的标识，两个插入入口共用路由。</summary>
internal readonly record struct SplitTableWriteResult(int Affected, long Identity);
