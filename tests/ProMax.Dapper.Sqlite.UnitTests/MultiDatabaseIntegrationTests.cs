using ProMax.Dapper.Abstractions;
using ProMax.Dapper.DependencyInjection;
using ProMax.Dapper.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.Sqlite.UnitTests;

/// <summary>多库端到端：不同库使用不同 SQLite 连接串，数据互不串扰。</summary>
public class MultiDatabaseIntegrationTests
{
    [Fact]
    public async Task 两个库的同名仓储写入各自库且数据隔离()
    {
        var services = new ServiceCollection();
        services.AddMultiDatabase(m =>
        {
            m.Add("dbA", s => s.AddDapperProMaxSqlite(
                o => o.ConnectionStrings.Primary = "Data Source=file:multidb_a?mode=memory&cache=shared",
                p => p.Pragmas.JournalMode = "MEMORY"));
            m.Add("dbB", s => s.AddDapperProMaxSqlite(
                o => o.ConnectionStrings.Primary = "Data Source=file:multidb_b?mode=memory&cache=shared",
                p => p.Pragmas.JournalMode = "MEMORY"));
        });
        using var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IDatabaseRegistry>();

        // 建表与各库独立写入（同连接串在 cache=shared 下跨连接共享）。
        await registry.Get("dbA").ExecuteAsync(async (sp, ct) =>
        {
            var session = sp.GetRequiredService<IDbSession>();
            await session.ExecuteAsync("DROP TABLE IF EXISTS marker; CREATE TABLE marker (name TEXT);", ct: ct);
            await session.ExecuteAsync("INSERT INTO marker(name) VALUES ('from-A');", ct: ct);
            return 0;
        });

        await registry.Get("dbB").ExecuteAsync(async (sp, ct) =>
        {
            var session = sp.GetRequiredService<IDbSession>();
            await session.ExecuteAsync("DROP TABLE IF EXISTS marker; CREATE TABLE marker (name TEXT);", ct: ct);
            await session.ExecuteAsync("INSERT INTO marker(name) VALUES ('from-B');", ct: ct);
            return 0;
        });

        var a = await registry.Get("dbA").ExecuteAsync(async (sp, ct) =>
            (await sp.GetRequiredService<IDbSession>()
                .QueryAsync<string>("SELECT name FROM marker;", ct: ct)).Single(), default);
        var b = await registry.Get("dbB").ExecuteAsync(async (sp, ct) =>
            (await sp.GetRequiredService<IDbSession>()
                .QueryAsync<string>("SELECT name FROM marker;", ct: ct)).Single(), default);

        a.ShouldBe("from-A");
        b.ShouldBe("from-B");
    }

    [Fact]
    public async Task 跨库同时开启事务时各自会话不串库()
    {
        var services = new ServiceCollection();
        services.AddMultiDatabase(m =>
        {
            m.Add("txA", s => s.AddDapperProMaxSqlite(
                o => o.ConnectionStrings.Primary = "Data Source=file:multidb_txa?mode=memory&cache=shared",
                p => p.Pragmas.JournalMode = "MEMORY"));
            m.Add("txB", s => s.AddDapperProMaxSqlite(
                o => o.ConnectionStrings.Primary = "Data Source=file:multidb_txB?mode=memory&cache=shared",
                p => p.Pragmas.JournalMode = "MEMORY"));
        });
        using var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IDatabaseRegistry>();

        await registry.Get("txA").ExecuteAsync(async (sp, _) =>
        {
            await sp.GetRequiredService<IDbSession>()
                .ExecuteAsync("DROP TABLE IF EXISTS t; CREATE TABLE t (name TEXT);");
            return 0;
        });

        var result = await registry.Get("txA").ExecuteAsync(async (spA, _) =>
        {
            var uowA = spA.GetRequiredService<IUnitOfWork>();
            await using var txA = uowA.Begin();

            return await registry.Get("txB").ExecuteAsync(async (spB, _) =>
            {
                var uowB = spB.GetRequiredService<IUnitOfWork>();
                await using var txB = uowB.Begin();

                var sessionA = uowA.Current;
                var sessionB = uowB.Current;
                sessionA.ShouldNotBeSameAs(sessionB);
                sessionA.ShouldBeSameAs(ProMax.Dapper.Session.AmbientSessionContext.Get("txA")!.Session);
                sessionB.ShouldBeSameAs(ProMax.Dapper.Session.AmbientSessionContext.Get("txB")!.Session);

                await sessionA.ExecuteAsync("INSERT INTO t(name) VALUES ('in-tx-A');");
                await txA.CommitAsync();
                return 0;
            }, default);
        }, default);

        result.ShouldBe(0);
        var rows = await registry.Get("txA").ExecuteAsync(async (sp, _) =>
            await sp.GetRequiredService<IDbSession>().QueryAsync<string>("SELECT name FROM t;"), default);
        rows.ShouldHaveSingleItem().ShouldBe("in-tx-A");

        ProMax.Dapper.Session.AmbientSessionContext.Set("txA", null);
        ProMax.Dapper.Session.AmbientSessionContext.Set("txB", null);
    }
}
