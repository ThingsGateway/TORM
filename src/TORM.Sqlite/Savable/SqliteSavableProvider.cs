

using Microsoft.Data.Sqlite;

namespace TORM;

/// <summary>
/// SQLite插入或更新操作，优化性能：复用command/SQL/参数
/// </summary>
public class SqliteSavableProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : SavableProvider<T> where T : class
{
    /// <summary>
    /// 构造函数
    /// </summary>
    public SqliteSavableProvider(AdoProvider ado, IDbProvider dbProvider, IEnumerable<T> entities) : base(ado, dbProvider, entities) { }

    /// <inheritdoc/>
    /// <remarks>输入只消费一次；达到原生批次门槛的集合复用原生语句，其余使用驱动命令，所有写入仍遵守既有的 UPSERT 事务边界。</remarks>
    public override async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (_splitTableEnabled)
            return await base.ExecuteAsync(cancellationToken).ConfigureAwait(false);
        if (!CanUseNativeUpsert())
            return await base.ExecuteAsync(cancellationToken).ConfigureAwait(false);

        var insertColumns = GetInsertColumns();
        var updateColumns = GetUpdateColumns(insertColumns);
        var conflictColumns = GetWhereColumns();
        var effectiveEntityInfo = GetEffectiveEntityInfo();
        var entityList = _entities;
        var useNative = entityList.TryGetNonEnumeratedCount(out var count) && count >= SqliteNativeBatchCommand.MinimumBatchSize;
        using var entities = entityList.GetEnumerator();
        if (!entities.MoveNext())
            return 0;

        int totalAffected = 0;
        var sql = _dbProvider.SqlBuilder.BuildUpsert(effectiveEntityInfo, insertColumns, updateColumns, conflictColumns, 1);

        var paramNames = PreBuildParamNames(insertColumns, "_0");

        bool ownTransaction = _ado.Transaction == null;
        if (ownTransaction)
            await _ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var connection = await _ado.GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            using System.Data.Common.DbCommand command = useNative
                ? new SqliteNativeBatchCommand(connection)
                : new SqliteCommand(null, (SqliteConnection)connection);
            command.CommandText = sql;
            command.Transaction = _ado.Transaction;

            var dbParameters = new SqliteParameter[insertColumns.Length];
            for (int i = 0; i < insertColumns.Length; i++)
            {
                var col = insertColumns[i];
                var sqliteType = Enum.Parse<SqliteType>(_dbProvider.DbBind.GetDbTypeName(col.PropertyType), true);
                dbParameters[i] = SqliteNativeBatchCommand.CreateBatchParameter(command, _dbProvider, paramNames[i], sqliteType);
            }
            command.Parameters.Clear();
            command.Parameters.AddRange(dbParameters);

            do
            {
                var entity = entities.Current;
                for (int i = 0; i < insertColumns.Length; i++)
                {
                    var col = insertColumns[i];
                    dbParameters[i].Value = GetConvertedValue(entity, col) ?? DBNull.Value;
                }
                totalAffected += await _ado.ExecuteNonQueryAsync(command, dbParameters, cancellationToken).ConfigureAwait(false);
            }
            while (entities.MoveNext());

            if (ownTransaction)
                await _ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
            return totalAffected;
        }
        catch
        {
            if (ownTransaction && _ado.Transaction != null)
                await SqliteWriteTransaction.RollbackAfterFailureAsync(_ado).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// 预构建参数名称
    /// </summary>
    /// <param name="columns">列信息列表</param>
    /// <param name="prefix">前缀</param>
    /// <returns>参数名称数组</returns>
    protected string[] PreBuildParamNames(IReadOnlyList<EntityColumnInfo> columns, string? prefix = "")
    {
        var names = new string[columns.Count];
        var paramPrefix = _dbProvider.ParameterPrefix;
        for (int i = 0; i < columns.Count; i++)
            names[i] = string.Concat(paramPrefix, columns[i].ColumnName, prefix);
        return names;
    }
}
