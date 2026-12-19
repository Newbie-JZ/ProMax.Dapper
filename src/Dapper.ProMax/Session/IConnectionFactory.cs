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
}
