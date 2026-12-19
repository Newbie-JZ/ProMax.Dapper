namespace Dapper.ProMax.DependencyInjection;

/// <summary>缓存后端枚举。</summary>
public enum CacheBackend
{
    /// <summary>进程内 Microsoft.Extensions.Caching.Memory。</summary>
    Memory,

    /// <summary>StackExchange.Redis 共享缓存。</summary>
    Redis
}
