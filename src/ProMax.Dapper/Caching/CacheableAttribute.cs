namespace ProMax.Dapper.Caching;

/// <summary>
/// 声明式查询缓存标记（与 <see cref="CacheSpec"/> 等价，供方法级元数据使用）。
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class CacheableAttribute : Attribute
{
    /// <summary>TTL（秒），默认 60。</summary>
    public int Seconds { get; init; } = 60;

    /// <summary>失效标签。</summary>
    public string[] Tags { get; init; } = Array.Empty<string>();

    /// <summary>是否旁路缓存。</summary>
    public bool Bypass { get; init; }

    /// <summary>转换为缓存规格。</summary>
    /// <returns>缓存规格。</returns>
    public CacheSpec ToSpec() => new(Seconds, Tags, Bypass);
}
