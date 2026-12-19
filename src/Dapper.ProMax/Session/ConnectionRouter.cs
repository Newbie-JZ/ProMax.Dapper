using System.Data;
using Dapper.ProMax.Abstractions;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Observability;
using Microsoft.Extensions.Options;
using MySqlConnector;

namespace Dapper.ProMax.Session;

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
