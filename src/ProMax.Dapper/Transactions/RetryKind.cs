namespace ProMax.Dapper.Transactions;

/// <summary>重试策略种类。</summary>
public enum RetryKind
{
    /// <summary>不重试（默认）。</summary>
    None,

    /// <summary>固定次数指数退避重试。</summary>
    Exponential
}
