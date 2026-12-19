namespace Dapper.ProMax.Abstractions;

/// <summary>连接角色：主库或只读副本。</summary>
public enum ConnectionRole
{
    /// <summary>主库（读写）。</summary>
    Primary,

    /// <summary>只读副本。</summary>
    Replica
}

/// <summary>
/// 显式连接路由：不做 SQL 文本自动判定，只按命令标记与配置决定。
/// </summary>
public interface IConnectionRouter
{
    /// <summary>解析命令应使用的连接角色。</summary>
    /// <param name="cmd">命令描述。</param>
    /// <returns>连接角色；未配置副本时始终返回 <see cref="ConnectionRole.Primary"/>。</returns>
    ConnectionRole Resolve(CommandSpec cmd);
}
