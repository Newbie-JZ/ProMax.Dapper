using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Guard;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.UnitTests;

public class SqlGuardTests
{
    private static SqlGuard CreateGuard() => new(Options.Create(new SqlGuardOptions()));

    [Fact]
    public void 无WHERE的UPDATE被拦截()
    {
        var guard = CreateGuard();
        Should.Throw<DangerousSqlException>(() =>
            guard.Validate(new CommandSpec("UPDATE users SET name = 'x'")));
    }

    [Fact]
    public void 无WHERE的DELETE被拦截()
    {
        var guard = CreateGuard();
        Should.Throw<DangerousSqlException>(() =>
            guard.Validate(new CommandSpec("DELETE FROM users")));
    }

    [Fact]
    public void 带WHERE的DML放行()
    {
        var guard = CreateGuard();
        Should.NotThrow(() => guard.Validate(new CommandSpec("UPDATE users SET name='x' WHERE id = 1")));
        Should.NotThrow(() => guard.Validate(new CommandSpec("DELETE FROM users WHERE id = 1")));
    }

    [Fact]
    public void 注释包裹的无WHEREDML仍被拦截()
    {
        var guard = CreateGuard();
        Should.Throw<DangerousSqlException>(() =>
            guard.Validate(new CommandSpec("/* comment */ DELETE FROM users -- comment")));
    }

    [Fact]
    public void SELECT与普通标识符不误伤()
    {
        var guard = CreateGuard();
        Should.NotThrow(() => guard.Validate(new CommandSpec("SELECT * FROM updated_at")));
        Should.NotThrow(() => guard.Validate(new CommandSpec("SELECT COUNT(*) FROM users")));
    }
}
