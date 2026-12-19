namespace Dapper.ProMax.DependencyInjection;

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
