using System.Data;
using System.Diagnostics.CodeAnalysis;
using ProMax.Dapper.Abstractions;

namespace ProMax.Dapper.UnitTests;

/// <summary>可观测的事务作用域替身。</summary>
internal sealed class FakeScope : IUnitOfWorkScope
{
    public int Commits { get; private set; }
    public int Rollbacks { get; private set; }
    public bool Disposed { get; private set; }
    public Task CommitAsync(CancellationToken ct = default) { Commits++; return Task.CompletedTask; }
    public Task RollbackAsync(CancellationToken ct = default) { Rollbacks++; return Task.CompletedTask; }
    public ValueTask DisposeAsync() { Disposed = true; return ValueTask.CompletedTask; }
}
