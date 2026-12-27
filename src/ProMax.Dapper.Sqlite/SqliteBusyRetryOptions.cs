namespace ProMax.Dapper.Sqlite;

/// <summary>
/// 单写者忙冲突重试：针对 SQLite 的 SQLITE_BUSY / SQLITE_LOCKED 做指数退避。
/// </summary>
public sealed class SqliteBusyRetryOptions
{
    /// <summary>是否启用忙冲突重试，默认 true。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>最大尝试次数（含首次），默认 5。</summary>
    public int MaxAttempts { get; set; } = 5;

    /// <summary>首次退避时长（毫秒），默认 20。</summary>
    public int BaseDelayMs { get; set; } = 20;
}
