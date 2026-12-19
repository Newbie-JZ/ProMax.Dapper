using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Bulk;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Mapping;
using Dapper.ProMax.Observability;
using Dapper.ProMax.Session;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.UnitTests;

public class BulkAndRoutingTests
{
    private static GenericBulkExecutor CreateExecutor(IDbSession session, int batchSize = 500) =>
        new(session, new ReflectionMetadataProvider(), MySqlDialect.Instance,
            new BulkDefaultsOptions { BatchSize = batchSize });

    [Fact]
    public async Task 批量插入按批大小拆分且不写计算列()
    {
        var session = new FakeSession();
        var executor = CreateExecutor(session, batchSize: 2);
        var rows = Enumerable.Range(1, 3)
            .Select(i => new UserEntity { Id = i, Name = "n" + i, LoginCount = i }).ToList();

        var affected = await executor.BulkInsertAsync(rows, new BulkOptions(BatchSize: 2));

        affected.ShouldBe(2);
        session.Commands.Count.ShouldBe(2);
        session.Commands[0].Sql.ShouldContain("INSERT INTO `dpm_user`");
        session.Commands[0].Sql.ShouldNotContain("display_name");
        session.Commands[0].Sql.ShouldContain("),(");
        session.Commands[1].Sql.ShouldNotContain("),(");
    }

    [Fact]
    public async Task 批量删除按主键分块()
    {
        var session = new FakeSession();
        var executor = CreateExecutor(session, batchSize: 2);

        await executor.BulkDeleteByKeyAsync<UserEntity>(new object[] { 1, 2, 3 }, new BulkOptions(BatchSize: 2));

        session.Commands.Count.ShouldBe(2);
        session.Commands[0].Sql.ShouldContain("IN (@k0, @k1)");
        session.Commands[1].Sql.ShouldContain("IN (@k0)");
    }

    [Fact]
    public async Task Upsert走方言原生OnDuplicateKey不依赖暂存表()
    {
        var session = new FakeSession();
        var executor = CreateExecutor(session);
        var rows = new[] { new UserEntity { Id = 1, Name = "a", LoginCount = 1 } };

        await executor.BulkUpsertAsync(rows);

        session.Commands.Count.ShouldBe(1);
        session.Commands[0].Sql.ShouldContain("ON DUPLICATE KEY UPDATE");
        session.Commands[0].Sql.ShouldNotContain("CREATE TEMPORARY TABLE");
    }

    [Fact]
    public async Task 批量更新只写指定列()
    {
        var session = new FakeSession();
        var executor = CreateExecutor(session);
        var rows = new[] { new UserEntity { Id = 1, Name = "a", LoginCount = 1 } };

        await executor.BulkUpdateAsync(rows, new[] { "LoginCount", "display_name" });

        var merge = session.Commands.Last(c => c.Sql.StartsWith("UPDATE `dpm_user`", StringComparison.Ordinal));
        merge.Sql.ShouldContain("`login_count`");
        merge.Sql.ShouldNotContain("display_name");
        merge.Sql.ShouldNotContain("`user_name`");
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
