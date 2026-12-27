namespace ProMax.Dapper.DependencyInjection;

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

    /// <summary>会话层空闲连接探活（默认关闭）。</summary>
    public Session.IdleProbeOptions IdleProbe { get; } = new();

    /// <summary>命令默认超时（秒）。</summary>
    public int DefaultCommandTimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// 写操作是否已由宿主在内存中推进实体乐观锁版本（默认 false，保持库默认行为）。
    /// true 时 <c>Repository</c> 的 WHERE 用旧版本、内存不再自增。
    /// </summary>
    public bool VersionAlreadyBumped { get; set; }
}
