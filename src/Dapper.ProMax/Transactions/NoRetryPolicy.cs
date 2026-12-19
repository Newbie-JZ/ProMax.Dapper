namespace Dapper.ProMax.Transactions;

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
