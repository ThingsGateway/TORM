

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
    public override async Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (_splitTableEnabled)
            return await base.ExecuteAsync(cancellationToken).ConfigureAwait(false);
        if (!_entities.Any())
            return 0;

        if (!CanUseNativeUpsert())
            return await base.ExecuteAsync(cancellationToken).ConfigureAwait(false);

        var insertColumns = GetInsertColumns();
        var updateColumns = GetUpdateColumns(insertColumns);
        var conflictColumns = GetWhereColumns();
        var effectiveEntityInfo = GetEffectiveEntityInfo();
        var entityList = _entities;

        int totalAffected = 0;
        var sql = _dbProvider.SqlBuilder.BuildUpsert(effectiveEntityInfo, insertColumns, updateColumns, conflictColumns, 1);

        var paramNames = PreBuildParamNames(insertColumns, "_0");

        bool ownTransaction = _ado.Transaction == null;
        if (ownTransaction)
            await _ado.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var connection = await _ado.GetOpenedConnectionAsync(cancellationToken).ConfigureAwait(false);
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.Transaction = _ado.Transaction;

            var dbParameters = new SqliteParameter[insertColumns.Length];
            for (int i = 0; i < insertColumns.Length; i++)
            {
                var col = insertColumns[i];
                var sqliteType = Enum.Parse<SqliteType>(_dbProvider.DbBind.GetDbTypeName(col.PropertyType), true);
                dbParameters[i] = (SqliteParameter)_dbProvider.CreateParameter(paramNames[i], sqliteType);
            }
            command.Parameters.Clear();
            command.Parameters.AddRange(dbParameters);

            foreach (var entity in entityList)
            {
                for (int i = 0; i < insertColumns.Length; i++)
                {
                    var col = insertColumns[i];
                    dbParameters[i].Value = GetConvertedValue(entity, col) ?? DBNull.Value;
                }
                totalAffected += await _ado.ExecuteNonQueryAsync(command, dbParameters, cancellationToken).ConfigureAwait(false);
            }

            if (ownTransaction)
                await _ado.CommitTransactionAsync(cancellationToken).ConfigureAwait(false);
            return totalAffected;
        }
        catch
        {
            if (ownTransaction && _ado.Transaction != null)
                await _ado.RollbackTransactionAsync(CancellationToken.None).ConfigureAwait(false);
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
