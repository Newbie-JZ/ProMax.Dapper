namespace Dapper.ProMax.Sqlite;

/// <summary>
/// SQLite 专项选项：连接级 PRAGMA 与单写者重试策略。
/// </summary>
public sealed class SqliteProviderOptions
{
    /// <summary>连接级 PRAGMA 调优。</summary>
    public SqlitePragmasOptions Pragmas { get; } = new();

    /// <summary>SQLITE_BUSY / SQLITE_LOCKED 重试配置。</summary>
    public SqliteBusyRetryOptions BusyRetry { get; } = new();
}
