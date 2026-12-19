using System.Data;

namespace Dapper.ProMax.Abstractions;

/// <summary>
/// 当前会话：封装连接、事务与保存点栈，为查询/写入提供统一入口。
/// </summary>
public interface IDbSession : IAsyncDisposable
{
    /// <summary>当前是否存在环境事务（保存点也算事务上下文）。</summary>
    bool HasAmbientTransaction { get; }

    /// <summary>查询多行。</summary>
    /// <typeparam name="T">结果元素类型。</typeparam>
    /// <param name="cmd">命令描述。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>只读结果列表。</returns>
    Task<IReadOnlyList<T>> QueryAsync<T>(CommandSpec cmd, CancellationToken ct = default);

    /// <summary>查询首行或默认值。</summary>
    /// <typeparam name="T">结果类型。</typeparam>
    /// <param name="cmd">命令描述。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>首行或 <see langword="null"/>。</returns>
    Task<T?> QueryFirstOrDefaultAsync<T>(CommandSpec cmd, CancellationToken ct = default);

    /// <summary>执行非查询语句。</summary>
    /// <param name="cmd">命令描述。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>受影响行数。</returns>
    Task<int> ExecuteAsync(CommandSpec cmd, CancellationToken ct = default);

    /// <summary>执行标量查询。</summary>
    /// <typeparam name="TResult">标量类型。</typeparam>
    /// <param name="cmd">命令描述。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>标量结果。</returns>
    Task<TResult> ExecuteScalarAsync<TResult>(CommandSpec cmd, CancellationToken ct = default);
}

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
