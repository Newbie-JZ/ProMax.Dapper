using System.Reflection;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Guard;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MySqlConnector;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.Mysql.UnitTests;

/// <summary>
/// PM-1 机制对拍：MySQL 厂商规则按 Number 判定，Message 仅作非驱动异常的兜底。
/// 验证“Number 优先取代 Message 兜底”，用宿主侧中立替身隔离，不引用 Edu 业务类型。
/// </summary>
public sealed class Pm1MySqlNumberPriorityCrossCheckTests
{
    private static MySqlException MakeMySqlException(int number, string message)
    {
        var ctor = typeof(MySqlException).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            types: [typeof(MySqlErrorCode), typeof(string)],
            modifiers: null)
            ?? throw new InvalidOperationException("未找到 MySqlException(MySqlErrorCode, string) 内部构造函数");
        return (MySqlException)ctor.Invoke([(MySqlErrorCode)number, message]);
    }

    private static ConfigurableFaultGuard CreateGuard()
    {
        var services = new ServiceCollection();
        services.AddDapperProMaxMySql(o => o.ConnectionStrings.Primary = "Server=localhost;");
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<FaultGuardOptions>>().Value;
        return new ConfigurableFaultGuard(Options.Create(options));
    }

    /// <summary>验证 Number=1062 即使 Message 不含关键字也命中唯一键规则。</summary>
    [Fact]
    public void Test_Number1062WinsWhenMessageHasNoFallbackKeyword()
    {
        var guard = CreateGuard();
        var ex = MakeMySqlException(1062, "plain message without duplicate keyword");

        Should.Throw<UniqueViolationException>(() =>
            guard.ExecuteAsync<int>(() => throw ex).GetAwaiter().GetResult());
    }

    /// <summary>验证 Number=1205 时 Message 含 “Duplicate entry” 不得误判为唯一键冲突。</summary>
    [Fact]
    public void Test_MessageFallbackDoesNotOverrideNumber1205()
    {
        var guard = CreateGuard();
        var ex = MakeMySqlException(1205, "Duplicate entry 'x' for key 'PRIMARY'");

        var thrown = Should.Throw<Exception>(() =>
            guard.ExecuteAsync<int>(() => throw ex).GetAwaiter().GetResult());
        thrown.ShouldNotBeOfType<UniqueViolationException>("Number=1205 不得被 Message 关键字误判为唯一键冲突");
        thrown.ShouldBeOfType<StorageConcurrencyException>("1205 应按 Number 命中并发规则");
    }

    /// <summary>验证 Number=1213 时 Message 含 “1062” 不得误判为唯一键冲突。</summary>
    [Fact]
    public void Test_MessageFallbackDoesNotOverrideNumber1213()
    {
        var guard = CreateGuard();
        var ex = MakeMySqlException(1213, "error 1062: deadlock found");

        var thrown = Should.Throw<Exception>(() =>
            guard.ExecuteAsync<int>(() => throw ex).GetAwaiter().GetResult());
        thrown.ShouldNotBeOfType<UniqueViolationException>("Number=1213 不得被 Message 关键字误判为唯一键冲突");
        thrown.ShouldBeOfType<StorageConcurrencyException>("1213 应按 Number 命中并发规则");
    }

    /// <summary>验证非驱动异常的 Message 兜底仍生效（厂商规则保留为兜底）。</summary>
    [Fact]
    public void Test_MessageFallbackStillWorksForNonDriverException()
    {
        var guard = CreateGuard();
        var ex = new InvalidOperationException("Duplicate entry 'x' for key 'PRIMARY'");

        Should.Throw<UniqueViolationException>(() =>
            guard.ExecuteAsync<int>(() => throw ex).GetAwaiter().GetResult());
    }
}
