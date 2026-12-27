using System.Data;

namespace ProMax.Dapper.Abstractions;

/// <summary>
/// 会话的物理连接访问口：供批量执行器在同一事务内取连接/事务使用。
/// 由数据库专项 Provider 实现物理连接的特殊处理（LOAD DATA / PRAGMA 等）。
/// </summary>
public interface ISessionConnectionAccessor
{
    /// <summary>会话持有的物理连接。</summary>
    IDbConnection Connection { get; }

    /// <summary>当前事务（可能为空）。</summary>
    IDbTransaction? Transaction { get; }

    /// <summary>强制下一条命令走主库，应对“读己之写”；一次生效后自动复位。</summary>
    void ForcePrimaryOnce();
}
