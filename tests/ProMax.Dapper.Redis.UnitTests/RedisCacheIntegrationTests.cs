using ProMax.Dapper.Caching;
using ProMax.Dapper.Redis;
using Shouldly;
using StackExchange.Redis;
using Testcontainers.Redis;
using Xunit;

namespace ProMax.Dapper.Redis.UnitTests;

public class RedisCacheIntegrationTests
{
    [DockerFact]
    public async Task Redis缓存首次写入后命中且标签失效可删除()
    {
        var container = new RedisBuilder().WithImage("redis:7-alpine").Build();
        await container.StartAsync();
        try
        {
            var multiplexer = await ConnectionMultiplexer.ConnectAsync(container.GetConnectionString());
            var cache = new RedisQueryCache(multiplexer);
            var spec = new CacheSpec(60, new[] { "users" });
            var calls = 0;

            Task<int> Factory(CancellationToken ct)
            {
                calls++;
                return Task.FromResult(99);
            }

            (await cache.GetOrCreateAsync("k", Factory, spec, default)).ShouldBe(99);
            (await cache.GetOrCreateAsync("k", Factory, spec, default)).ShouldBe(99);
            calls.ShouldBe(1);

            await cache.InvalidateTagAsync("users");
            (await cache.GetOrCreateAsync("k", Factory, spec, default)).ShouldBe(99);
            calls.ShouldBe(2);
        }
        finally
        {
            await container.DisposeAsync();
        }
    }
}
