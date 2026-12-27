using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Crud;
using ProMax.Dapper.DependencyInjection;
using ProMax.Dapper.Mapping;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.UnitTests;

/// <summary>
/// PM-1 C3 公开入口两路径机制对拍（架构验收①）：
/// DapperExtensionsOptions.VersionAlreadyBumped 默认 false 与置 true 时，AddDapperProMax
/// 须按对应值构造 internal WriteFactory；用中立替身实体与 FakeSession 验证内存版本语义，不依赖宿主类型。
/// </summary>
public sealed class Pm1C3OptionsCrossCheckTests
{
    [Table("pm1_c3_options_sample")]
    private sealed class VersionedSample : EntityBase<long>
    {
        [Version]
        public long RowVersion { get; set; }
    }

    private static ServiceCollection CreateServices(bool? versionAlreadyBumped)
    {
        var services = new ServiceCollection();
        services.AddDapperProMax(o =>
        {
            o.ConnectionStrings.Primary = "Server=localhost;";
            if (versionAlreadyBumped.HasValue) o.VersionAlreadyBumped = versionAlreadyBumped.Value;
        });
        // 替换默认 IDbSession：仅验证构造与版本语义，不触真实连接
        services.Replace(ServiceDescriptor.Scoped<IDbSession>(_ => new FakeSession { ExecuteResult = 1 }));
        return services;
    }

    /// <summary>options 入口默认 false，WriteFactory 按默认语义更新后内存版本自增。</summary>
    [Fact]
    public async Task Test_OptionsDefaultFalseBumpsInMemoryVersion()
    {
        using var provider = CreateServices(null).BuildServiceProvider();
        provider.GetRequiredService<IOptions<DapperExtensionsOptions>>().Value.VersionAlreadyBumped.ShouldBeFalse();

        using var scope = provider.CreateScope();
        var factory = scope.ServiceProvider.GetRequiredService<IWriteFactory>();
        var entity = new VersionedSample { Id = 1, RowVersion = 5 };

        await factory.Repo<VersionedSample>().UpdateAsync(entity);

        entity.RowVersion.ShouldBe(6, "默认 false：仓储更新后内存版本应 ++");
    }

    /// <summary>options 入口置 true，WriteFactory 按宿主已推进语义不再自增内存版本。</summary>
    [Fact]
    public async Task Test_OptionsTrueKeepsCallerBumpedVersion()
    {
        using var provider = CreateServices(true).BuildServiceProvider();
        provider.GetRequiredService<IOptions<DapperExtensionsOptions>>().Value.VersionAlreadyBumped.ShouldBeTrue();

        using var scope = provider.CreateScope();
        var factory = scope.ServiceProvider.GetRequiredService<IWriteFactory>();
        var entity = new VersionedSample { Id = 1, RowVersion = 6 }; // 调用方已推进内存版本

        await factory.Repo<VersionedSample>().UpdateAsync(entity);

        entity.RowVersion.ShouldBe(6, "置 true：调用方已 MarkUpdated，仓储不得再 ++");
    }
}
