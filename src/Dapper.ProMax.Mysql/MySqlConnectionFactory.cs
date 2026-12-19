using System.Data;
using Dapper.ProMax.Abstractions;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Observability;
using Dapper.ProMax.Session;
using Microsoft.Extensions.Options;
using MySqlConnector;

namespace Dapper.ProMax.Mysql;

/// <summary>
/// MySQL 专项连接工厂：在主库连接路由基础上，补全推荐连接串参数（连接池 / 用户变量 / 字符集等）。
/// 用户连接串中已显式给出的键不被覆盖。
/// </summary>
public sealed class MySqlConnectionFactory : IConnectionFactory
{
    private readonly IOptions<DapperExtensionsOptions> _options;
    private readonly IOptions<MySqlProviderOptions> _tuning;
    private readonly SlowQueryOptions _slowOptions;
    private readonly ISlowQuerySink _sink;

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
        var raw = CreateMySql(role);
        return _slowOptions.Enabled ? new ProfiledDbConnection(raw, _slowOptions, _sink) : raw;
    }

    /// <inheritdoc />
    public MySqlConnection CreateMySql(ConnectionRole role = ConnectionRole.Primary)
    {
        var strings = _options.Value.ConnectionStrings;
        var value = role == ConnectionRole.Replica && strings.HasReplica()
            ? strings.Replica
            : strings.Primary;
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException("Dapper.ProMax.Mysql 未配置主库连接串（ConnectionStrings.Primary 必填）。");
        }
        return new MySqlConnection(Tune(value));
    }

    /// <summary>
    /// 对连接串补全推荐参数；已显式给出的键保持不变。
    /// </summary>
    /// <param name="connectionString">用户连接串。</param>
    /// <returns>补全后的连接串。</returns>
    public string Tune(string connectionString)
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

    private static void SetIfAbsent<T>(MySqlConnectionStringBuilder builder, string key, T value)
    {
        if (builder.ContainsKey(key)) return;
        builder[key] = value;
    }
}
