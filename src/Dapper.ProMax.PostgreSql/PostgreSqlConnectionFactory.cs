using System.Data;
using Dapper.ProMax.Abstractions;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Observability;
using Dapper.ProMax.Session;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Dapper.ProMax.PostgreSql;

/// <summary>
/// PostgreSQL 专项连接工厂：补全推荐连接串参数（连接池 / SSL / 应用名 / 时区），
/// 用户连接串中已显式给出的键不被覆盖。支持主/副本角色路由。
/// </summary>
public sealed class PostgreSqlConnectionFactory : IConnectionFactory
{
    private readonly IOptions<DapperExtensionsOptions> _options;
    private readonly IOptions<PostgreSqlProviderOptions> _tuning;
    private readonly SlowQueryOptions _slowOptions;
    private readonly ISlowQuerySink _sink;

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
    {
        _options = options;
        _tuning = tuning;
        _slowOptions = slowOptions;
        _sink = sink;
    }

    /// <inheritdoc />
    public bool HasReplica => _options.Value.ConnectionStrings.HasReplica();

    /// <inheritdoc />
    public IDbConnection Create(ConnectionRole role = ConnectionRole.Primary)
    {
        var raw = CreateNpgsql(role);
        return _slowOptions.Enabled ? new ProfiledDbConnection(raw, _slowOptions, _sink) : raw;
    }

    /// <summary>创建调优后的 Npgsql 连接。</summary>
    /// <param name="role">连接角色。</param>
    /// <returns>未打开的连接。</returns>
    public NpgsqlConnection CreateNpgsql(ConnectionRole role = ConnectionRole.Primary)
    {
        var strings = _options.Value.ConnectionStrings;
        var value = role == ConnectionRole.Replica && strings.HasReplica()
            ? strings.Replica
            : strings.Primary;
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException("Dapper.ProMax.PostgreSql 未配置主库连接串（ConnectionStrings.Primary 必填）。");
        }
        return new NpgsqlConnection(Tune(value));
    }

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
        return builder.ConnectionString;
    }

    private static void SetIfAbsentRaw<T>(
        NpgsqlConnectionStringBuilder builder, string raw, string key, T value)
    {
        if (ContainsKeyword(raw, key)) return;
        builder[key] = value;
    }

    private static bool ContainsKeyword(string connectionString, string keyword)
    {
        // 关键字可含空格（如 "Ssl Mode"），Npgsql 也接受无空格别名（"SslMode"）。
        var compact = keyword.Replace(" ", string.Empty);
        var normalized = connectionString.Replace(" ", string.Empty);
        return normalized.Contains(compact + "=", StringComparison.OrdinalIgnoreCase);
    }

}
