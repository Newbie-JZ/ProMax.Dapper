using System.Data;
using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Caching;
using ProMax.Dapper.DependencyInjection;
using ProMax.Dapper.Observability;
using ProMax.Dapper.Session;
using ProMax.Dapper.Transactions;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.UnitTests;

/// <summary>多库注册与事务上下文隔离验证。</summary>
public class MultiDatabaseTests
{
    [Fact]
    public void AmbientSessionContext按库隔离事务帧()
    {
        AmbientSessionContext.Current = null;
        AmbientSessionContext.Set("dbA", null);
        AmbientSessionContext.Set("dbB", null);
        try
        {
            var frameA = MakeFrame();
            var frameB = MakeFrame();

            AmbientSessionContext.Set("dbA", frameA);
            AmbientSessionContext.Set("dbB", frameB);

            AmbientSessionContext.Current.ShouldBeNull();
            AmbientSessionContext.Get("dbA").ShouldBeSameAs(frameA);
            AmbientSessionContext.Get("dbB").ShouldBeSameAs(frameB);

            AmbientSessionContext.Set("dbA", null);
            AmbientSessionContext.Get("dbA").ShouldBeNull();
            AmbientSessionContext.Get("dbB").ShouldBeSameAs(frameB);
        }
        finally
        {
            AmbientSessionContext.Current = null;
            AmbientSessionContext.Set("dbA", null);
            AmbientSessionContext.Set("dbB", null);
        }
    }

    [Fact]
    public async Task 两个库的同时开启事务互不覆盖()
    {
        AmbientSessionContext.Set("dbA", null);
        AmbientSessionContext.Set("dbB", null);
        var fallbackA = new FakeSession();
        var fallbackB = new FakeSession();
        var uowA = MakeUow("dbA", fallbackA);
        var uowB = MakeUow("dbB", fallbackB);

        try
        {
            await using var scopeA = uowA.Begin();
            await using var scopeB = uowB.Begin();

            var sessionA = uowA.Current;
            var sessionB = uowB.Current;
            sessionA.ShouldNotBeSameAs(sessionB);
            sessionA.ShouldBeSameAs(AmbientSessionContext.Get("dbA")!.Session);
            sessionB.ShouldBeSameAs(AmbientSessionContext.Get("dbB")!.Session);
            sessionA.HasAmbientTransaction.ShouldBeTrue();
            sessionB.HasAmbientTransaction.ShouldBeTrue();
        }
        finally
        {
            AmbientSessionContext.Set("dbA", null);
            AmbientSessionContext.Set("dbB", null);
        }
    }

    [Fact]
    public void 注册表按名解析且未命中抛异常()
    {
        var services = new ServiceCollection();
        services.AddMultiDatabase(m =>
        {
            m.Add("orders", s => s.AddSingleton<IConnectionFactory, StubFactory>());
            m.Add("audit", s => s.AddSingleton<IConnectionFactory, StubFactory>());
        });
        using var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IDatabaseRegistry>();

        registry.Names.ShouldBe(new[] { "orders", "audit" }, ignoreOrder: true);
        registry.Get("orders").Name.ShouldBe("orders");
        registry.TryGet("audit", out var audit).ShouldBeTrue();
        audit!.Name.ShouldBe("audit");
        registry.TryGet("missing", out var missing).ShouldBeFalse();
        missing.ShouldBeNull();
        Should.Throw<KeyNotFoundException>(() => registry.Get("missing"));
    }

    [Fact]
    public void 重复名称与空配置被拒绝()
    {
        var dup = new ServiceCollection();
        Should.Throw<ArgumentException>(() => dup.AddMultiDatabase(m =>
        {
            m.Add("same", s => s.AddSingleton<IConnectionFactory, StubFactory>());
            m.Add("same", s => s.AddSingleton<IConnectionFactory, StubFactory>());
        }));

        var empty = new ServiceCollection();
        Should.Throw<ArgumentException>(() => empty.AddMultiDatabase(_ => { }));

        var blank = new ServiceCollection();
        Should.Throw<ArgumentException>(() => blank.AddMultiDatabase(
            m => m.Add("  ", s => s.AddSingleton<IConnectionFactory, StubFactory>())));
    }

    [Fact]
    public async Task 库内工作单元注入库标识后按库隔离事务()
    {
        var services = new ServiceCollection();
        services.AddMultiDatabase(m =>
        {
            m.Add("dbA", RegisterUowServices);
            m.Add("dbB", RegisterUowServices);
        });
        using var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IDatabaseRegistry>();

        try
        {
            await registry.Get("dbA").ExecuteAsync(async (spA, _) =>
            {
                await registry.Get("dbB").ExecuteAsync(async (spB, _) =>
                {
                    var uowA = spA.GetRequiredService<IUnitOfWork>();
                    var uowB = spB.GetRequiredService<IUnitOfWork>();
                    await using var txA = uowA.Begin();
                    await using var txB = uowB.Begin();
                    uowA.Current.ShouldNotBeSameAs(uowB.Current);
                    uowA.Current.ShouldBeSameAs(AmbientSessionContext.Get("dbA")!.Session);
                    uowB.Current.ShouldBeSameAs(AmbientSessionContext.Get("dbB")!.Session);
                    return 0;
                }, default);
                return 0;
            }, default);
        }
        finally
        {
            AmbientSessionContext.Set("dbA", null);
            AmbientSessionContext.Set("dbB", null);
        }
    }

    private static void RegisterUowServices(IServiceCollection s) => s
        .AddSingleton<IConnectionFactory, StubFactory>()
        .AddSingleton<IConnectionRouter, StubRouter>()
        .AddScoped<IDbSession>(_ => new FakeSession())
        .AddScoped<IUnitOfWork, UnitOfWork>()
        .AddSingleton<IRetryPolicy>(new NoRetryPolicy())
        .AddSingleton<IQueryCache>(new MemoryQueryCache())
        .AddSingleton<IReadOnlyList<ISqlInterceptor>>(Array.Empty<ISqlInterceptor>())
        .AddSingleton(new SlowQueryOptions());

    private static SessionFrame MakeFrame()
    {
        var connection = new RecordingConnection();
        var session = new DbSession(
            connection, null, new StubFactory(), new StubRouter(), null, [],
            new SlowQueryOptions(), ownsConnection: false, ownsTransaction: false);
        return new SessionFrame(session, new SavepointStack(connection, null), null);
    }

    private static UnitOfWork MakeUow(string database, IDbSession fallback) => new(
        new StubFactory(), new StubRouter(), new NoRetryPolicy(), new MemoryQueryCache(),
        [], new SlowQueryOptions(), fallback, new DatabaseIdentity(database));

    private sealed class StubFactory : IConnectionFactory
    {
        public bool HasReplica => false;
        public IDbConnection Create(ConnectionRole role = ConnectionRole.Primary) => new RecordingConnection();
    }

    private sealed class StubRouter : IConnectionRouter
    {
        public ConnectionRole Resolve(CommandSpec cmd) => ConnectionRole.Primary;
    }
}
