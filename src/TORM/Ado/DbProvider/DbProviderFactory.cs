

using System.Collections.Concurrent;

namespace TORM;

/// <summary>
/// 数据库提供程序工厂，支持运行时注册数据库提供程序。
/// 各数据库驱动包（如 TORM.Sqlite、TORM.MySql 等）在加载时自动注册对应的提供程序。
/// </summary>
public static class DbProviderFactory
{
    private static readonly ConcurrentDictionary<DatabaseType, Func<IDbProvider>> _registry = new();

    /// <summary>
    /// 注册数据库提供程序工厂方法。由各数据库驱动包在模块初始化时调用。
    /// </summary>
    /// <param name="dbType">数据库类型</param>
    /// <param name="factory">提供程序工厂方法</param>
    public static void Register(DatabaseType dbType, Func<IDbProvider> factory)
    {
        _registry[dbType] = factory;
    }

    /// <summary>
    /// 根据数据库类型创建对应的提供程序
    /// </summary>
    /// <exception cref="InvalidOperationException">当对应数据库驱动包未被引用时抛出</exception>
    /// <exception cref="ArgumentException">当数据库类型为 None 时抛出</exception>
    public static IDbProvider Create(DatabaseType dbType)
    {
        if (dbType == DatabaseType.None)
            throw new ArgumentException("Database type not specified, please set a valid DatabaseType in ConnectionConfig.");

        if (_registry.TryGetValue(dbType, out var factory))
            return factory();
        throw new InvalidOperationException(
            $"Provider for database type '{dbType}' not found." +
            "Please ensure the corresponding relational driver package is referenced, such as TORM.Sqlite, TORM.MySql, TORM.SqlServer or TORM.PostgreSql.");
    }
}
