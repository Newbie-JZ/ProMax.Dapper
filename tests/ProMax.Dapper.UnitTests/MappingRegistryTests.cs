using ProMax.Dapper.DependencyInjection;
using ProMax.Dapper.Mapping;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.UnitTests;

public sealed class MappingRegistryTests
{
    [Fact]
    public void DI注册中心与静态门面共享同一实例()
    {
        var services = new ServiceCollection();
        services.AddDapperProMax(o => o.ConnectionStrings.Primary = "Server=localhost;");
        using var provider = services.BuildServiceProvider();

        var fromDi = provider.GetRequiredService<IMappingRegistry>();

        // 直接证明：DI 实例就是静态门面持有的唯一实例（非双轨）
        ReferenceEquals(fromDi, MappingRegistry.Ambient).ShouldBeTrue();
    }

    [Fact]
    public void DI实例注册的类型静态门面可见且Reset双向生效()
    {
        var services = new ServiceCollection();
        services.AddDapperProMax(o => o.ConnectionStrings.Primary = "Server=localhost;");
        using var provider = services.BuildServiceProvider();

        var fromDi = provider.GetRequiredService<IMappingRegistry>();
        var metadataProvider = provider.GetRequiredService<IEntityMetadataProvider>();

        try
        {
            fromDi.Register<RegistryTestEntity>(metadataProvider);

            MappingRegistry.RegisteredTypes.ShouldContain(typeof(RegistryTestEntity));
            MappingRegistry.Reset();

            fromDi.RegisteredTypes.ShouldNotContain(typeof(RegistryTestEntity));
        }
        finally
        {
            MappingRegistry.Reset();
        }
    }
}
