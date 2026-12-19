using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Caching;
using Microsoft.Extensions.Caching.Memory;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.UnitTests;

public class CacheTests
{
    [Fact]
    public void 缓存键对空白归一且随参数变化()
    {
        var first = CacheKeyBuilder.Build(new CommandSpec("SELECT  *  FROM t WHERE id = @id", new { id = 1 }));
        var second = CacheKeyBuilder.Build(new CommandSpec("SELECT * FROM t WHERE id = @id", new { id = 1 }));
        var third = CacheKeyBuilder.Build(new CommandSpec("SELECT * FROM t WHERE id = @id", new { id = 2 }));

        first.ShouldBe(second);
        first.ShouldNotBe(third);
        first.ShouldStartWith("dpm:dapper:");
    }

    [Fact]
    public void 泛型Dictionary参数不再抛InvalidCastException()
    {
        var byDictionary = CacheKeyBuilder.Build(new CommandSpec(
            "SELECT * FROM t WHERE id = @id", new Dictionary<string, object> { ["id"] = 1 }));
        var byAnonymous = CacheKeyBuilder.Build(new CommandSpec(
            "SELECT * FROM t WHERE id = @id", new { id = 1 }));
        var reordered = CacheKeyBuilder.Build(new CommandSpec(
            "SELECT * FROM t WHERE id = @id AND name = @name",
            new Dictionary<string, object> { ["name"] = "n", ["id"] = 1 }));

        byDictionary.ShouldBe(byAnonymous, "同 SQL 同参数值时字典与匿名对象应产生同一键");
        reordered.ShouldStartWith("dpm:dapper:");
        Should.NotThrow(() => CacheKeyBuilder.Build(new CommandSpec(
            "SELECT 1", new Dictionary<string, object>())));
    }

    [Fact]
    public async Task 内存缓存命中后不再调用工厂且标签失效生效()
    {
        var cache = new MemoryQueryCache(new MemoryCache(new MemoryCacheOptions()));
        var calls = 0;
        var spec = new CacheSpec(60, new[] { "users" });

        async Task<int> Factory(CancellationToken ct)
        {
            calls++;
            return await Task.FromResult(11);
        }

        (await cache.GetOrCreateAsync("k1", Factory, spec, default)).ShouldBe(11);
        (await cache.GetOrCreateAsync("k1", Factory, spec, default)).ShouldBe(11);
        calls.ShouldBe(1);

        await cache.InvalidateTagAsync("users");
        (await cache.GetOrCreateAsync("k1", Factory, spec, default)).ShouldBe(11);
        calls.ShouldBe(2);
    }

    [Fact]
    public async Task 失效器把真正删除推迟到提交后()
    {
        var cache = new MemoryQueryCache(new MemoryCache(new MemoryCacheOptions()));
        var uow = new FakeUnitOfWork();
        var invalidator = new CacheInvalidator(cache, uow);
        var spec = new CacheSpec(60, new[] { "tag" });
        await cache.GetOrCreateAsync("key", _ => Task.FromResult(5), spec, default);

        await invalidator.InvalidateTagAsync("tag");
        uow.Callbacks.Count.ShouldBe(1);

        var calls = 0;
        Task<int> Factory(CancellationToken ct)
        {
            calls++;
            return Task.FromResult(5);
        }
        (await cache.GetOrCreateAsync("key", Factory, spec, default)).ShouldBe(5);
        calls.ShouldBe(0, "提交前旧值仍在");

        await uow.Callbacks[0](default);
        (await cache.GetOrCreateAsync("key", Factory, spec, default)).ShouldBe(5);
        calls.ShouldBe(1, "提交后回调真正失效缓存");
    }
}
