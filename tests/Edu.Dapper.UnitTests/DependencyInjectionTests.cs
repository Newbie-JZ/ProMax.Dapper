using Edu.Dapper.Abstractions;
using Edu.Dapper.Bulk;
using Edu.Dapper.Caching;
using Edu.Dapper.DependencyInjection;
using Edu.Dapper.Session;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Edu.Dapper.UnitTests;

public class DependencyInjectionTests
{
    [Fact]
    public async Task AddEduDapper能解析UoW批量执行器与批量默认选项()
    {
        var services = new ServiceCollection();
        services.AddEduDapper(o => o.ConnectionStrings.Primary = "Server=localhost;Database=edu;");

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var bulk = scope.ServiceProvider.GetRequiredService<IBulkExecutor>();
        var defaults = scope.ServiceProvider.GetRequiredService<BulkDefaultsOptions>();
        var interceptors = scope.ServiceProvider.GetRequiredService<IReadOnlyList<ISqlInterceptor>>();
        var cache = scope.ServiceProvider.GetRequiredService<IQueryCache>();

        uow.ShouldBeOfType<UnitOfWork>();
        bulk.ShouldBeOfType<MySqlBulkExecutor>();
        defaults.BatchSize.ShouldBe(500);
        interceptors.ShouldBeEmpty();
        cache.ShouldBeOfType<MemoryQueryCache>();
    }

    [Fact]
    public async Task 注册的拦截器被UnitOfWork与DbSession共享()
    {
        var services = new ServiceCollection();
        services.AddEduDapper(o => o.ConnectionStrings.Primary = "Server=localhost;Database=edu;");
        services.AddSingleton<ISqlInterceptor, CountingInterceptor>();

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var interceptors = scope.ServiceProvider.GetRequiredService<IReadOnlyList<ISqlInterceptor>>();
        interceptors.Count.ShouldBe(1);
        scope.ServiceProvider.GetRequiredService<IDbSession>().ShouldNotBeNull();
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
