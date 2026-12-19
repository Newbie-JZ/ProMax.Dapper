namespace Dapper.ProMax.DependencyInjection;

/// <summary>整单元重试配置。</summary>
public sealed class RetryOptions
{
    /// <summary>重试策略，默认不重试。</summary>
    public Transactions.RetryKind Kind { get; set; } = Transactions.RetryKind.None;

    /// <summary>最大尝试次数（含首次），默认 3。</summary>
    public int MaxAttempts { get; set; } = 3;

    /// <summary>指数退避基数（毫秒），默认 100。</summary>
    public int BaseDelayMs { get; set; } = 100;
}
