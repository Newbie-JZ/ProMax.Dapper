using Dapper.ProMax.Caching;

namespace Dapper.ProMax.Abstractions;

/// <summary>
/// 查询结果缓存共用接口：主库提供内存实现，其他后端由对应 Provider 实现。
/// </summary>
public interface IQueryCache
{
    /// <summary>命中则直接返回，未命中则调用工厂并写入缓存。</summary>
    /// <typeparam name="T">缓存值类型。</typeparam>
    /// <param name="key">确定性缓存键。</param>
    /// <param name="factory">未命中时的取值工厂。</param>
    /// <param name="spec">缓存规格（TTL 秒、标签、旁路）。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>缓存值。</returns>
    Task<T?> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        CacheSpec spec,
        CancellationToken ct);

    /// <summary>按标签失效：删除该标签下所有键与该标签索引。</summary>
    /// <param name="tag">标签。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>失效完成。</returns>
    Task InvalidateTagAsync(string tag, CancellationToken ct = default);
}
