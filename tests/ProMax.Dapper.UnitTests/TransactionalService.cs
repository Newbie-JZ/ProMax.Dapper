using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Transactions;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.UnitTests;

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
