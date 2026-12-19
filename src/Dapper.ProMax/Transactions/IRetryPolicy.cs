namespace Dapper.ProMax.Transactions;

/// <summary>重试策略种类。</summary>
public enum RetryKind
{
    /// <summary>不重试（默认）。</summary>
    None,

    /// <summary>固定次数指数退避重试。</summary>
    Exponential
}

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

/// <summary>不重试策略（默认）。</summary>
public sealed class NoRetryPolicy : IRetryPolicy
{
    /// <inheritdoc />
    public TResult Execute<TResult>(Func<TResult> operation, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return operation();
    }

    /// <inheritdoc />
    public async Task<TResult> ExecuteAsync<TResult>(Func<Task<TResult>> operation, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return await operation().ConfigureAwait(false);
    }
}

/// <summary>
/// 自研指数退避重试（不引入 Polly）：<c>delay = BaseDelayMs * 2^(attempt-1)</c>。
/// </summary>
public sealed class ExponentialRetryPolicy : IRetryPolicy
{
    private readonly int _maxAttempts;
    private readonly TimeSpan _baseDelay;
    private readonly Func<Exception, bool> _isTransient;

    /// <summary>创建指数退避策略。</summary>
    /// <param name="maxAttempts">最大尝试次数（含首次），至少 1。</param>
    /// <param name="baseDelay">首次退避时长。</param>
    /// <param name="isTransient">判断异常是否可重试；为空时所有异常都重试。</param>
    public ExponentialRetryPolicy(
        int maxAttempts = 3,
        TimeSpan? baseDelay = null,
        Func<Exception, bool>? isTransient = null)
    {
        _maxAttempts = Math.Max(1, maxAttempts);
        _baseDelay = baseDelay ?? TimeSpan.FromMilliseconds(100);
        _isTransient = isTransient ?? (_ => true);
    }

    /// <inheritdoc />
    public TResult Execute<TResult>(Func<TResult> operation, CancellationToken ct = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                return operation();
            }
            catch (Exception ex) when (attempt < _maxAttempts && _isTransient(ex))
            {
                Thread.Sleep(DelayFor(attempt));
            }
        }
    }

    /// <inheritdoc />
    public async Task<TResult> ExecuteAsync<TResult>(Func<Task<TResult>> operation, CancellationToken ct = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                return await operation().ConfigureAwait(false);
            }
            catch (Exception ex) when (attempt < _maxAttempts && _isTransient(ex))
            {
                await Task.Delay(DelayFor(attempt), ct).ConfigureAwait(false);
            }
        }
    }

    private TimeSpan DelayFor(int failedAttempt)
    {
        var multiplier = 1 << Math.Min(failedAttempt - 1, 10);
        return TimeSpan.FromMilliseconds(_baseDelay.TotalMilliseconds * multiplier);
    }
}
