using System.Data;
using System.Diagnostics.CodeAnalysis;
using ProMax.Dapper.Abstractions;

namespace ProMax.Dapper.UnitTests;

/// <summary>捕获 CommandSpec 的会话替身。</summary>
internal sealed class FakeSession : IDbSession, ISessionConnectionAccessor
{
    public List<CommandSpec> Commands { get; } = new();
    /// <summary>ExecuteAsync 调用序号（从 0 起）等于该值时抛异常，用于验证 finally 清理。</summary>
    public int ThrowOnExecuteIndex { get; set; } = -1;
    public IDbConnection Connection { get; } = new RecordingConnection();
    public IDbTransaction? Transaction => null;
    public void ForcePrimaryOnce() { }
    public int ExecuteResult { get; set; } = 1;
    public bool HasAmbientTransaction => false;
    public Task<IReadOnlyList<T>> QueryAsync<T>(CommandSpec cmd, CancellationToken ct = default)
    {
        Commands.Add(cmd);
        return Task.FromResult<IReadOnlyList<T>>(Array.Empty<T>());
    }
    public Task<T?> QueryFirstOrDefaultAsync<T>(CommandSpec cmd, CancellationToken ct = default)
    {
        Commands.Add(cmd);
        return Task.FromResult<T?>(default);
    }
    public Task<int> ExecuteAsync(CommandSpec cmd, CancellationToken ct = default)
    {
        var index = Commands.Count;
        Commands.Add(cmd);
        if (index == ThrowOnExecuteIndex)
        {
            throw new InvalidOperationException("injected failure");
        }
        return Task.FromResult(ExecuteResult);
    }
    public Task<TResult> ExecuteScalarAsync<TResult>(CommandSpec cmd, CancellationToken ct = default)
    {
        Commands.Add(cmd);
        return Task.FromResult((TResult)Convert.ChangeType(ExecuteResult, typeof(TResult)));
    }
    public void Dispose() { }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
