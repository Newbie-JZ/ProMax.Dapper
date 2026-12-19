using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Transactions;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.UnitTests;

public interface ITransactionalService
{
    Task<int> OkTaskAsync();
    Task<int> FailTaskAsync();
    Task OkVoidTaskAsync();
    Task FailVoidTaskAsync();
    ValueTask OkValueTaskAsync();
    ValueTask FailValueTaskVoidAsync();
    ValueTask<int> OkValueTaskIntAsync();
    ValueTask<int> FailValueTaskAsync();
    string SyncOk();
}

public sealed class TransactionalService : ITransactionalService
{
    [Transactional(TimeoutSeconds = 5)]
    public async Task<int> OkTaskAsync()
    {
        await Task.Yield();
        return 42;
    }

    [Transactional]
    public async Task<int> FailTaskAsync()
    {
        await Task.Yield();
        throw new InvalidOperationException("fail-after-await");
    }

    [Transactional]
    public async Task OkVoidTaskAsync() => await Task.Yield();

    [Transactional]
    public async Task FailVoidTaskAsync()
    {
        await Task.Yield();
        throw new InvalidOperationException("void-task-fail");
    }

    [Transactional]
    public async ValueTask OkValueTaskAsync() => await Task.Yield();

    [Transactional]
    public async ValueTask FailValueTaskVoidAsync()
    {
        await Task.Yield();
        throw new InvalidOperationException("void-valuetask-fail");
    }

    [Transactional]
    public async ValueTask<int> OkValueTaskIntAsync()
    {
        await Task.Yield();
        return 7;
    }

    [Transactional]
    public async ValueTask<int> FailValueTaskAsync()
    {
        await Task.Yield();
        throw new InvalidOperationException("valuetask-fail");
    }

    [Transactional]
    public string SyncOk() => "ok";
}

public class TransactionInterceptorTests
{
    private static (ITransactionalService Proxy, FakeUnitOfWork Uow) CreateProxy()
    {
        var uow = new FakeUnitOfWork();
        var services = new ServiceCollection();
        services.AddSingleton<IUnitOfWork>(uow);
        services.AddTransient<ITransactionalService, TransactionalService>();
        using var provider = services.BuildServiceProvider();
        return (DispatchProxyFactory.Create<ITransactionalService, TransactionalService>(provider), uow);
    }

    [Fact]
    public async Task Task成功_await之后提交()
    {
        var (proxy, uow) = CreateProxy();
        (await proxy.OkTaskAsync()).ShouldBe(42);
        uow.Scopes[0].Commits.ShouldBe(1);
        uow.Scopes[0].Rollbacks.ShouldBe(0);
        uow.Scopes[0].Disposed.ShouldBeTrue();
    }

    [Fact]
    public async Task Task异常_回滚且不吞异常()
    {
        var (proxy, uow) = CreateProxy();
        var error = await Should.ThrowAsync<InvalidOperationException>(() => proxy.FailTaskAsync());
        error.Message.ShouldBe("fail-after-await");
        uow.Scopes[0].Rollbacks.ShouldBe(1);
        uow.Scopes[0].Commits.ShouldBe(0);
    }

    [Fact]
    public async Task ValueTask两种返回类型均能判定提交与回滚()
    {
        var (proxy, uow) = CreateProxy();
        await proxy.OkValueTaskAsync();
        uow.Scopes[0].Commits.ShouldBe(1);

        await Should.ThrowAsync<InvalidOperationException>(async () => await proxy.FailValueTaskAsync());
        uow.Scopes[1].Rollbacks.ShouldBe(1);
    }

    [Fact]
    public async Task 非泛型Task成功提交_异常回滚()
    {
        var (proxy, uow) = CreateProxy();
        await proxy.OkVoidTaskAsync();
        uow.Scopes[0].Commits.ShouldBe(1);

        await Should.ThrowAsync<InvalidOperationException>(() => proxy.FailVoidTaskAsync());
        uow.Scopes[1].Rollbacks.ShouldBe(1);
    }

    [Fact]
    public async Task ValueTask泛型成功提交_非泛型异常回滚()
    {
        var (proxy, uow) = CreateProxy();
        (await proxy.OkValueTaskIntAsync()).ShouldBe(7);
        uow.Scopes[0].Commits.ShouldBe(1);

        await Should.ThrowAsync<InvalidOperationException>(async () => await proxy.FailValueTaskVoidAsync());
        uow.Scopes[1].Rollbacks.ShouldBe(1);
    }

    [Fact]
    public async Task ValueTask四组合完成提交回滚判定()
    {
        var (proxy, uow) = CreateProxy();
        await proxy.OkVoidTaskAsync();
        uow.Scopes[0].Commits.ShouldBe(1);
        await Should.ThrowAsync<InvalidOperationException>(async () => await proxy.FailVoidTaskAsync());
        uow.Scopes[1].Rollbacks.ShouldBe(1);
        (await proxy.OkTaskAsync()).ShouldBe(42);
        uow.Scopes[2].Commits.ShouldBe(1);
        await Should.ThrowAsync<InvalidOperationException>(() => proxy.FailTaskAsync());
        uow.Scopes[3].Rollbacks.ShouldBe(1);
    }

    [Fact]
    public void 同步方法成功提交()
    {
        var (proxy, uow) = CreateProxy();
        proxy.SyncOk().ShouldBe("ok");
        uow.Scopes[0].Commits.ShouldBe(1);
    }
}
