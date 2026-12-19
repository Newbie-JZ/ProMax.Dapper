using System.Collections.Concurrent;
using Dapper.ProMax.Abstractions;
using Microsoft.Extensions.Caching.Memory;

namespace Dapper.ProMax.Caching;

/// <summary>
/// 进程内查询缓存：IMemoryCache + 标签索引 + TTL 抖动防击穿。
/// </summary>
public sealed class MemoryQueryCache : IQueryCache
{
    private readonly IMemoryCache _cache;
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _tags = new();

    /// <summary>创建内存缓存。</summary>
    /// <param name="cache">Microsoft 内存缓存实例。</param>
    public MemoryQueryCache(IMemoryCache cache) => _cache = cache ?? throw new ArgumentNullException(nameof(cache));

    /// <inheritdoc />
    public async Task<T?> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        CacheSpec spec,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(spec);
        if (spec.Bypass) return await factory(ct).ConfigureAwait(false);

        RegisterTags(key, spec.Tags);
        var value = await _cache.GetOrCreateAsync(key, async entry =>
        {
            var seconds = Math.Max(1, spec.Seconds);
            var jitter = 0.9 + Random.Shared.NextDouble() * 0.2;
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(seconds * jitter);
            return await factory(ct).ConfigureAwait(false);
        }).ConfigureAwait(false);
        return value;
    }

    /// <inheritdoc />
    public Task InvalidateTagAsync(string tag, CancellationToken ct = default)
    {
        if (_tags.TryRemove(tag, out var keys))
        {
            foreach (var key in keys.Keys) _cache.Remove(key);
        }
        return Task.CompletedTask;
    }

    private void RegisterTags(string key, string[]? tags)
    {
        if (tags is null || tags.Length == 0) return;
        foreach (var tag in tags)
        {
            if (string.IsNullOrWhiteSpace(tag)) continue;
            var index = _tags.GetOrAdd(tag, _ => new ConcurrentDictionary<string, byte>());
            index[key] = 0;
        }
    }
}
