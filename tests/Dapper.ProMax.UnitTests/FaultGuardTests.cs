using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Guard;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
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

        provider.GetRequiredService<IFaultGuard>().ShouldBeOfType<ConfigurableFaultGuard>();

        var guard = provider.GetRequiredService<IFaultGuard>();
        Should.Throw<TruthSourceUnavailableException>(() =>
            guard.ExecuteAsync<int>(() => throw new TimeoutException("timeout")).GetAwaiter().GetResult());
    }

    [Fact]
    public void 业务异常原样穿透()
    {
        var guard = new ConfigurableFaultGuard(Options.Create(new FaultGuardOptions()));
        var ex = Should.Throw<InvalidOperationException>(() =>
            guard.ExecuteAsync<int>(() => throw new InvalidOperationException("business")).GetAwaiter().GetResult());
        ex.Message.ShouldBe("business");
    }

    [Fact]
    public void 可配置规则把指定异常映射为中立异常()
    {
        var options = new FaultGuardOptions();
        options.MapUniqueViolation("test-duplicate", ex => ex is InvalidOperationException);
        var guard = new ConfigurableFaultGuard(Options.Create(options));

        var ex = Should.Throw<UniqueViolationException>(() =>
            guard.ExecuteAsync<int>(() => throw new InvalidOperationException("dup")).GetAwaiter().GetResult());
        ex.Message.ShouldBe("dup");
        ex.InnerException.ShouldBeOfType<InvalidOperationException>();
    }

    [Fact]
    public void 规则同名覆盖且可移除()
    {
        var options = new FaultGuardOptions();
        options.Map("x", ex => ex is ArgumentException, ex => new UniqueViolationException("first"));
        options.Map("x", ex => ex is ArgumentException, ex => new StorageConcurrencyException("second"));
        options.Rules.Count.ShouldBe(1);

        var guard = new ConfigurableFaultGuard(Options.Create(options));
        Should.Throw<StorageConcurrencyException>(() =>
            guard.ExecuteAsync<int>(() => throw new ArgumentException()).GetAwaiter().GetResult());

        options.Remove("x").ShouldBeTrue();
        Should.Throw<ArgumentException>(() =>
            guard.ExecuteAsync<int>(() => throw new ArgumentException()).GetAwaiter().GetResult());
    }

    [Fact]
    public void 关闭开关后所有异常原样抛出()
    {
        var options = new FaultGuardOptions { Enabled = false };
        options.MapUniqueViolation("any", _ => true);
        var guard = new ConfigurableFaultGuard(Options.Create(options));

        Should.Throw<TimeoutException>(() =>
            guard.ExecuteAsync<int>(() => throw new TimeoutException()).GetAwaiter().GetResult());
    }
}
