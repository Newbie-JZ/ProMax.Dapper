using ProMax.Dapper.Session;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.UnitTests;

public class SavepointTests
{
    [Fact]
    public async Task 保存点压入回滚与释放产生正确语句序列()
    {
        var connection = new RecordingConnection();
        connection.Open();
        var transaction = connection.BeginTransaction();
        var stack = new SavepointStack(connection, transaction);

        var first = await stack.PushAsync();
        var second = await stack.PushAsync();
        first.ShouldBe("dpm_sp_1");
        second.ShouldBe("dpm_sp_2");

        await stack.RollbackToAsync(second);
        connection.Statements.ShouldBe(new[]
        {
            "SAVEPOINT `dpm_sp_1`",
            "SAVEPOINT `dpm_sp_2`",
            "ROLLBACK TO SAVEPOINT `dpm_sp_2`",
            "RELEASE SAVEPOINT `dpm_sp_2`"
        });
        stack.Count.ShouldBe(1);

        await stack.ReleaseAsync(first);
        connection.Statements.Last().ShouldBe("RELEASE SAVEPOINT `dpm_sp_1`");
        stack.Count.ShouldBe(0);
    }

    [Fact]
    public async Task 对已释放保存点操作应抛异常()
    {
        var connection = new RecordingConnection();
        connection.Open();
        var stack = new SavepointStack(connection, connection.BeginTransaction());
        var name = await stack.PushAsync();
        await stack.ReleaseAsync(name);

        await Should.ThrowAsync<InvalidOperationException>(() => stack.ReleaseAsync(name));
    }

    [Fact]
    public async Task 无事务时压入保存点不产生语句()
    {
        var connection = new RecordingConnection();
        var stack = new SavepointStack(connection, null);

        (await stack.PushAsync()).ShouldBe("dpm_sp_1");
        connection.Statements.ShouldBeEmpty();
    }

    [Fact]
    public async Task 连续压入的保存点名唯一()
    {
        var connection = new RecordingConnection();
        connection.Open();
        var stack = new SavepointStack(connection, connection.BeginTransaction());

        var names = new[] { await stack.PushAsync(), await stack.PushAsync(), await stack.PushAsync() };
        names.Distinct().Count().ShouldBe(3);
        names.ShouldBe(new[] { "dpm_sp_1", "dpm_sp_2", "dpm_sp_3" });
    }

    [Fact]
    public async Task 回滚到外层保存点会弹出其后所有内层保存点()
    {
        var connection = new RecordingConnection();
        connection.Open();
        var stack = new SavepointStack(connection, connection.BeginTransaction());
        var outer = await stack.PushAsync();
        await stack.PushAsync();
        await stack.PushAsync();

        await stack.RollbackToAsync(outer);
        stack.Count.ShouldBe(0);
        connection.Statements.Count(s => s.StartsWith("ROLLBACK TO", StringComparison.Ordinal)).ShouldBe(1);
    }

    [Fact]
    public async Task 释放保存点严格按栈序弹出()
    {
        var connection = new RecordingConnection();
        connection.Open();
        var stack = new SavepointStack(connection, connection.BeginTransaction());
        var first = await stack.PushAsync();
        var second = await stack.PushAsync();

        await stack.ReleaseAsync(second);
        stack.Count.ShouldBe(1);
        await stack.ReleaseAsync(first);
        stack.Count.ShouldBe(0);
    }

    [Fact]
    public async Task 同步与异步路径产生相同语句序列()
    {
        var syncConnection = new RecordingConnection();
        syncConnection.Open();
        var syncStack = new SavepointStack(syncConnection, syncConnection.BeginTransaction());
        var syncName = syncStack.Push();
        syncStack.RollbackTo(syncName);

        var asyncConnection = new RecordingConnection();
        asyncConnection.Open();
        var asyncStack = new SavepointStack(asyncConnection, asyncConnection.BeginTransaction());
        var asyncName = await asyncStack.PushAsync();
        await asyncStack.RollbackToAsync(asyncName);

        asyncConnection.Statements.ShouldBe(syncConnection.Statements);
        syncConnection.Statements.ShouldBe(new[]
        {
            "SAVEPOINT `dpm_sp_1`",
            "ROLLBACK TO SAVEPOINT `dpm_sp_1`",
            "RELEASE SAVEPOINT `dpm_sp_1`"
        });
    }

    [Fact]
    public async Task 未压入时回滚到不存在名字抛异常()
    {
        var connection = new RecordingConnection();
        connection.Open();
        var stack = new SavepointStack(connection, connection.BeginTransaction());

        await Should.ThrowAsync<InvalidOperationException>(() => stack.RollbackToAsync("dpm_sp_99"));
        connection.Statements.ShouldBeEmpty();
    }
}
