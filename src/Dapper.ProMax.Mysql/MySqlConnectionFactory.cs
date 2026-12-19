using System.Data;
using Dapper.ProMax.Abstractions;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Observability;
using Dapper.ProMax.Session;
using Microsoft.Extensions.Options;
using MySqlConnector;

namespace Dapper.ProMax.Mysql;

/// <summary>
/// MySQL 专项连接工厂：继承基类获得连接串选择与慢查询装饰，
/// 并补全推荐连接串参数（连接池 / 用户变量 / 字符集等）。
/// </summary>
public sealed class MySqlConnectionFactory : ConnectionFactoryBase
{
    private readonly IOptions<MySqlProviderOptions> _tuning;

    /// <summary>创建连接工厂。</summary>
    /// <param name="options">注册选项。</param>
    /// <param name="tuning">MySQL 调优选项。</param>
    /// <param name="slowOptions">慢查询运行时选项。</param>
    /// <param name="sink">慢查询输出。</param>
    public MySqlConnectionFactory(
        IOptions<DapperExtensionsOptions> options,
        IOptions<MySqlProviderOptions> tuning,
        SlowQueryOptions slowOptions,
        ISlowQuerySink sink)
        : base(options, slowOptions, sink, "Dapper.ProMax.Mysql") => _tuning = tuning;

    /// <summary>创建原始 MySQL 连接（批量 LOAD DATA 需要具体类型）。</summary>
    /// <param name="role">连接角色。</param>
    /// <returns>未打开的 MySQL 连接。</returns>
    public MySqlConnection CreateMySql(ConnectionRole role = ConnectionRole.Primary) =>
        new(ResolveConnectionString(role));

    /// <inheritdoc />
    protected override IDbConnection CreateRaw(ConnectionRole role, string connectionString) =>
        new MySqlConnection(connectionString);

    /// <inheritdoc />
    protected override string TuneCore(string connectionString)
    {
        var builder = new MySqlConnectionStringBuilder(connectionString);
        var t = _tuning.Value.Connection;
        SetIfAbsent(builder, "Pooling", t.Pooling);
        SetIfAbsent(builder, "MinimumPoolSize", t.MinimumPoolSize);
        SetIfAbsent(builder, "MaximumPoolSize", t.MaximumPoolSize);
        SetIfAbsent(builder, "AllowUserVariables", t.AllowUserVariables);
        SetIfAbsent(builder, "ConvertZeroDateTime", t.ConvertZeroDateTime);
        SetIfAbsent(builder, "CharacterSet", t.CharacterSet);
        SetIfAbsent(builder, "DefaultCommandTimeout", t.DefaultCommandTimeout);
        if (t.KeepAlive > 0) SetIfAbsent(builder, "KeepAlive", t.KeepAlive);
        return builder.ConnectionString;
    }

    /// <summary>对连接串补全推荐参数（公开供测试与宿主使用）。</summary>
    /// <param name="connectionString">用户连接串。</param>
    /// <returns>补全后的连接串。</returns>
    public string Tune(string connectionString) => TuneCore(connectionString);

    private static void SetIfAbsent<T>(MySqlConnectionStringBuilder builder, string key, T value)
    {
        if (builder.ContainsKey(key)) return;
        builder[key] = value;
    }
}
