using Edu.Dapper.Abstractions;
using Edu.Dapper.Bulk;
using Edu.Dapper.DependencyInjection;
using Edu.Dapper.Mapping;
using Edu.Dapper.Observability;
using Edu.Dapper.Session;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace Edu.Dapper.UnitTests;

public class BulkAndRoutingTests
{
    [Fact]
    public async Task 批量插入按批大小拆分且不写计算列()
    {
        var session = new FakeSession();
        var provider = new ReflectionMetadataProvider();
        var executor = new MySqlBulkExecutor(
            session, provider, new BulkDefaultsOptions { BatchSize = 2 }, new StagingTableManager(session));
        var rows = Enumerable.Range(1, 3)
            .Select(i => new UserEntity { Id = i, Name = "n" + i, LoginCount = i }).ToList();

        var affected = await executor.BulkInsertAsync(rows, new BulkOptions(BatchSize: 2));

        affected.ShouldBe(2);
        session.Commands.Count.ShouldBe(2);
        session.Commands[0].Sql.ShouldContain("INSERT INTO `edu_user`");
        session.Commands[0].Sql.ShouldNotContain("display_name");
        session.Commands[0].Sql.ShouldContain("),(");
        session.Commands[1].Sql.ShouldNotContain("),(");
    }

    [Fact]
    public async Task 批量删除按主键分块()
    {
        var session = new FakeSession();
        var provider = new ReflectionMetadataProvider();
        var executor = new MySqlBulkExecutor(
            session, provider, new BulkDefaultsOptions { BatchSize = 2 }, new StagingTableManager(session));

        await executor.BulkDeleteByKeyAsync<UserEntity>(new object[] { 1, 2, 3 }, new BulkOptions(BatchSize: 2));

        session.Commands.Count.ShouldBe(2);
        session.Commands[0].Sql.ShouldContain("IN (@k0, @k1)");
        session.Commands[1].Sql.ShouldContain("IN (@k0)");
    }

    [Fact]
    public void 未配置副本时路由回落主库()
    {
        var options = new DapperExtensionsOptions();
        options.ConnectionStrings.Primary = "Server=localhost;Database=edu;";
        var factory = new ConnectionFactory(
            Options.Create(options), new SlowQueryOptions(), new SerilogSlowQuerySink());
        var router = new ConnectionRouter(factory);

        router.Resolve(new CommandSpec("SELECT 1", PreferReplica: true)).ShouldBe(ConnectionRole.Primary);
        factory.CreateMySql(ConnectionRole.Replica).ConnectionString.ShouldBe(options.ConnectionStrings.Primary);
    }

    [Fact]
    public void 配置副本后只读命令路由到副本()
    {
        var options = new DapperExtensionsOptions();
        options.ConnectionStrings.Primary = "Server=primary;Database=edu;";
        options.ConnectionStrings.Replica = "Server=replica;Database=edu;";
        var factory = new ConnectionFactory(
            Options.Create(options), new SlowQueryOptions(), new SerilogSlowQuerySink());
        var router = new ConnectionRouter(factory);

        router.Resolve(new CommandSpec("SELECT 1", PreferReplica: true)).ShouldBe(ConnectionRole.Replica);
        factory.HasReplica.ShouldBeTrue();
    }
}
