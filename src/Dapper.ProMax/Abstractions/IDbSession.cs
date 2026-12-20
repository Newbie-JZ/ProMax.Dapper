using System.Data;

namespace Dapper.ProMax.Abstractions;

/// <summary>
/// 当前会话：封装连接、事务与保存点栈，为查询/写入提供统一入口。
/// </summary>
public interface IDbSession : IAsyncDisposable, IDisposable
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

    /// <summary>参数化查询多行（sql + 参数便利重载，内部构造 CommandSpec）。</summary>
    Task<IReadOnlyList<T>> QueryAsync<T>(string sql, object? parameters = null, CancellationToken ct = default)
        => QueryAsync<T>((CommandSpec)new CommandSpec(sql, parameters), ct);

    /// <summary>执行非查询语句（sql + 参数便利重载）。</summary>
    Task<int> ExecuteAsync(string sql, object? parameters = null, CancellationToken ct = default)
        => ExecuteAsync((CommandSpec)new CommandSpec(sql, parameters), ct);

    /// <summary>标量查询（sql + 参数便利重载）。</summary>
    Task<TResult> ExecuteScalarAsync<TResult>(string sql, object? parameters = null, CancellationToken ct = default)
        => ExecuteScalarAsync<TResult>((CommandSpec)new CommandSpec(sql, parameters), ct);
}
