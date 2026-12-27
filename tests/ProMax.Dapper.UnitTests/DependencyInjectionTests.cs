using System.Data;
using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Bulk;
using ProMax.Dapper.Caching;
using ProMax.Dapper.Crud;
using ProMax.Dapper.DependencyInjection;
using ProMax.Dapper.Session;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.UnitTests;

public class DependencyInjectionTests
{
    // 主库不再注册具体连接工厂（由数据库 Provider 提供），测试注入轻量 stub。
    private static IServiceCollection CreateServices() =>
        new ServiceCollection()
            .AddDapperProMax(o => o.ConnectionStrings.Primary = "Server=localhost;Database=edu;")
            .AddSingleton<IConnectionFactory, StubConnectionFactory>();

    [Fact]
    public async Task AddDapperProMax能解析UoW批量执行器与批量默认选项()
    {
        var services = CreateServices();

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var bulk = scope.ServiceProvider.GetRequiredService<IBulkExecutor>();
        var defaults = scope.ServiceProvider.GetRequiredService<BulkDefaultsOptions>();
        var interceptors = scope.ServiceProvider.GetRequiredService<IReadOnlyList<ISqlInterceptor>>();
        var cache = scope.ServiceProvider.GetRequiredService<IQueryCache>();

        uow.ShouldBeOfType<UnitOfWork>();
        bulk.ShouldBeOfType<GenericBulkExecutor>();
        defaults.BatchSize.ShouldBe(500);
        interceptors.ShouldBeEmpty();
        cache.ShouldBeOfType<MemoryQueryCache>();
    }

    [Fact]
    public async Task AddDapperProMax能解析写工厂并按类型创建仓储()
    {
        var services = CreateServices();

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var factory = scope.ServiceProvider.GetRequiredService<IWriteFactory>();
        factory.ShouldBeOfType<WriteFactory>();
        factory.Repo<PolicySample>().ShouldNotBeNull();
        factory.Repo<PolicySample, long>().ShouldNotBeNull();
        factory.Extended<PolicySample>().ShouldNotBeNull();
    }

    [Fact]
    public async Task 注册的拦截器被UnitOfWork与DbSession共享()
    {
        var services = CreateServices();
        services.AddSingleton<ISqlInterceptor, CountingInterceptor>();

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var interceptors = scope.ServiceProvider.GetRequiredService<IReadOnlyList<ISqlInterceptor>>();
        interceptors.Count.ShouldBe(1);
        scope.ServiceProvider.GetRequiredService<IDbSession>().ShouldNotBeNull();
    }

    private sealed class StubConnectionFactory : IConnectionFactory
    {
        public bool HasReplica => false;
        public IDbConnection Create(ConnectionRole role = ConnectionRole.Primary) => new RecordingConnection();
    }

    private sealed class CountingInterceptor : ISqlInterceptor
    {
        public ValueTask BeforeExecuteAsync(CommandSpec command, CancellationToken ct = default) =>
            ValueTask.CompletedTask;

        public ValueTask AfterExecuteAsync(
            CommandSpec command, TimeSpan elapsed, Exception? error, CancellationToken ct = default) =>
            ValueTask.CompletedTask;
    }
}
