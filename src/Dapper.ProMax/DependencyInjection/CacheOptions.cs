namespace Dapper.ProMax.DependencyInjection;

/// <summary>
/// 缓存配置：主库默认进程内内存缓存，共享缓存后端由对应 Provider 覆盖注册。
/// </summary>
public sealed class CacheOptions
{
    /// <summary>
    /// 默认 TTL（秒）。声明式 <c>[Cacheable]</c> 未指定 TTL 时的参考值。
    /// </summary>
    public int DefaultSeconds { get; set; } = 60;
}
