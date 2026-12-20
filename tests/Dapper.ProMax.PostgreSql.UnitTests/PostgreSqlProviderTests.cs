using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Bulk;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Guard;
using Dapper.ProMax.Observability;
using Dapper.ProMax.PostgreSql;
using Dapper.ProMax.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.PostgreSql.UnitTests;

public class PostgreSqlProviderTests
{
    [Fact]
    public void 方言使用双引号Lastval与65535参数上限()
    {
        var dialect = PostgreSqlDialect.Instance;
        dialect.Quote("user").ShouldBe("\"user\"");
        dialect.BuildLastInsertId("user").ShouldBe("SELECT lastval()");
        dialect.SupportsLoadData.ShouldBeTrue();
        dialect.SupportsTemporaryTableLike.ShouldBeFalse();
        dialect.MaxBindParameters.ShouldBe(65_535);
    }

    [Fact]
    public void Upsert方言使用OnConflict与Excluded()
    {
        var sql = PostgreSqlDialect.Instance.BuildUpsert(
            "t", ["id", "name"], ["id"], ["name"], "VALUES (1, 'a')");
        sql.ShouldContain("ON CONFLICT(\"id\") DO UPDATE SET");
        sql.ShouldContain("\"name\" = EXCLUDED.\"name\"");
        sql.ShouldContain("INSERT INTO \"t\"");
    }

    [Fact]
    public void Upsert缺少冲突键时抛出()
    {
        Should.Throw<ArgumentException>(() => PostgreSqlDialect.Instance.BuildUpsert(
            "t", ["name"], [], ["name"], "VALUES ('a')"));
    }

    [Fact]
    public void 连接串调优补全推荐参数且不覆盖用户显式值()
    {
        var options = new DapperExtensionsOptions();
        options.ConnectionStrings.Primary = "Host=localhost;Database=edu;Pooling=false;";
        var tuning = new PostgreSqlProviderOptions();
        var factory = new PostgreSqlConnectionFactory(
            Options.Create(options), Options.Create(tuning), new SlowQueryOptions(), new TraceSlowQuerySink());

        var tuned = factory.Tune(options.ConnectionStrings.Primary);
        var builder = new NpgsqlConnectionStringBuilder(tuned);
        builder.Pooling.ShouldBeFalse("用户显式设置不得覆盖");
        builder.SslMode.ShouldBe(SslMode.Require);
        builder.ApplicationName.ShouldBe("Dapper.ProMax");
        builder.Timezone.ShouldBe("UTC");
        builder.MaxPoolSize.ShouldBe(50);
    }

    [Fact]
    public void 保活探活参数可写入且不覆盖用户显式值()
    {
        var options = new DapperExtensionsOptions();
        options.ConnectionStrings.Primary = "Host=localhost;Database=edu;";
        var tuning = new PostgreSqlProviderOptions();
        tuning.Connection.KeepAlive = 30;
        var factory = new PostgreSqlConnectionFactory(
            Options.Create(options), Options.Create(tuning), new SlowQueryOptions(), new TraceSlowQuerySink());

        var builder = new NpgsqlConnectionStringBuilder(factory.Tune("Host=localhost;Database=edu;"));
        builder.KeepAlive.ShouldBe(30);

        var tuned = new NpgsqlConnectionStringBuilder(factory.Tune("Host=localhost;Keepalive=10;"));
        tuned.KeepAlive.ShouldBe(10, "用户显式值不得覆盖");
    }

    [Fact]
    public void 保活默认不写入连接串()
    {
        var options = new DapperExtensionsOptions();
        options.ConnectionStrings.Primary = "Host=localhost;Database=edu;";
        var factory = new PostgreSqlConnectionFactory(
            Options.Create(options), Options.Create(new PostgreSqlProviderOptions()),
            new SlowQueryOptions(), new TraceSlowQuerySink());

        factory.Tune("Host=localhost;Database=edu;")
            .Contains("Keepalive", StringComparison.OrdinalIgnoreCase).ShouldBeFalse();
    }

    [Fact]
    public async Task 注册后替换方言连接工厂与批量执行器()
    {
        var services = new ServiceCollection();
        services.AddDapperProMaxPostgreSql(
            o => o.ConnectionStrings.Primary = "Host=localhost;Database=edu;");

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;

        sp.GetRequiredService<IDbDialect>().ShouldBeOfType<PostgreSqlDialect>();
        sp.GetRequiredService<IConnectionFactory>().ShouldBeOfType<PostgreSqlConnectionFactory>();
        sp.GetRequiredService<IBulkExecutor>().ShouldBeOfType<PostgreSqlOptimizedBulkExecutor>();
        sp.GetRequiredService<IDbSession>().ShouldNotBeNull();
        var rules = sp.GetRequiredService<IOptions<FaultGuardOptions>>().Value.Rules;
        rules.ShouldContain(r => r.Name == "pg-unique-23505");
        rules.ShouldContain(r => r.Name == "pg-serialization-deadlock");
    }
}
