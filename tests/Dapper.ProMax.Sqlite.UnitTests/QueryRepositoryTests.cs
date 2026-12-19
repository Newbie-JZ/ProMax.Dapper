using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Crud;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Mapping;
using Dapper.ProMax.Query;
using Dapper.ProMax.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.Sqlite.UnitTests;

public class QueryRepositoryTests
{
    private static async Task<AsyncServiceScope> CreateScopeAsync()
    {
        var services = new ServiceCollection();
        services.AddDapperProMaxSqlite(
            o => o.ConnectionStrings.Primary = "Data Source=:memory:",
            s => s.Pragmas.JournalMode = "MEMORY");
        var provider = services.BuildServiceProvider();
        var scope = provider.CreateAsyncScope();
        var session = scope.ServiceProvider.GetRequiredService<IDbSession>();
        await session.ExecuteAsync(new CommandSpec(
            "CREATE TABLE q_item (id INTEGER NOT NULL PRIMARY KEY, name TEXT NOT NULL, score INTEGER NOT NULL)"));
        for (var i = 1; i <= 10; i++)
        {
            await session.ExecuteAsync(new CommandSpec(
                $"INSERT INTO q_item (id, name, score) VALUES ({i}, 'n{i}', {i * 10})"));
        }
        return scope;
    }

    [Fact]
    public void 谓词编译为参数化SQL且类型安全()
    {
        var bag = new PredicateParameterBag();
        var predicate = PredicateBuilder<QueryTestEntity>.Gt(x => x.Score, 50)
            .And(PredicateBuilder<QueryTestEntity>.Like(x => x.Name, "n8"));
        var sql = predicate.Compile(new ReflectionMetadataProvider().Get<QueryTestEntity>(), SqliteDialect.Instance, bag);

        sql.ShouldContain("\"score\" > @p0");
        sql.ShouldContain("\"name\" LIKE @p1");
        sql.ShouldContain("AND");
        bag.Parameters.ParameterNames.ShouldContain("p0");
        bag.Parameters.ParameterNames.ShouldContain("p1");
    }

    [Fact]
    public async Task 谓词查询与计数正确()
    {
        await using var scope = await CreateScopeAsync();
        var repo = scope.ServiceProvider.GetRequiredService<IQueryRepository<QueryTestEntity>>();

        var matched = await repo.QueryAsync(
            PredicateBuilder<QueryTestEntity>.Ge(x => x.Score, 80));
        matched.Count.ShouldBe(3); // score 80,90,100

        var count = await repo.CountAsync(
            PredicateBuilder<QueryTestEntity>.Lt(x => x.Score, 30));
        count.ShouldBe(2); // score 10,20
    }

    [Fact]
    public async Task 偏移分页返回总数与正确页数据()
    {
        await using var scope = await CreateScopeAsync();
        var repo = scope.ServiceProvider.GetRequiredService<IQueryRepository<QueryTestEntity>>();

        var page2 = await repo.QueryPageAsync(new PageSpec(Page: 2, PageSize: 3));

        page2.Total.ShouldBe(10);
        page2.Items.Count.ShouldBe(3);
        page2.Items[0].Id.ShouldBe(4);
        page2.Page.ShouldBe(2);
    }

    [Fact]
    public async Task 键集游标分页深页无偏移且带谓词()
    {
        await using var scope = await CreateScopeAsync();
        var repo = scope.ServiceProvider.GetRequiredService<IQueryRepository<QueryTestEntity>>();

        var first = await repo.QueryCursorPageAsync(
            new CursorPageSpec(OrderByMember: nameof(QueryTestEntity.Id), AfterValue: null, Take: 3),
            PredicateBuilder<QueryTestEntity>.Ge(x => x.Score, 40));
        first.Items.Select(x => x.Id).ShouldBe(new[] { 4, 5, 6 });
        first.Total.ShouldBeNull();

        var lastId = first.Items.Last().Id;
        var second = await repo.QueryCursorPageAsync(
            new CursorPageSpec(OrderByMember: nameof(QueryTestEntity.Id), AfterValue: lastId, Take: 3),
            PredicateBuilder<QueryTestEntity>.Ge(x => x.Score, 40));
        second.Items.Select(x => x.Id).ShouldBe(new[] { 7, 8, 9 });
    }

    [Fact]
    public async Task IN谓词与空集合处理()
    {
        await using var scope = await CreateScopeAsync();
        var repo = scope.ServiceProvider.GetRequiredService<IQueryRepository<QueryTestEntity>>();

        var inResult = await repo.QueryAsync(
            PredicateBuilder<QueryTestEntity>.In(x => x.Id, new[] { 2, 4, 6 }));
        inResult.Select(x => x.Id).ShouldBe(new[] { 2, 4, 6 });

        var emptyResult = await repo.QueryAsync(
            PredicateBuilder<QueryTestEntity>.In(x => x.Id, Array.Empty<int>()));
        emptyResult.ShouldBeEmpty();
    }
}
