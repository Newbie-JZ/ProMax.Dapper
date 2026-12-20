using System.Data;
using System.Diagnostics.CodeAnalysis;
using Dapper.ProMax.Abstractions;

namespace Dapper.ProMax.UnitTests;

/// <summary>工作单元替身，按调用顺序返回作用域。</summary>
internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public List<FakeScope> Scopes { get; } = new();
    public List<Func<CancellationToken, Task>> Callbacks { get; } = new();
    public IDbSession Current => new FakeSession();
    public IUnitOfWorkScope Begin(TransactionOptions? options = null)
    {
        var scope = new FakeScope();
        Scopes.Add(scope);
        return scope;
    }
    public async Task<TResult> InTransactionAsync<TResult>(
        Func<Task<TResult>> work, TransactionOptions? options = null, CancellationToken ct = default) => await work();
    public async Task AfterCommitAsync(Func<CancellationToken, Task> callback, CancellationToken ct = default)
    {
        Callbacks.Add(callback);
        await Task.CompletedTask;
    }
    public void Dispose() { }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
