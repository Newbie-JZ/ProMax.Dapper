using System.Data;
using ProMax.Dapper.Abstractions;
using ProMax.Dapper.DependencyInjection;
using ProMax.Dapper.Observability;
using ProMax.Dapper.Session;
using Microsoft.Extensions.Options;
using Npgsql;

namespace ProMax.Dapper.PostgreSql;

/// <summary>
/// PostgreSQL 专项连接工厂：继承基类获得连接串选择与慢查询装饰，
/// 并补全推荐连接串参数（连接池 / SSL / 应用名 / 时区）。
/// </summary>
public sealed class PostgreSqlConnectionFactory : ConnectionFactoryBase
{
    private readonly IOptions<PostgreSqlProviderOptions> _tuning;

    /// <summary>创建连接工厂。</summary>
    /// <param name="options">注册选项。</param>
    /// <param name="tuning">PostgreSQL 调优选项。</param>
    /// <param name="slowOptions">慢查询运行时选项。</param>
    /// <param name="sink">慢查询输出。</param>
    public PostgreSqlConnectionFactory(
        IOptions<DapperExtensionsOptions> options,
        IOptions<PostgreSqlProviderOptions> tuning,
        SlowQueryOptions slowOptions,
        ISlowQuerySink sink)
        : base(options, slowOptions, sink, "ProMax.Dapper.PostgreSql") => _tuning = tuning;

    /// <summary>创建调优后的 Npgsql 连接。</summary>
    /// <param name="role">连接角色。</param>
    /// <returns>未打开的连接。</returns>
    public NpgsqlConnection CreateNpgsql(ConnectionRole role = ConnectionRole.Primary) =>
        new(ResolveConnectionString(role));

    /// <inheritdoc />
    protected override IDbConnection CreateRaw(ConnectionRole role, string connectionString) =>
        new NpgsqlConnection(connectionString);

    /// <summary>对连接串补全推荐参数；已显式给出的键保持不变。</summary>
    /// <param name="connectionString">用户连接串。</param>
    /// <returns>补全后的连接串。</returns>
    public string Tune(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var t = _tuning.Value.Connection;
        // Npgsql 对部分键有内建默认值（如 Ssl Mode=Prefer），builder.ContainsKey 恒为 true，
        // 无法区分「用户显式写」与「内建默认」。用原始连接串关键字检测，确保安全默认值真正生效。
        SetIfAbsentRaw(builder, connectionString, "Pooling", t.Pooling);
        SetIfAbsentRaw(builder, connectionString, "Maximum Pool Size", t.MaximumPoolSize);
        if (t.MinimumPoolSize > 0) SetIfAbsentRaw(builder, connectionString, "Minimum Pool Size", t.MinimumPoolSize);
        SetIfAbsentRaw(builder, connectionString, "Ssl Mode", t.SslMode);
        SetIfAbsentRaw(builder, connectionString, "Application Name", t.ApplicationName);
        SetIfAbsentRaw(builder, connectionString, "Timezone", t.Timezone);
        SetIfAbsentRaw(builder, connectionString, "Timeout", t.Timeout);
        if (t.KeepAlive > 0) SetIfAbsentRaw(builder, connectionString, "Keepalive", t.KeepAlive);
        return builder.ConnectionString;
    }

    /// <inheritdoc />
    protected override string TuneCore(string connectionString) => Tune(connectionString);

    private static void SetIfAbsentRaw<T>(
        NpgsqlConnectionStringBuilder builder, string raw, string key, T value)
    {
        if (ContainsKeyword(raw, key)) return;
        builder[key] = value;
    }

    private static bool ContainsKeyword(string connectionString, string keyword)
    {
        var compact = keyword.Replace(" ", string.Empty);
        var normalized = connectionString.Replace(" ", string.Empty);
        return normalized.Contains(compact + "=", StringComparison.OrdinalIgnoreCase);
    }
}
