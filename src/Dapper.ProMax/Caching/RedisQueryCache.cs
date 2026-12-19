using System.Text.Json;
using Dapper.ProMax.Abstractions;
using StackExchange.Redis;

namespace Dapper.ProMax.Caching;

/// <summary>
/// Redis 共享查询缓存：直连已有 IConnectionMultiplexer，零新增依赖。
/// </summary>
public sealed class RedisQueryCache : IQueryCache
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly IConnectionMultiplexer _multiplexer;

    /// <summary>创建 Redis 缓存。</summary>
    /// <param name="multiplexer">已有的 Redis 连接复用器。</param>
    public RedisQueryCache(IConnectionMultiplexer multiplexer) =>
        _multiplexer = multiplexer ?? throw new ArgumentNullException(nameof(multiplexer));

    /// <inheritdoc />
    public async Task<T?> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        CacheSpec spec,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(spec);
        var database = _multiplexer.GetDatabase();
        if (!spec.Bypass)
        {
            var cached = await database.StringGetAsync(key).ConfigureAwait(false);
            if (cached.HasValue)
            {
                return JsonSerializer.Deserialize<T>((byte[])cached!, SerializerOptions);
            }
        }

        var value = await factory(ct).ConfigureAwait(false);
        if (spec.Bypass || value is null) return value;

        var seconds = Math.Max(1, spec.Seconds);
        var jitter = 0.9 + Random.Shared.NextDouble() * 0.2;
        var expiry = TimeSpan.FromSeconds(seconds * jitter);
        await database.StringSetAsync(key, JsonSerializer.SerializeToUtf8Bytes(value, SerializerOptions), expiry)
            .ConfigureAwait(false);
        if (spec.Tags is not null)
        {
            foreach (var tag in spec.Tags)
            {
                if (!string.IsNullOrWhiteSpace(tag))
                {
                    await database.SetAddAsync(TagKey(tag), key).ConfigureAwait(false);
                }
            }
        }
        return value;
    }

    /// <inheritdoc />
    public async Task InvalidateTagAsync(string tag, CancellationToken ct = default)
    {
        var database = _multiplexer.GetDatabase();
        var tagKey = TagKey(tag);
        var keys = await database.SetMembersAsync(tagKey).ConfigureAwait(false);
        foreach (var key in keys)
        {
            await database.KeyDeleteAsync((string)key!).ConfigureAwait(false);
        }
        await database.KeyDeleteAsync(tagKey).ConfigureAwait(false);
    }

    private static string TagKey(string tag) => "edu:dapper:tag:" + tag;
}
