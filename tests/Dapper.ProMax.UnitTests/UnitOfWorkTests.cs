using System.Data;
using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Caching;
using Dapper.ProMax.Observability;
using Dapper.ProMax.Session;
using Dapper.ProMax.Transactions;
using Microsoft.Extensions.Caching.Memory;
using MySqlConnector;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.UnitTests;

public class UnitOfWorkTests
{
    [Fact]
    public async Task 回调异常不外传且提交结果保持成功()
    {
        var uow = CreateUnitOfWork();
        await using var scope = uow.Begin();
        await uow.AfterCommitAsync(_ => throw new InvalidOperationException("callback-boom"));

        await Should.NotThrowAsync(() => scope.CommitAsync());
    }

    [Fact]
    public async Task 内层回滚后外层仍可继续提交()
    {
        var uow = CreateUnitOfWork();
        await using (var outer = uow.Begin())
        {
            await using (var inner = uow.Begin())
            {
                await inner.RollbackAsync();
            }
            await Should.NotThrowAsync(() => outer.CommitAsync());
        }
    }

    [Fact]
    public async Task 无环境事务时提交后回调立即执行()
    {
        var uow = CreateUnitOfWork();
        var executed = false;
        await uow.AfterCommitAsync(_ =>
        {
            executed = true;
            return Task.CompletedTask;
        });
        executed.ShouldBeTrue();
    }

    [Fact]
    public async Task 不同TTL规格的缓存键各自命中且不抛异常()
    {
        var cache = new MemoryQueryCache(new MemoryCache(new MemoryCacheOptions()));
        var calls = 0;
        Task<int> Factory(CancellationToken ct)
        {
            calls++;
            return Task.FromResult(calls);
        }
        var shortSpec = new CacheSpec(1);
        var longSpec = new CacheSpec(3600);

        (await cache.GetOrCreateAsync("k1", Factory, shortSpec, default)).ShouldBe(1);
        (await cache.GetOrCreateAsync("k1", Factory, shortSpec, default)).ShouldBe(1);
        (await cache.GetOrCreateAsync("k2", Factory, longSpec, default)).ShouldBe(2);
        calls.ShouldBe(2, "TTL 抖动不得影响同键命中");
    }

    private static UnitOfWork CreateUnitOfWork()
    {
        var factory = new StubConnectionFactory();
        IConnectionRouter router = new StubRouter();
        IQueryCache cache = new MemoryQueryCache(new MemoryCache(new MemoryCacheOptions()));
        IDbSession fallback = new FakeSession();
        return new UnitOfWork(
            factory, router, new NoRetryPolicy(), cache, Array.Empty<ISqlInterceptor>(),
            new SlowQueryOptions(), fallback);
    }

    private sealed class StubConnectionFactory : IConnectionFactory
    {
        private readonly IDbConnection _connection = new RecordingConnection();
        public bool HasReplica => false;
        public IDbConnection Create(ConnectionRole role = ConnectionRole.Primary) => _connection;
        public MySqlConnection CreateMySql(ConnectionRole role = ConnectionRole.Primary) =>
            throw new NotSupportedException();
    }

    private sealed class StubRouter : IConnectionRouter
    {
        public ConnectionRole Resolve(CommandSpec cmd) => ConnectionRole.Primary;
    }
}
