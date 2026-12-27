using ProMax.Dapper.Abstractions;

namespace ProMax.Dapper.Session;

/// <summary>
/// 环境会话代理：优先用 AmbientSessionContext.Current（事务会话），无事务时用构造时传入的真实 fallback。
/// <para>不依赖 DI 解析，避免 IUnitOfWork ↔ IDbSession 循环依赖；由宿主注册时显式提供 fallback。</para>
/// <para>释放所有权：传入的 fallback 随本代理转移，本代理释放时会释放 fallback，作用域结束后不可继续使用。</para>
/// </summary>
public sealed class AmbientDbSession : IDbSession
{
    private readonly IDbSession _fallback;
    private readonly string _database;
    private int _disposed;

    /// <summary>
    /// 创建环境会话代理。
    /// </summary>
    /// <param name="fallback">无环境事务时使用的真实会话；其释放所有权随本代理转移。</param>
    /// <param name="database">数据库标识；为 <see langword="null"/> 时使用默认数据库。</param>
    /// <exception cref="ArgumentNullException">当 <paramref name="fallback"/> 为 <see langword="null"/> 时抛出。</exception>
    public AmbientDbSession(IDbSession fallback, DatabaseIdentity? database = null)
    {
        _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
        _database = database?.Name ?? AmbientSessionContext.DefaultDatabase;
    }

    private IDbSession Current => AmbientSessionContext.Get(_database)?.Session ?? _fallback;

    /// <summary>当前是否存在环境事务（保存点也算事务上下文）。</summary>
    public bool HasAmbientTransaction => Current.HasAmbientTransaction;

    /// <summary>查询多行。</summary>
    /// <typeparam name="T">结果元素类型。</typeparam>
    /// <param name="cmd">命令描述。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>只读结果列表。</returns>
    /// <exception cref="ObjectDisposedException">当代理或其 fallback 已释放时抛出。</exception>
    public Task<IReadOnlyList<T>> QueryAsync<T>(CommandSpec cmd, CancellationToken ct = default)
        => Current.QueryAsync<T>(cmd, ct);

    /// <summary>查询首行或默认值。</summary>
    /// <typeparam name="T">结果类型。</typeparam>
    /// <param name="cmd">命令描述。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>首行或 <see langword="null"/>。</returns>
    /// <exception cref="ObjectDisposedException">当代理或其 fallback 已释放时抛出。</exception>
    public Task<T?> QueryFirstOrDefaultAsync<T>(CommandSpec cmd, CancellationToken ct = default)
        => Current.QueryFirstOrDefaultAsync<T>(cmd, ct);

    /// <summary>执行非查询语句。</summary>
    /// <param name="cmd">命令描述。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>受影响行数。</returns>
    /// <exception cref="ObjectDisposedException">当代理或其 fallback 已释放时抛出。</exception>
    public Task<int> ExecuteAsync(CommandSpec cmd, CancellationToken ct = default)
        => Current.ExecuteAsync(cmd, ct);

    /// <summary>执行标量查询。</summary>
    /// <typeparam name="TResult">标量类型。</typeparam>
    /// <param name="cmd">命令描述。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>标量结果。</returns>
    /// <exception cref="ObjectDisposedException">当代理或其 fallback 已释放时抛出。</exception>
    public Task<TResult> ExecuteScalarAsync<TResult>(CommandSpec cmd, CancellationToken ct = default)
        => Current.ExecuteScalarAsync<TResult>(cmd, ct);

    /// <summary>
    /// 释放本代理及其持有的 fallback；重复调用或与 <see cref="DisposeAsync"/> 交替调用均幂等。
    /// 不触碰环境事务帧（其由 UnitOfWorkScope 负责释放）。
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _fallback.Dispose();
    }

    /// <summary>
    /// 异步释放本代理及其持有的 fallback；重复调用或与 <see cref="Dispose"/> 交替调用均幂等。
    /// 不触碰环境事务帧（其由 UnitOfWorkScope 负责释放）。
    /// </summary>
    /// <returns>表示释放完成的值任务。</returns>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        await _fallback.DisposeAsync().ConfigureAwait(false);
    }
}
