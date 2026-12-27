namespace ProMax.Dapper.Transactions;

/// <summary>
/// 整单元重试策略：只重试最外层工作单元，绝不重试事务内单条命令。
/// </summary>
public interface IRetryPolicy
{
    /// <summary>同步执行并按需重试。</summary>
    /// <typeparam name="TResult">结果类型。</typeparam>
    /// <param name="operation">工作单元。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>结果。</returns>
    TResult Execute<TResult>(Func<TResult> operation, CancellationToken ct = default);

    /// <summary>异步执行并按需重试。</summary>
    /// <typeparam name="TResult">结果类型。</typeparam>
    /// <param name="operation">工作单元。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>结果。</returns>
    Task<TResult> ExecuteAsync<TResult>(Func<Task<TResult>> operation, CancellationToken ct = default);
}
