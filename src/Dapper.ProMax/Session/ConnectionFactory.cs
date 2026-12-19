using System.Data;
using Dapper.ProMax.Abstractions;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Observability;
using Microsoft.Extensions.Options;
using MySqlConnector;

namespace Dapper.ProMax.Session;

/// <summary>
/// 连接工厂：按角色创建连接，未配置副本时回落主库（D11）。
/// </summary>
public interface IConnectionFactory
{
    /// <summary>是否配置了只读副本。</summary>
    bool HasReplica { get; }

    /// <summary>按角色创建连接（慢查询开启时返回装饰后的连接）。</summary>
    /// <param name="role">连接角色。</param>
    /// <returns>未打开的连接。</returns>
    IDbConnection Create(ConnectionRole role = ConnectionRole.Primary);

    /// <summary>创建原始 MySQL 连接（批量 LOAD DATA 需要具体类型）。</summary>
    /// <param name="role">连接角色。</param>
    /// <returns>未打开的 MySQL 连接。</returns>
    MySqlConnection CreateMySql(ConnectionRole role = ConnectionRole.Primary);
}

/// <summary>
/// 显式路由：按命令标记与配置决定角色，未配副本时回落主库。
/// </summary>
internal sealed class ConnectionRouter : IConnectionRouter
{
    private readonly IConnectionFactory _factory;

    public ConnectionRouter(IConnectionFactory factory) => _factory = factory;

    public ConnectionRole Resolve(CommandSpec cmd) =>
        cmd.PreferReplica && _factory.HasReplica ? ConnectionRole.Replica : ConnectionRole.Primary;
}

/// <summary>
/// 基于 MySqlConnector 的连接工厂实现。
/// </summary>
public sealed class ConnectionFactory : IConnectionFactory
{
    private readonly IOptions<DapperExtensionsOptions> _options;
    private readonly SlowQueryOptions _slowOptions;
    private readonly ISlowQuerySink _sink;

    /// <summary>创建连接工厂。</summary>
    /// <param name="options">注册选项。</param>
    /// <param name="slowOptions">慢查询运行时选项。</param>
    /// <param name="sink">慢查询输出。</param>
    public ConnectionFactory(
        IOptions<DapperExtensionsOptions> options,
        SlowQueryOptions slowOptions,
        ISlowQuerySink sink)
    {
        _options = options;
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
            throw new InvalidOperationException("Dapper.ProMax 未配置主库连接串（ConnectionStrings.Primary 必填）。");
        }
        return new MySqlConnection(value);
    }
}
