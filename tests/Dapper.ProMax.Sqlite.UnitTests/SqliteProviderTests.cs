using System.Data;
using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Bulk;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Guard;
using Dapper.ProMax.Mapping;
using Dapper.ProMax.Observability;
using Dapper.ProMax.Session;
using Dapper.ProMax.Sqlite;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.Sqlite.UnitTests;

public class SqliteProviderTests
{
    [Fact]
    public void 方言使用双引号与LastInsertRowid且参数上限999()
    {
        var dialect = SqliteDialect.Instance;
        dialect.Quote("user").ShouldBe("\"user\"");
        dialect.BuildLastInsertId("user").ShouldBe("SELECT last_insert_rowid()");
        dialect.SupportsLoadData.ShouldBeFalse();
        dialect.SupportsTemporaryTableLike.ShouldBeFalse();
        dialect.MaxBindParameters.ShouldBe(999);
    }

    [Fact]
    public void Upsert方言使用OnConflict与Excluded()
    {
        var sql = SqliteDialect.Instance.BuildUpsert(
            "user", ["id", "name"], ["id"], ["name"], "VALUES (1, 'a')");
        sql.ShouldContain("ON CONFLICT(\"id\") DO UPDATE SET");
        sql.ShouldContain("\"name\" = excluded.\"name\"");
        sql.ShouldNotContain("VALUES(");
    }

    [Fact]
    public void Upsert缺少冲突键时抛出()
    {
        Should.Throw<ArgumentException>(() => SqliteDialect.Instance.BuildUpsert(
            "user", ["name"], [], ["name"], "VALUES ('a')"));
    }

    [Fact]
    public async Task 连接工厂应用WAL与PRAGMA调优()
    {
        var services = new ServiceCollection();
        services.AddDapperProMaxSqlite(
            o => o.ConnectionStrings.Primary = "Data Source=:memory:",
            s => s.Pragmas.JournalMode = "MEMORY");

        await using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IConnectionFactory>();
        using var connection = Unwrap(factory.Create());

        Scalar(connection, "PRAGMA foreign_keys").ShouldBe(1L);
        Scalar(connection, "PRAGMA busy_timeout").ShouldBe(5000L);
        Scalar(connection, "PRAGMA synchronous").ShouldBe(1L); // NORMAL=1
        Scalar(connection, "PRAGMA temp_store").ShouldBe(2L);  // MEMORY=2
    }

    [Fact]
    public async Task 端到端批量插入与Upsert幂等()
    {
        var services = new ServiceCollection();
        services.AddDapperProMaxSqlite(
            o => o.ConnectionStrings.Primary = "Data Source=:memory:",
            s => s.Pragmas.JournalMode = "MEMORY");

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;

        var session = sp.GetRequiredService<IDbSession>();
        await session.ExecuteAsync(new CommandSpec(
            "CREATE TABLE item (id INTEGER NOT NULL PRIMARY KEY, name TEXT NOT NULL, qty INTEGER NOT NULL)"));

        var bulk = sp.GetRequiredService<IBulkExecutor>();
        var inserted = await bulk.BulkInsertAsync(new[]
        {
            new Item { Id = 1, Name = "a", Qty = 1 },
            new Item { Id = 2, Name = "b", Qty = 2 }
        });
        inserted.ShouldBe(2);
        Scalar(ConnectionOf(session), "SELECT COUNT(*) FROM item").ShouldBe(2L);

        var upserted = await bulk.BulkUpsertAsync(new[]
        {
            new Item { Id = 1, Name = "a2", Qty = 9 }, // 冲突更新
            new Item { Id = 3, Name = "c", Qty = 3 }   // 新插入
        });
        upserted.ShouldBe(2);
        var connection = ConnectionOf(session);
        Scalar(connection, "SELECT COUNT(*) FROM item").ShouldBe(3L);
        Scalar(connection, "SELECT qty FROM item WHERE id = 1").ShouldBe(9L);
        Text(connection, "SELECT name FROM item WHERE id = 3").ShouldBe("c");
    }

    [Fact]
    public async Task 批量插入按参数上限收紧分批()
    {
        var services = new ServiceCollection();
        services.AddDapperProMaxSqlite(
            o => o.ConnectionStrings.Primary = "Data Source=:memory:",
            s => s.Pragmas.JournalMode = "MEMORY");

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var session = sp.GetRequiredService<IDbSession>();
        await session.ExecuteAsync(new CommandSpec(
            "CREATE TABLE item (id INTEGER NOT NULL PRIMARY KEY, name TEXT NOT NULL, qty INTEGER NOT NULL)"));

        var bulk = sp.GetRequiredService<IBulkExecutor>();
        // 3 列 × 每行 3 参数，999 上限 → 每批 333 行；显式 BatchSize=2 更小，取 2。
        var rows = Enumerable.Range(1, 5)
            .Select(i => new Item { Id = i, Name = "n" + i, Qty = i }).ToList();
        var inserted = await bulk.BulkInsertAsync(rows, new BulkOptions(BatchSize: 2));
        inserted.ShouldBe(5);
        Scalar(ConnectionOf(session), "SELECT COUNT(*) FROM item").ShouldBe(5L);
    }

    [Fact]
    public async Task 注册后替换方言连接工厂批量执行器与重试策略()
    {
        var services = new ServiceCollection();
        services.AddDapperProMaxSqlite(
            o => o.ConnectionStrings.Primary = "Data Source=:memory:");

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;

        sp.GetRequiredService<IDbDialect>().ShouldBeOfType<SqliteDialect>();
        sp.GetRequiredService<IConnectionFactory>().ShouldBeOfType<SqliteConnectionFactory>();
        sp.GetRequiredService<IBulkExecutor>().ShouldBeOfType<SqliteOptimizedBulkExecutor>();
        sp.GetRequiredService<Transactions.IRetryPolicy>().ShouldNotBeNull();
        sp.GetRequiredService<IConnectionFactory>().HasReplica.ShouldBeFalse();
        var rules = sp.GetRequiredService<IOptions<FaultGuardOptions>>().Value.Rules;
        rules.ShouldContain(r => r.Name == "sqlite-unique");
        rules.ShouldContain(r => r.Name == "sqlite-busy-locked");
    }

    private static SqliteConnection ConnectionOf(IDbSession session) =>
        Unwrap(((ISessionConnectionAccessor)session).Connection);

    private static SqliteConnection Unwrap(System.Data.IDbConnection connection) =>
        (SqliteConnection)(connection is ProfiledDbConnection profiled ? profiled.Inner : connection);

    private static long Scalar(SqliteConnection connection, string sql) =>
        Convert.ToInt64(Raw(connection, sql));

    private static string Text(SqliteConnection connection, string sql) =>
        Convert.ToString(Raw(connection, sql)) ?? string.Empty;

    private static object Raw(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar() ?? throw new InvalidOperationException($"查询无结果：{sql}");
    }

    [Table("item")]
    private sealed class Item
    {
        [ExplicitKey]
        public int Id { get; set; }

        [Column("name")]
        public string Name { get; set; } = string.Empty;

        [Column("qty")]
        public int Qty { get; set; }
    }
}
