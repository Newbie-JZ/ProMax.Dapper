namespace Dapper.ProMax.DependencyInjection;

/// <summary>
/// 一处注册的配置根：<c>services.AddDapperProMax(o =&gt; { ... })</c>。
/// </summary>
public sealed class DapperExtensionsOptions
{
    /// <summary>连接串配置；Primary 必填，Replica 可选（未配置时回落主库）。</summary>
    public ConnectionStringsOptions ConnectionStrings { get; } = new();

    /// <summary>慢查询监控开关与阈值（默认 200ms）。</summary>
    public SlowQuerySettings SlowQuery { get; } = new();

    /// <summary>缓存后端与默认 TTL。</summary>
    public CacheOptions Cache { get; } = new();

    /// <summary>批量默认参数。</summary>
    public BulkDefaultsOptions Bulk { get; } = new();

    /// <summary>整单元重试策略（默认不重试）。</summary>
    public RetryOptions Retry { get; } = new();

    /// <summary>命令默认超时（秒）。</summary>
    public int DefaultCommandTimeoutSeconds { get; set; } = 30;
}

/// <summary>主库/副本连接串。</summary>
public sealed class ConnectionStringsOptions
{
    /// <summary>主库连接串（必填）。</summary>
    public string Primary { get; set; } = string.Empty;

    /// <summary>只读副本连接串；为空表示不启用读写分离。</summary>
    public string Replica { get; set; } = string.Empty;

    /// <summary>是否已经配置了副本连接串。</summary>
    /// <returns>配置了返回 <see langword="true"/>。</returns>
    public bool HasReplica() => !string.IsNullOrWhiteSpace(Replica);
}

/// <summary>慢查询日志配置（DI 配置面；与 Observability 的运行时对象分离）。</summary>
public sealed class SlowQuerySettings
{
    /// <summary>是否启用慢查询日志，默认开启。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>阈值（毫秒），默认 200。</summary>
    public int ThresholdMs { get; set; } = 200;

    /// <summary>Serilog 结构化事件名。</summary>
    public string EventName { get; set; } = "SlowQueryDetected";
}

/// <summary>缓存配置。</summary>
public sealed class CacheOptions
{
    /// <summary>缓存后端，默认进程内内存。</summary>
    public CacheBackend Backend { get; set; } = CacheBackend.Memory;

    /// <summary>默认 TTL（秒）。</summary>
    public int DefaultSeconds { get; set; } = 60;

    /// <summary>Redis 连接串；后端为 Redis 时必填（也可由宿主预注册 IConnectionMultiplexer）。</summary>
    public string RedisConnectionString { get; set; } = string.Empty;
}

/// <summary>缓存后端枚举。</summary>
public enum CacheBackend
{
    /// <summary>进程内 Microsoft.Extensions.Caching.Memory。</summary>
    Memory,

    /// <summary>StackExchange.Redis 共享缓存。</summary>
    Redis
}

/// <summary>批量默认参数，可被每次调用的 <c>BulkOptions</c> 覆盖。</summary>
public sealed class BulkDefaultsOptions
{
    /// <summary>单批行数，默认 500。</summary>
    public int BatchSize { get; set; } = 500;

    /// <summary>批量路径，默认多值 INSERT。</summary>
    public Bulk.BulkStrategy Strategy { get; set; } = Bulk.BulkStrategy.MultiValueInsert;

    /// <summary>命令超时（秒）。</summary>
    public int TimeoutSeconds { get; set; } = 30;
}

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
