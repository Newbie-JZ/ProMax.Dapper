using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Guard;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.UnitTests;

public sealed class FaultGuardTests
{
    [Fact]
    public void 默认注册可解析且翻译BCL故障()
    {
        var services = new ServiceCollection();
        services.AddDapperProMax(o => o.ConnectionStrings.Primary = "Server=localhost;");
        using var provider = services.BuildServiceProvider();

        var guard = provider.GetRequiredService<IFaultGuard>();
        guard.ShouldBeOfType<FaultGuard>();

        Should.Throw<TruthSourceUnavailableException>(() =>
            guard.ExecuteAsync<int>(() => throw new TimeoutException("timeout")).GetAwaiter().GetResult());
    }

    [Fact]
    public void 业务异常原样穿透()
    {
        var guard = new FaultGuard();
        var ex = Should.Throw<InvalidOperationException>(() =>
            guard.ExecuteAsync<int>(() => throw new InvalidOperationException("business")).GetAwaiter().GetResult());
        ex.Message.ShouldBe("business");
    }
}
