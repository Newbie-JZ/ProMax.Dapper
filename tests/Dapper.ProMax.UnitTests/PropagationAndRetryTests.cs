using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Transactions;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.UnitTests;

public class PropagationAndRetryTests
{
    [Theory]
    [InlineData(Propagation.Required, false, PropagationAction.StartNew)]
    [InlineData(Propagation.Required, true, PropagationAction.Join)]
    [InlineData(Propagation.RequiresNew, false, PropagationAction.StartNew)]
    [InlineData(Propagation.RequiresNew, true, PropagationAction.StartNew)]
    [InlineData(Propagation.Supports, false, PropagationAction.Skip)]
    [InlineData(Propagation.Supports, true, PropagationAction.Join)]
    [InlineData(Propagation.NotSupported, false, PropagationAction.Skip)]
    [InlineData(Propagation.NotSupported, true, PropagationAction.Suspend)]
    [InlineData(Propagation.Mandatory, false, PropagationAction.Reject)]
    [InlineData(Propagation.Mandatory, true, PropagationAction.Join)]
    [InlineData(Propagation.Never, false, PropagationAction.Skip)]
    [InlineData(Propagation.Never, true, PropagationAction.Reject)]
    [InlineData(Propagation.Nested, false, PropagationAction.Reject)]
    [InlineData(Propagation.Nested, true, PropagationAction.Nested)]
    public void 传播行为按环境事务正确解析(
        Propagation propagation, bool hasAmbient, PropagationAction expected)
    {
        PropagationResolver.Resolve(propagation, hasAmbient).ShouldBe(expected);
    }

    [Fact]
    public async Task 不重试策略只执行一次()
    {
        var attempts = 0;
        var result = await new NoRetryPolicy().ExecuteAsync(() =>
        {
            attempts++;
            return Task.FromResult(7);
        });
        result.ShouldBe(7);
        attempts.ShouldBe(1);
    }

    [Fact]
    public async Task 指数退避策略整单元重试三次()
    {
        var attempts = 0;
        var policy = new ExponentialRetryPolicy(3, TimeSpan.FromMilliseconds(1));
        var result = await policy.ExecuteAsync(() =>
        {
            attempts++;
            return Task.FromResult(attempts == 3 ? "ok" : throw new TimeoutException());
        });
        result.ShouldBe("ok");
        attempts.ShouldBe(3);
    }

    [Fact]
    public void 非瞬时异常不重试()
    {
        var attempts = 0;
        var policy = new ExponentialRetryPolicy(5, TimeSpan.FromMilliseconds(1),
            ex => ex is TimeoutException);
        Should.Throw<InvalidOperationException>(() => policy.Execute<int>(() =>
        {
            attempts++;
            throw new InvalidOperationException();
        }));
        attempts.ShouldBe(1);
    }
}
