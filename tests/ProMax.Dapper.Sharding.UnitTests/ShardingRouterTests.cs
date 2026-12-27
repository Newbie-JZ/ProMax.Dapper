using ProMax.Dapper.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.Sharding.UnitTests;

public class ShardingRouterTests
{
    private static ShardingRouter CreateRouter() => new(Options.Create(new ShardingOptions()));

    [Fact]
    public void 取模策略路由到正确分片与数据源()
    {
        var options = new ShardingOptions();
        options.AddRule(new ShardingRule("t_order", "UserId", ShardCount: 4, DataSourceCount: 2));
        var router = new ShardingRouter(Options.Create(options));

        var location = router.Route("t_order", 6);
        location.ShouldNotBeNull();
        location!.ShardIndex.ShouldBe(2);           // 6 % 4
        location.DataSourceIndex.ShouldBe(0);      // 2 % 2
        location.PhysicalTable.ShouldBe("t_order_2");
    }

    [Fact]
    public void 字符串分片键用稳定哈希()
    {
        var options = new ShardingOptions();
        options.AddRule(new ShardingRule("t_order", "UserId", ShardCount: 8));
        var router = new ShardingRouter(Options.Create(options));

        var first = router.Route("t_order", "user-123");
        var second = router.Route("t_order", "user-123");
        first.ShouldBe(second, "相同键值必须路由到相同分片");
        first!.ShardIndex.ShouldBeInRange(0, 7);
    }

    [Fact]
    public void 范围策略按每片容量分片()
    {
        var options = new ShardingOptions();
        options.AddRule(new ShardingRule(
            "t_order", "UserId", ShardCount: 4, Strategy: ShardingStrategy.Range, RangeSize: 100));
        var router = new ShardingRouter(Options.Create(options));

        router.Route("t_order", 50)!.ShardIndex.ShouldBe(0);
        router.Route("t_order", 150)!.ShardIndex.ShouldBe(1);
        router.Route("t_order", 9999)!.ShardIndex.ShouldBe(3, "超出范围钳制到最大分片");
    }

    [Fact]
    public void 实体路由从ShardingKey提取值()
    {
        var options = new ShardingOptions();
        options.AddRule(new ShardingRule("t_order", "UserId", ShardCount: 4));
        var router = new ShardingRouter(Options.Create(options));

        var location = router.Route(new ShardEntity { Id = 1, UserId = 6 });
        location!.ShardIndex.ShouldBe(2);
    }

    [Fact]
    public void 未配置规则返回null()
    {
        CreateRouter().Route("t_unknown", 1).ShouldBeNull();
    }

    [Fact]
    public void DI注册后可解析路由器()
    {
        var services = new ServiceCollection();
        services.AddDapperProMaxSharding(
            o => o.ConnectionStrings.Primary = "Server=localhost;Database=edu;",
            s => s.AddRule(new ShardingRule("t_order", "UserId", ShardCount: 4)));

        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IShardingRouter>().ShouldBeOfType<ShardingRouter>();
    }
}
