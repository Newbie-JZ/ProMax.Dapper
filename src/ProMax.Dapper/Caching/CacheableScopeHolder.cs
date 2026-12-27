namespace ProMax.Dapper.Caching;

/// <summary>
/// 声明式缓存规格的可变持有者。以对象引用形式跨异步上下文共享，
/// 避免 AsyncLocal 值在 continuation 中 Restore 无法回写调用方的问题。
/// </summary>
public sealed class CacheableScopeHolder
{
    /// <summary>当前生效的缓存规格；未标注 <see cref="CacheableAttribute"/> 时为 null。</summary>
    public CacheSpec? Current { get; set; }
}
