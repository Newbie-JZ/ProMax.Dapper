using Dapper.ProMax.Abstractions;

namespace Dapper.ProMax.Session;

/// <summary>
/// 环境会话代理：优先用 AmbientSessionContext.Current（事务会话），无事务时用构造时传入的真实 fallback。
/// <para>不依赖 DI 解析，避免 IUnitOfWork ↔ IDbSession 循环依赖；由宿主注册时显式提供 fallback。</para>
/// </summary>
public sealed class AmbientDbSession : IDbSession
{
    private readonly IDbSession _fallback;
    private readonly string _database;

    public AmbientDbSession(IDbSession fallback, DatabaseIdentity? database = null)
    {
        _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
        _database = database?.Name ?? AmbientSessionContext.DefaultDatabase;
    }

    private IDbSession Current => AmbientSessionContext.Get(_database)?.Session ?? _fallback;

    public bool HasAmbientTransaction => Current.HasAmbientTransaction;
    public Task<IReadOnlyList<T>> QueryAsync<T>(CommandSpec cmd, CancellationToken ct = default)
        => Current.QueryAsync<T>(cmd, ct);
    public Task<T?> QueryFirstOrDefaultAsync<T>(CommandSpec cmd, CancellationToken ct = default)
        => Current.QueryFirstOrDefaultAsync<T>(cmd, ct);
    public Task<int> ExecuteAsync(CommandSpec cmd, CancellationToken ct = default)
        => Current.ExecuteAsync(cmd, ct);
    public Task<TResult> ExecuteScalarAsync<TResult>(CommandSpec cmd, CancellationToken ct = default)
        => Current.ExecuteScalarAsync<TResult>(cmd, ct);
    public void Dispose() { }
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
