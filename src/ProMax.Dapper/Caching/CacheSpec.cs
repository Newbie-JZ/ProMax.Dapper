namespace ProMax.Dapper.Caching;

/// <summary>
/// 查询缓存规格：显式按查询粒度开关。
/// </summary>
/// <param name="Seconds">TTL（秒）。</param>
/// <param name="Tags">失效标签。</param>
/// <param name="Bypass">为 true 时跳过缓存。</param>
public sealed record CacheSpec(int Seconds, string[]? Tags = null, bool Bypass = false);
