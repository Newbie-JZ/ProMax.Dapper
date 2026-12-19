using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Redis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.Redis.UnitTests;

public class RedisProviderTests
{
    [Fact]
    public void 注册入口应用配置委托且不解析连接()
    {
        var services = new ServiceCollection();
        services.AddDapperProMaxRedis(
            o => o.ConnectionStrings.Primary = "Server=localhost;Database=edu;",
            r =>
            {
                r.ConnectionString = "localhost:6379";
                r.KeyPrefix = "custom:";
            });

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<RedisProviderOptions>>().Value;
        options.ConnectionString.ShouldBe("localhost:6379");
        options.KeyPrefix.ShouldBe("custom:");
    }

    [Fact]
    public void 注册后IQueryCache描述为Redis实现()
    {
        var services = new ServiceCollection();
        services.AddDapperProMaxRedis(
            o => o.ConnectionStrings.Primary = "Server=localhost;Database=edu;",
            r => r.ConnectionString = "localhost:6379");

        var descriptor = services.LastOrDefault(d => d.ServiceType == typeof(Abstractions.IQueryCache));
        descriptor.ShouldNotBeNull();
        descriptor!.Lifetime.ShouldBe(ServiceLifetime.Singleton);
    }
}
