namespace TGateway.Test.OrmTest;

/// <summary>在第二张表的准备入口失败，验证整批预留在任何数据写入前也能回收。</summary>
internal sealed class FailingSplitTableCodeFirst : CodeFirstBase
{
    /// <summary>只中断第二个准备调用，首表仍使用真实数据库初始化。</summary>
    private int _preparations;

    /// <summary>复用夹具的真实连接、方言和维护对象，不替换生产状态。</summary>
    internal FailingSplitTableCodeFirst(OrmClient db) : base(db.Ado, db.DbProvider, db.DbMaintenance!) { }

    /// <summary>准备失败发生于执行器的现有扩展契约，避免使用日志文本安排交错。</summary>
    public override Task EnsureTableAsync(string tableName, EntityInfo entityInfo, CancellationToken cancellationToken = default)
        => ++_preparations == 2
            ? Task.FromException(new InvalidOperationException("Physical table preparation interrupted."))
            : base.EnsureTableAsync(tableName, entityInfo, cancellationToken);
}
