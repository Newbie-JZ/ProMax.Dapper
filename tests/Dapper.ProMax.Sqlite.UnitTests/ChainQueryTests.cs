using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Crud;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Query;
using Dapper.ProMax.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.Sqlite.UnitTests;

public sealed class ChainQueryTests
{
    private static async Task<(AsyncServiceScope Scope, IDbSession Session, IQueryFactory Queries, IExtendedRepository<ChainQueryEntity> Extended)> CreateDbAsync()
    {
        var services = new ServiceCollection();
        services.AddDapperProMaxSqlite(
            o => o.ConnectionStrings.Primary = "Data Source=:memory:",
            s => s.Pragmas.JournalMode = "MEMORY");
        var root = services.BuildServiceProvider();
        var scope = root.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var session = sp.GetRequiredService<IDbSession>();
        await session.ExecuteAsync(new CommandSpec(
            "CREATE TABLE chain_user (id INTEGER NOT NULL PRIMARY KEY, user_name TEXT NOT NULL, score INTEGER NOT NULL, is_deleted INTEGER NOT NULL DEFAULT 0, version INTEGER NOT NULL DEFAULT 0)"));
        await session.ExecuteAsync(new CommandSpec(
            "CREATE TABLE chain_order (id INTEGER NOT NULL PRIMARY KEY, user_id INTEGER NOT NULL, title TEXT NOT NULL)"));
        await session.ExecuteAsync(new CommandSpec(
            "INSERT INTO chain_user (id,user_name,score,is_deleted) VALUES (1,'alice',90,0),(2,'bob',60,0),(3,'carol',80,1),(4,'dave',70,0)"));
        await session.ExecuteAsync(new CommandSpec(
            "INSERT INTO chain_order (id,user_id,title) VALUES (1,1,'o1'),(2,1,'o2'),(3,2,'o3')"));
        return (scope, session, sp.GetRequiredService<IQueryFactory>(), sp.GetRequiredService<IExtendedRepository<ChainQueryEntity>>());
    }

    [Fact]
    public async Task 链式Where排序跳过取数()
    {
        var (scope, _, queries, _) = await CreateDbAsync();
        await using var _ = scope;

        var rows = await queries.Query<ChainQueryEntity>()
            .Where(x => x.Score >= 60)
            .OrderByDescending(x => x.Score)
            .Skip(1).Take(2)
            .ToListAsync();

        rows.Select(x => x.Name).ShouldBe(new[] { "dave", "bob" });
    }

    [Fact]
    public async Task 软删默认过滤且可绕过()
    {
        var (scope, _, queries, _) = await CreateDbAsync();
        await using var _ = scope;

        (await queries.Query<ChainQueryEntity>().CountAsync()).ShouldBe(3);
        (await queries.QueryIgnoringSoftDelete<ChainQueryEntity>().CountAsync()).ShouldBe(4);
    }

    [Fact]
    public async Task 投影去重与聚合()
    {
        var (scope, _, queries, _) = await CreateDbAsync();
        await using var _ = scope;

        var names = await queries.Query<ChainQueryEntity>()
            .Where(x => x.Score > 65)
            .Select(x => x.Name)
            .Distinct()
            .ToListAsync();
        names.OrderBy(x => x).ShouldBe(new[] { "alice", "dave" }.OrderBy(x => x));

        var max = await queries.Query<ChainQueryEntity>().MaxAsync(x => x.Score);
        max.ShouldBe(90);
    }

    [Fact]
    public async Task 内连接双表投影与双表条件()
    {
        var (scope, _, queries, _) = await CreateDbAsync();
        await using var _ = scope;

        var rows = await queries.Query<ChainQueryEntity>()
            .InnerJoin<ChainQueryOrderEntity>((u, o) => u.Id == o.UserId)
            .Where((u, o) => u.Score > 65)
            .Select((u, o) => new { UserName = u.Name, OrderTitle = o.Title })
            .ToListAsync();

        rows.Count.ShouldBe(2);
        rows.Select(x => x.OrderTitle).OrderBy(x => x).ShouldBe(new[] { "o1", "o2" });
    }

    [Fact]
    public async Task 表达式列更新与条件删除()
    {
        var (scope, session, _, extended) = await CreateDbAsync();
        await using var _ = scope;

        var affected = await extended.UpdateColumnsAsync(
            x => new ChainQueryEntity { Score = x.Score + 1 },
            x => x.Id == 1,
            new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc));
        affected.ShouldBe(1);
        (await session.QueryFirstOrDefaultAsync<int>(
            new CommandSpec("SELECT score FROM chain_user WHERE id = 1"))).ShouldBe(91);

        var deleted = await extended.DeleteAsync(x => x.Id == 4);
        deleted.ShouldBe(1);
        (await session.ExecuteScalarAsync<int>(
            new CommandSpec("SELECT COUNT(*) FROM chain_user WHERE id = 4"))).ShouldBe(0);
    }

    [Fact]
    public async Task 带审计人的软删除推进版本()
    {
        var (scope, session, _, extended) = await CreateDbAsync();
        await using var _ = scope;

        var entity = new ChainQueryEntity { Id = 2, Name = "bob", Score = 60 };
        (await extended.SoftDeleteAsync(entity, actorId: 99)).ShouldBe(1);

        (await session.ExecuteScalarAsync<int>(
            new CommandSpec("SELECT is_deleted FROM chain_user WHERE id = 2"))).ShouldBe(1);
        (await session.ExecuteScalarAsync<int>(
            new CommandSpec("SELECT version FROM chain_user WHERE id = 2"))).ShouldBe(1);
    }
}
