using System.Collections.Concurrent;
using Dapper.ProMax.Abstractions;

namespace Dapper.ProMax.Caching;

/// <summary>
/// 进程内查询缓存：零第三方依赖的 ConcurrentDictionary 实现，
/// 支持绝对过期、TTL 抖动防击穿、标签索引失效。
/// </summary>
public sealed class MemoryQueryCache : IQueryCache
{
    private sealed record Entry(object? Value, DateTimeOffset ExpiresAt);

    private readonly ConcurrentDictionary<string, Entry> _entries = new();
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _tags = new();

    /// <summary>创建内存缓存。</summary>
    public MemoryQueryCache()
    {
    }

    /// <summary>
    /// 兼容旧构造签名：忽略传入的 Microsoft 缓存实例，本实现自持存储。
    /// </summary>
    /// <param name="ignored">保留参数以兼容既有调用方。</param>
    public MemoryQueryCache(object? ignored) : this()
    {
    }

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

        if (TryGetFresh(key, out var value))
        {
            return value is T typed ? typed : default;
        }

        var created = await factory(ct).ConfigureAwait(false);
        var seconds = Math.Max(1, spec.Seconds);
        var jitter = 0.9 + Random.Shared.NextDouble() * 0.2;
        var expiresAt = DateTimeOffset.UtcNow.AddSeconds(seconds * jitter);
        _entries[key] = new Entry(created, expiresAt);
        RegisterTags(key, spec.Tags);
        return created;
    }

    /// <inheritdoc />
    public Task InvalidateTagAsync(string tag, CancellationToken ct = default)
    {
        if (_tags.TryRemove(tag, out var keys))
        {
            foreach (var key in keys.Keys) _entries.TryRemove(key, out _);
        }
        return Task.CompletedTask;
    }

    private bool TryGetFresh(string key, out object? value)
    {
        if (_entries.TryGetValue(key, out var entry))
        {
            if (entry.ExpiresAt > DateTimeOffset.UtcNow)
            {
                value = entry.Value;
                return true;
            }
            _entries.TryRemove(key, out _);
        }
        value = null;
        return false;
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
