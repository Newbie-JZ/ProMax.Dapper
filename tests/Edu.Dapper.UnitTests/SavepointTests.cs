using Edu.Dapper.Session;
using Shouldly;
using Xunit;

namespace Edu.Dapper.UnitTests;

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
        first.ShouldBe("edu_sp_1");
        second.ShouldBe("edu_sp_2");

        await stack.RollbackToAsync(second);
        connection.Statements.ShouldBe(new[]
        {
            "SAVEPOINT `edu_sp_1`",
            "SAVEPOINT `edu_sp_2`",
            "ROLLBACK TO SAVEPOINT `edu_sp_2`",
            "RELEASE SAVEPOINT `edu_sp_2`"
        });
        stack.Count.ShouldBe(1);

        await stack.ReleaseAsync(first);
        connection.Statements.Last().ShouldBe("RELEASE SAVEPOINT `edu_sp_1`");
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
}
