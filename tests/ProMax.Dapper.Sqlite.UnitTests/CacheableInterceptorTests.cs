using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Caching;
using ProMax.Dapper.DependencyInjection;
using ProMax.Dapper.Sqlite;
using ProMax.Dapper.Transactions;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.Sqlite.UnitTests;

public class CacheableInterceptorTests
{
    [Fact]
    public async Task Cacheable标注的方法查询结果被缓存且上下文完成后释放()
    {
        var services = new ServiceCollection();
        services.AddDapperProMaxSqlite(
            o => o.ConnectionStrings.Primary = "Data Source=:memory:",
            s => s.Pragmas.JournalMode = "MEMORY");
        services.AddTransient<ICacheableQueryService, CacheableQueryServiceImpl>();

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;

        var session = sp.GetRequiredService<IDbSession>();
        await session.ExecuteAsync(new CommandSpec(
            "CREATE TABLE item (id INTEGER NOT NULL PRIMARY KEY)"));

        var proxy = DispatchProxyFactory.Create<ICacheableQueryService, CacheableQueryServiceImpl>(sp);
        (await proxy.CountAsync()).ShouldBe(0, "首次查询走 DB");

        // 绕过缓存直接插入一行：若声明式缓存生效，代理查询仍应返回缓存的 0。
        await session.ExecuteAsync(new CommandSpec("INSERT INTO item (id) VALUES (1)"));
        (await proxy.CountAsync()).ShouldBe(0, "第二次查询命中声明式缓存，未回源");

        // 方法完成后上下文必须释放，否则后续普通查询会被意外缓存。
        CacheableContext.Current.ShouldBeNull();
    }

    [Fact]
    public void 无标注时上下文始终为空()
    {
        // 未被任何 [Cacheable] 代理方法包裹的普通测试线程上，上下文应保持干净。
        CacheableContext.Current.ShouldBeNull();
    }
}
