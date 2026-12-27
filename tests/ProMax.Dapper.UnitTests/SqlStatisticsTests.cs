using ProMax.Dapper.Abstractions;
using ProMax.Dapper.DependencyInjection;
using ProMax.Dapper.Observability;
using ProMax.Dapper.Session;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.UnitTests;

/// <summary>SQL 运行时统计测试。</summary>
public class SqlStatisticsTests
{
    [Fact]
    public void 按模板聚合次数耗时与错误()
    {
        var stats = new SqlStatistics();
        stats.Record("SELECT * FROM t WHERE id = @id", TimeSpan.FromMilliseconds(10), failed: false);
        stats.Record("SELECT * FROM t WHERE id = @id", TimeSpan.FromMilliseconds(30), failed: true);
        stats.Record("DELETE FROM t WHERE id = @id", TimeSpan.FromMilliseconds(5), failed: false);

        var snapshot = stats.Snapshot();
        snapshot.Count.ShouldBe(2);

        var select = snapshot["SELECT * FROM t WHERE id = @id"];
        select.Count.ShouldBe(2);
        select.TotalMs.ShouldBe(40, 0.001);
        select.AvgMs.ShouldBe(20, 0.001);
        select.MaxMs.ShouldBe(30, 0.001);
        select.Errors.ShouldBe(1);

        snapshot["DELETE FROM t WHERE id = @id"].Count.ShouldBe(1);
    }

    [Fact]
    public void 空白差异归一化为同一模板()
    {
        var stats = new SqlStatistics();
        stats.Record("SELECT  *  FROM t", TimeSpan.FromMilliseconds(1), failed: false);
        stats.Record("SELECT * FROM t", TimeSpan.FromMilliseconds(2), failed: false);

        var snapshot = stats.Snapshot();
        snapshot.Count.ShouldBe(1);
        snapshot["SELECT * FROM t"].Count.ShouldBe(2);
    }

    [Fact]
    public void 空SQL被忽略()
    {
        var stats = new SqlStatistics();
        stats.Record("   ", TimeSpan.FromMilliseconds(1), failed: false);
        stats.Snapshot().ShouldBeEmpty();
    }

    [Fact]
    public async Task 拦截器把执行结果写入统计()
    {
        var stats = new SqlStatistics();
        var interceptor = new SqlStatisticsInterceptor(stats);
        var cmd = new CommandSpec("SELECT 1");

        await interceptor.BeforeExecuteAsync(cmd);
        await interceptor.AfterExecuteAsync(cmd, TimeSpan.FromMilliseconds(7), error: null);
        await interceptor.AfterExecuteAsync(cmd, TimeSpan.FromMilliseconds(3), error: new InvalidOperationException());

        var snap = stats.Snapshot()["SELECT 1"];
        snap.Count.ShouldBe(2);
        snap.Errors.ShouldBe(1);
    }

    [Fact]
    public async Task DI注册后拦截器出现在拦截器集合中()
    {
        var services = new ServiceCollection();
        services.AddDapperProMax(o => o.ConnectionStrings.Primary = "Server=localhost;Database=edu;");
        services.AddSingleton<IConnectionFactory, StubFactory>();
        services.AddSqlStatistics();
        services.AddSqlStatistics(); // 幂等

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var interceptors = scope.ServiceProvider.GetRequiredService<IReadOnlyList<ISqlInterceptor>>();
        interceptors.ShouldContain(i => i is SqlStatisticsInterceptor);
        scope.ServiceProvider.GetRequiredService<ISqlStatistics>().ShouldBeOfType<SqlStatistics>();
    }

    private sealed class StubFactory : IConnectionFactory
    {
        public bool HasReplica => false;
        public System.Data.IDbConnection Create(ConnectionRole role = ConnectionRole.Primary) =>
            throw new NotSupportedException();
    }
}
