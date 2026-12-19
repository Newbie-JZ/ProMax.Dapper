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

/// <summary>
/// 打开连接后执行的 PRAGMA；取值写入前会做白名单校验，杜绝注入。
/// </summary>
public sealed class SqlitePragmasOptions
{
    /// <summary>日志模式，默认 WAL（读写并发更优）。可选 DELETE / TRUNCATE / PERSIST / MEMORY / WAL / OFF。</summary>
    public string JournalMode { get; set; } = "WAL";

    /// <summary>同步级别，默认 NORMAL。可选 OFF / NORMAL / FULL / EXTRA。</summary>
    public string Synchronous { get; set; } = "NORMAL";

    /// <summary>忙等待超时（毫秒），默认 5000。</summary>
    public int BusyTimeoutMs { get; set; } = 5000;

    /// <summary>是否启用外键约束，默认 true。</summary>
    public bool ForeignKeys { get; set; } = true;

    /// <summary>是否启用临时表落内存，默认 true。</summary>
    public bool TempStoreMemory { get; set; } = true;
}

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
