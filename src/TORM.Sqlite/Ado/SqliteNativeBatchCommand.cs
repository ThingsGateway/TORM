using Microsoft.Data.Sqlite;

using SQLitePCL;

using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace TORM;

/// <summary>为生成的单条批量写入 SQL 复用原生预备语句，命令及事务仍由既有 ADO 调用链持有。</summary>
internal sealed class SqliteNativeBatchCommand : SqliteCommand
{
    /// <summary>已知至少十六行的批次才摊销原生预备和绑定计划成本，小批次及未知规模继续使用驱动命令。</summary>
    internal const int MinimumBatchSize = 16;

    /// <summary>当前驱动的日期开关由驱动解释，非默认配置不进入原生快速分支。</summary>
    private static readonly bool DriverDateMode = AppContext.TryGetSwitch("Microsoft.Data.Sqlite.Pre10TimeZoneHandling", out var enabled) && enabled;
    /// <summary>语句只属于当前命令，连接关闭、替换、文本变化或命令释放时立即结束其生命周期。</summary>
    private sqlite3_stmt? _statement;
    /// <summary>绑定计划仅持有当前参数，不把行值或池化数据延长到批次之外。</summary>
    private ParameterSlot[]? _slots;
    /// <summary>复用驱动空语句逐行核验其内部事务状态，不发送额外查询或复制隐藏状态。</summary>
    private SqliteCommand? _validationCommand;
    /// <summary>非单条写入形态由驱动执行，避免重复实现查询和多语句合同。</summary>
    private bool _managedOnly;
    /// <summary>释放后的命令不能重新创建原生资源。</summary>
    private bool _disposed;

    /// <summary>只接收 SQLite 连接，沿用驱动公开的连接登记和参数集合行为。</summary>
    internal SqliteNativeBatchCommand(DbConnection connection)
    {
        Connection = (SqliteConnection)connection;
    }

    /// <summary>仅默认 SQLite 提供程序的原生批次需要记录显式长度，其余命令和自定义提供程序保留自身参数工厂。</summary>
    internal static SqliteParameter CreateBatchParameter(DbCommand command, IDbProvider provider, string name, object value)
        => command is SqliteNativeBatchCommand && provider is SqliteProvider
            ? new SqliteNativeParameter(name, value)
            : (SqliteParameter)provider.CreateParameter(name, value);

    /// <summary>文本替换会使原生 SQL 和参数序号同时失效，不能复用旧计划。</summary>
    [AllowNull]
    public override string CommandText
    {
        get => base.CommandText;
        set
        {
            if (base.CommandText != value) ReleaseNative();
            base.CommandText = value;
        }
    }

    /// <summary>原生语句不跨连接或连接池租约，公开属性仍保持 SqliteCommand 的类型。</summary>
    public override SqliteConnection? Connection
    {
        get => base.Connection;
        set
        {
            if (!ReferenceEquals(base.Connection, value))
            {
                ReleaseNative();
                base.Connection = value;
            }
        }
    }

    /// <summary>批次命令的参数保留驱动所有公开成员，并明确记录截断设置。</summary>
    protected override DbParameter CreateDbParameter() => new SqliteNativeParameter(string.Empty, DBNull.Value);

    /// <summary>保留驱动的同步执行特征；异步入口由 DbCommand 检查取消后调用本方法。</summary>
    public override int ExecuteNonQuery()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (DriverDateMode || _managedOnly || DataReader != null) return base.ExecuteNonQuery();
        var currentBindings = HasCurrentBindings();
        if (!currentBindings)
            for (var index = 0; index < Parameters.Count; index++)
                if (Parameters[index] is not SqliteNativeParameter) return base.ExecuteNonQuery();
        ValidateConnectionAndTransaction();
        if (!PrepareNative()) return base.ExecuteNonQuery();
        if (!currentBindings) EnsureBindings();
        var statement = _statement!;
        var handle = Connection!.Handle!;
        try
        {
            foreach (var slot in _slots!)
                if (slot.Index != 0) SqliteNativeValueBinder.Bind(statement, handle, slot.Index, slot.Parameter);
            var totalBefore = raw.sqlite3_total_changes(handle);
            var timer = Stopwatch.GetTimestamp();
            int result;
            while (IsBusy(result = raw.sqlite3_step(statement)))
            {
                if (TimedOut(timer)) break;
                raw.sqlite3_reset(statement);
                Thread.Sleep(150);
            }
            SqliteException.ThrowExceptionForRC(result, handle);
            if (result != raw.SQLITE_DONE) throw new InvalidOperationException("A generated SQLite write must finish without returning rows.");
            var changes = unchecked(raw.sqlite3_total_changes(handle) - totalBefore);
            return changes > 0 ? raw.sqlite3_changes(handle) : 0;
        }
        finally
        {
            raw.sqlite3_reset(statement);
            raw.sqlite3_clear_bindings(statement);
        }
    }

    /// <summary>由驱动公开的空语句执行逐行核验真实事务身份及外部回滚状态，不推测其内部字段。</summary>
    private void ValidateConnectionAndTransaction()
    {
        if (Connection?.State != ConnectionState.Open) throw new InvalidOperationException("An open SQLite connection is required.");
        _validationCommand ??= new SqliteCommand(" ", Connection);
        _validationCommand.Transaction = Transaction;
        _validationCommand.CommandTimeout = CommandTimeout;
        _validationCommand.ExecuteNonQuery();
    }

    /// <summary>SQL 仅准备一次；多语句、返回结果或空语句交由完整驱动处理，避免削弱其公开合同。</summary>
    private bool PrepareNative()
    {
        if (_statement != null) return true;
        var bytes = Encoding.UTF8.GetBytes(CommandText + "\0");
        var timer = Stopwatch.GetTimestamp();
        sqlite3_stmt statement;
        ReadOnlySpan<byte> tail;
        int result;
        while (IsBusy(result = raw.sqlite3_prepare_v2(Connection!.Handle, bytes, out statement, out tail)))
        {
            statement?.Dispose();
            if (TimedOut(timer)) break;
            Thread.Sleep(150);
        }
        try
        {
            SqliteException.ThrowExceptionForRC(result, Connection!.Handle);
            var singleStatement = true;
            foreach (var item in tail)
                if (item is not (0 or 9 or 10 or 13 or 32 or 59)) singleStatement = false;
            if (statement.IsInvalid || !singleStatement || raw.sqlite3_column_count(statement) != 0)
            {
                _managedOnly = true;
                statement.Dispose();
                return false;
            }
            _statement = statement;
            return true;
        }
        catch
        {
            statement?.Dispose();
            throw;
        }
    }

    /// <summary>稳定参数的引用已经证明其类型，逐行只核对身份与名称，不再重复扫描同一参数的运行时类型。</summary>
    private bool HasCurrentBindings()
    {
        if (_slots == null || _slots.Length != Parameters.Count) return false;
        for (var index = 0; index < _slots.Length; index++)
            if (!ReferenceEquals(_slots[index].Parameter, Parameters[index]) || _slots[index].Name != Parameters[index].ParameterName) return false;
        return true;
    }

    /// <summary>参数身份、顺序或名称变化时重建序号，逐行绑定读取当前值、类型与长度。</summary>
    private void EnsureBindings()
    {
        var slots = new ParameterSlot[Parameters.Count];
        var bound = 0;
        for (var index = 0; index < Parameters.Count; index++)
        {
            var parameter = (SqliteNativeParameter)Parameters[index];
            var name = parameter.ParameterName;
            if (string.IsNullOrEmpty(name)) throw new InvalidOperationException("ParameterName must be set.");
            var ordinal = FindIndex(name);
            if (ordinal != 0) bound++;
            slots[index] = new(parameter, name, ordinal);
        }
        if (bound != raw.sqlite3_bind_parameter_count(_statement!)) throw new InvalidOperationException("Values must be provided for every SQLite parameter.");
        _slots = slots;
    }

    /// <summary>名称查找只在计划建立时编码，缺省前缀的歧义按驱动规则拒绝。</summary>
    private int FindIndex(string name)
    {
        var index = raw.sqlite3_bind_parameter_index(_statement!, name);
        if (index != 0 || name[0] is '@' or '$' or ':') return index;
        foreach (var prefix in "@$:")
        {
            var next = raw.sqlite3_bind_parameter_index(_statement!, prefix + name);
            if (next == 0) continue;
            if (index != 0) throw new InvalidOperationException("The SQLite parameter name is ambiguous.");
            index = next;
        }
        return index;
    }

    /// <summary>锁重试与驱动使用相同的 busy/locked 分类及命令超时预算。</summary>
    private static bool IsBusy(int code) => code == raw.SQLITE_LOCKED || code == raw.SQLITE_BUSY || code == raw.SQLITE_LOCKED_SHAREDCACHE;

    /// <summary>零超时表示无限等待，其余预算使用单调时钟，不创建计时器对象。</summary>
    private bool TimedOut(long start) => CommandTimeout != 0 && Stopwatch.GetElapsedTime(start).TotalMilliseconds >= CommandTimeout * 1000L;

    /// <summary>同时释放语句和绑定引用，使异常、连接替换及最终释放使用同一收尾路径。</summary>
    private void ReleaseNative()
    {
        _statement?.Dispose();
        _statement = null;
        _slots = null;
        _validationCommand?.Dispose();
        _validationCommand = null;
        _managedOnly = false;
    }

    /// <summary>连接关闭会通过驱动命令登记调用本方法；先 finalize 自有语句，再执行驱动释放。</summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            ReleaseNative();
        }
        base.Dispose(disposing);
    }

    /// <summary>一个绑定槽只保存稳定参数描述，不复制其当前值。</summary>
    private readonly record struct ParameterSlot(SqliteNativeParameter Parameter, string Name, int Index);
}
