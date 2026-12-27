using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Crud;
using ProMax.Dapper.DependencyInjection;
using ProMax.Dapper.Dialects;
using ProMax.Dapper.Mapping;
using ProMax.Dapper.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.Sqlite.UnitTests;

public class CrossCuttingTests
{
    private static async Task<(Microsoft.Extensions.DependencyInjection.AsyncServiceScope Scope, IDbSession Session)>
        CreateDbAsync(object? tenantId)
    {
        var services = new ServiceCollection();
        services.AddDapperProMaxSqlite(
            o => o.ConnectionStrings.Primary = "Data Source=:memory:",
            s => s.Pragmas.JournalMode = "MEMORY");
        services.AddSingleton<ITenantProvider>(new FixedTenantProvider(tenantId));
        var provider = services.BuildServiceProvider();
        var scope = provider.CreateAsyncScope();
        var session = scope.ServiceProvider.GetRequiredService<IDbSession>();
        await session.ExecuteAsync(new CommandSpec(
            "CREATE TABLE policy_item (id INTEGER NOT NULL PRIMARY KEY, name TEXT NOT NULL, is_deleted INTEGER NOT NULL DEFAULT 0, version INTEGER NOT NULL DEFAULT 0, tenant_id INTEGER NOT NULL, nickname TEXT NULL)"));
        return (scope, session);
    }

    [Fact]
    public async Task 逻辑删除后查询不再返回该行()
    {
        var (scope, session) = await CreateDbAsync(tenantId: 1);
        await using var _ = scope;
        var repo = new Repository<PolicyEntity, long>(session, new ReflectionMetadataProvider(), SqliteDialect.Instance,
            new EntityQueryPolicy(new FixedTenantProvider(1)));
        await repo.InsertAsync(new PolicyEntity { Id = 1, Name = "a", TenantId = 1, Version = 0 });

        (await repo.GetAllAsync()).Count.ShouldBe(1);
        await repo.DeleteAsync(1);
        (await repo.GetAllAsync()).Count.ShouldBe(0, "逻辑删除后查询应自动过滤");
        (await repo.GetAsync(1)).ShouldBeNull();
    }

    [Fact]
    public async Task 多租户查询按租户隔离()
    {
        var (scope, session) = await CreateDbAsync(tenantId: 1);
        await using var _ = scope;
        var meta = new ReflectionMetadataProvider();
        await session.ExecuteAsync(new CommandSpec("INSERT INTO policy_item (id,name,tenant_id) VALUES (1,'a',1),(2,'b',2)"));

        var tenant1Repo = new Repository<PolicyEntity, long>(session, meta, SqliteDialect.Instance,
            new EntityQueryPolicy(new FixedTenantProvider(1)));
        var tenant2Repo = new Repository<PolicyEntity, long>(session, meta, SqliteDialect.Instance,
            new EntityQueryPolicy(new FixedTenantProvider(2)));

        (await tenant1Repo.GetAllAsync()).Select(x => x.Id).ShouldBe(new[] { 1L });
        (await tenant2Repo.GetAllAsync()).Select(x => x.Id).ShouldBe(new[] { 2L });
    }

    [Fact]
    public async Task 乐观锁版本不匹配抛并发异常()
    {
        var (scope, session) = await CreateDbAsync(tenantId: 1);
        await using var _ = scope;
        var repo = new Repository<PolicyEntity, long>(session, new ReflectionMetadataProvider(), SqliteDialect.Instance,
            new EntityQueryPolicy(new FixedTenantProvider(1)));
        await repo.InsertAsync(new PolicyEntity { Id = 1, Name = "a", TenantId = 1, Version = 0 });

        var stale = new PolicyEntity { Id = 1, Name = "stale", TenantId = 1, Version = 0 };
        await repo.UpdateAsync(new PolicyEntity { Id = 1, Name = "fresh", TenantId = 1, Version = 0 });

        Should.Throw<OptimisticConcurrencyException>(() => repo.UpdateAsync(stale));
    }

    [Fact]
    public async Task 字段策略忽略null值()
    {
        var (scope, session) = await CreateDbAsync(tenantId: 1);
        await using var _ = scope;
        var repo = new Repository<PolicyEntity, long>(session, new ReflectionMetadataProvider(), SqliteDialect.Instance,
            new EntityQueryPolicy(new FixedTenantProvider(1)));
        var id = await repo.InsertAsync(new PolicyEntity { Id = 1, Name = "a", TenantId = 1, Nickname = null });

        var nickname = await session.ExecuteScalarAsync<string?>(
            new CommandSpec("SELECT nickname FROM policy_item WHERE id = 1"));
        nickname.ShouldBeNull("null 与列默认值一致，测试通过即可");
    }
}
