using ProMax.Dapper.Abstractions;

namespace ProMax.Dapper.Query;

/// <summary>
/// 链式查询实现 · 投影段：只做去重与终止，不再接受过滤与排序。
/// </summary>
/// <typeparam name="TResult">投影结果类型。</typeparam>
internal sealed class Projection<TResult> : IProjection<TResult>
{
    private readonly IDbSession _session;
    private readonly QueryState _state;

    /// <summary>创建投影构造器。</summary>
    /// <param name="session">数据会话。</param>
    /// <param name="state">查询状态。</param>
    public Projection(IDbSession session, QueryState state)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _state = state ?? throw new ArgumentNullException(nameof(state));
    }

    /// <inheritdoc />
    public IProjection<TResult> Distinct()
    {
        _state.Distinct = true;
        return this;
    }

    /// <inheritdoc />
    public async Task<List<TResult>> ToListAsync(CancellationToken ct = default)
    {
        var rows = await _session.QueryAsync<TResult>(
            new CommandSpec(_state.BuildSelect(), _state.Parameters), ct).ConfigureAwait(false);
        return rows.ToList();
    }

    /// <inheritdoc />
    public Task<TResult?> FirstAsync(CancellationToken ct = default)
        => _session.QueryFirstOrDefaultAsync<TResult?>(
            new CommandSpec(_state.BuildSelect(), _state.Parameters), ct);
}
