using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Bulk;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Guard;
using Dapper.ProMax.Mysql;
using Dapper.ProMax.Observability;
using Dapper.ProMax.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MySqlConnector;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.Mysql.UnitTests;

public class MySqlProviderTests
{
    [Fact]
    public void 方言保持MySQL反引号与LastInsertId()
    {
        var dialect = MySqlDialect.Instance;
        dialect.Quote("user").ShouldBe("`user`");
        dialect.Name.ShouldBe(nameof(MySqlDialect));
        dialect.SupportsLoadData.ShouldBeTrue();
        dialect.SupportsTemporaryTableLike.ShouldBeTrue();
        dialect.MaxBindParameters.ShouldBe(65_535);
    }

    [Fact]
    public void Upsert方言使用OnDuplicateKeyUpdate()
    {
        var sql = MySqlDialect.Instance.BuildUpsert(
            "t", ["id", "name"], ["id"], ["name"], "VALUES (1, 'a')");
        sql.ShouldContain("ON DUPLICATE KEY UPDATE");
        sql.ShouldContain("`name` = VALUES(`name`)");
        sql.ShouldContain("INSERT INTO `t`");
    }

    [Fact]
    public void 连接串调优补全推荐参数且不覆盖用户显式值()
    {
        var options = new DapperExtensionsOptions();
        options.ConnectionStrings.Primary = "Server=localhost;Database=edu;Pooling=false;";
        var tuning = new MySqlProviderOptions();
        var factory = new MySqlConnectionFactory(
            Options.Create(options), Options.Create(tuning), new SlowQueryOptions(), new TraceSlowQuerySink());

        var tuned = factory.Tune(options.ConnectionStrings.Primary);
        var builder = new MySqlConnectionStringBuilder(tuned);
        builder.Pooling.ShouldBeFalse("用户显式设置不得覆盖");
        builder.AllowUserVariables.ShouldBeTrue();
        builder.ConvertZeroDateTime.ShouldBeTrue();
        builder.CharacterSet.ShouldBe("utf8mb4");
        builder.MaximumPoolSize.ShouldBe(50u);
    }

    [Fact]
    public void KeepAlive探活参数可写入且不覆盖用户显式值()
    {
        var options = new DapperExtensionsOptions();
        options.ConnectionStrings.Primary = "Server=localhost;Database=edu;";
        var tuning = new MySqlProviderOptions();
        tuning.Connection.KeepAlive = 60;
        var factory = new MySqlConnectionFactory(
            Options.Create(options), Options.Create(tuning), new SlowQueryOptions(), new TraceSlowQuerySink());

        var builder = new MySqlConnectionStringBuilder(factory.Tune("Server=localhost;Database=edu;"));
        builder.Keepalive.ShouldBe(60u);

        var tuned = new MySqlConnectionStringBuilder(factory.Tune("Server=localhost;KeepAlive=15;"));
        tuned.Keepalive.ShouldBe(15u, "用户显式值不得覆盖");
    }

    [Fact]
    public void KeepAlive默认不写入连接串()
    {
        var options = new DapperExtensionsOptions();
        options.ConnectionStrings.Primary = "Server=localhost;Database=edu;";
        var factory = new MySqlConnectionFactory(
            Options.Create(options), Options.Create(new MySqlProviderOptions()),
            new SlowQueryOptions(), new TraceSlowQuerySink());

        var tuned = factory.Tune("Server=localhost;Database=edu;");
        new MySqlConnectionStringBuilder(tuned).Keepalive.ShouldBe(0u);
    }

    [Fact]
    public async Task 注册后替换方言连接工厂与批量执行器()
    {
        var services = new ServiceCollection();
        services.AddDapperProMaxMySql(
            o => o.ConnectionStrings.Primary = "Server=localhost;Database=edu;");

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService<IDbDialect>().ShouldBeOfType<MySqlDialect>();
        scope.ServiceProvider.GetRequiredService<IConnectionFactory>().ShouldBeOfType<MySqlConnectionFactory>();
        scope.ServiceProvider.GetRequiredService<IBulkExecutor>().ShouldBeOfType<MySqlOptimizedBulkExecutor>();
        scope.ServiceProvider.GetRequiredService<StagingTableManager>().ShouldNotBeNull();
        // 可配置适配：验证 MySQL 厂商规则已注册
        var rules = scope.ServiceProvider.GetRequiredService<IOptions<FaultGuardOptions>>().Value.Rules;
        rules.ShouldContain(r => r.Name == "mysql-unique-1062");
        rules.ShouldContain(r => r.Name == "mysql-lock-conflict");
    }
}
