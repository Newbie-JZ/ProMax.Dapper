namespace ProMax.Dapper.Abstractions;

/// <summary>
/// 工作单元：管理环境会话、事务边界与提交后回调队列。
/// </summary>
public interface IUnitOfWork : IAsyncDisposable, IDisposable
{
    /// <summary>当前环境会话；无环境事务时返回作用域级的非事务会话。</summary>
    IDbSession Current { get; }

    /// <summary>按传播行为开启一个事务作用域。</summary>
    /// <param name="options">事务选项；为空时用默认选项。</param>
    /// <returns>可提交/回滚/异步释放的作用域。</returns>
    IUnitOfWorkScope Begin(TransactionOptions? options = null);

    /// <summary>在一个工作单元内执行异步任务，成功提交、异常回滚，整单元可重试。</summary>
    /// <typeparam name="TResult">任务结果类型。</typeparam>
    /// <param name="work">业务工作。</param>
    /// <param name="options">事务选项。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>业务结果。</returns>
    Task<TResult> InTransactionAsync<TResult>(
        Func<Task<TResult>> work, TransactionOptions? options = null, CancellationToken ct = default);

    /// <summary>泛型事务便利重载（ct 在第二位，对齐 IEduDb 等宿主契约）。</summary>
    /// <param name="work">业务工作。</param>
    /// <param name="ct">取消令牌。</param>
    Task<TResult> InTransactionAsync<TResult>(Func<Task<TResult>> work, CancellationToken ct)
        => InTransactionAsync(work, null, ct);

    /// <summary>无返回值的工作单元便利重载（委托泛型版本）。</summary>
    /// <param name="work">业务工作。</param>
    /// <param name="ct">取消令牌。</param>
    async Task InTransactionAsync(Func<Task> work, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        await InTransactionAsync(async () => { await work().ConfigureAwait(false); return true; }, null, ct)
            .ConfigureAwait(false);
    }

    /// <summary>登记提交后回调；无环境事务时立即执行。</summary>
    /// <param name="callback">提交成功后执行的回调。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>登记完成（或立即执行完成）。</returns>
    Task AfterCommitAsync(Func<CancellationToken, Task> callback, CancellationToken ct = default);
}
