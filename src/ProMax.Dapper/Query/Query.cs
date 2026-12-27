using System.Linq.Expressions;
using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Dialects;
using ProMax.Dapper.Mapping;

namespace ProMax.Dapper.Query;

/// <summary>
/// 链式查询实现 · 表段：累积状态，终止方法经 <see cref="IDbSession"/> 执行参数化 SQL。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
internal sealed class Query<T> : IQuery<T> where T : class
{
    private readonly IDbSession _session;
    private readonly IEntityMetadataProvider _metadataProvider;
    private readonly IDbDialect _dialect;
    private readonly QueryState _state;

    /// <summary>创建查询。</summary>
    /// <param name="session">数据会话。</param>
    /// <param name="metadataProvider">元数据提供者。</param>
    /// <param name="registry">映射注册中心。</param>
    /// <param name="dialect">方言。</param>
    /// <param name="ignoreSoftDelete">是否绕过软删。</param>
    public Query(
        IDbSession session,
        IEntityMetadataProvider metadataProvider,
        IMappingRegistry registry,
        IDbDialect dialect,
        bool ignoreSoftDelete)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _metadataProvider = metadataProvider ?? throw new ArgumentNullException(nameof(metadataProvider));
        ArgumentNullException.ThrowIfNull(registry);
        _dialect = dialect ?? throw new ArgumentNullException(nameof(dialect));
        registry.Register<T>(_metadataProvider);
        _state = new QueryState(_metadataProvider.Get<T>(), dialect, ignoreSoftDelete);
    }

    /// <inheritdoc />
    public IQuery<T> Where(Expression<Func<T, bool>> predicate)
    {
        _state.AddWhere(predicate);
        return this;
    }

    /// <inheritdoc />
    public IQuery<T> OrderBy(Expression<Func<T, object?>> key)
    {
        _state.AddOrder(key, desc: false);
        return this;
    }

    /// <inheritdoc />
    public IQuery<T> OrderByDescending(Expression<Func<T, object?>> key)
    {
        _state.AddOrder(key, desc: true);
        return this;
    }

    /// <inheritdoc />
    public IQuery<T> Skip(int count)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        _state.Skip = count;
        return this;
    }

    /// <inheritdoc />
    public IQuery<T> Take(int count)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        _state.Take = count;
        return this;
    }

    /// <inheritdoc />
    public IQuery<T, T2> InnerJoin<T2>(Expression<Func<T, T2, bool>> on) where T2 : class
    {
        var rightMetadata = _metadataProvider.Get<T2>();
        _state.AddJoin<T, T2>(on, rightMetadata);
        return new Query<T, T2>(_session, _dialect, _state);
    }

    /// <inheritdoc />
    public IProjection<TResult> Select<TResult>(Expression<Func<T, TResult>> selector)
    {
        _state.SetSelect(selector);
        return new Projection<TResult>(_session, _state);
    }

    /// <inheritdoc />
    public Task<T?> FirstAsync(CancellationToken ct = default)
        => FirstCoreAsync(ct);

    /// <inheritdoc />
    public Task<T?> FirstAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
    {
        Where(predicate);
        return FirstCoreAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<T>> ToListAsync(CancellationToken ct = default)
    {
        var sql = _state.BuildSelect();
        var rows = await _session.QueryAsync<T>(new CommandSpec(sql, _state.Parameters), ct)
            .ConfigureAwait(false);
        return rows.ToList();
    }

    /// <inheritdoc />
    public async Task<bool> AnyAsync(CancellationToken ct = default)
    {
        var sql = _state.BuildCount();
        var count = await _session.ExecuteScalarAsync<int>(new CommandSpec(sql, _state.Parameters), ct)
            .ConfigureAwait(false);
        return count > 0;
    }

    /// <inheritdoc />
    public Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
    {
        Where(predicate);
        return AnyAsync(ct);
    }

    /// <inheritdoc />
    public Task<int> CountAsync(CancellationToken ct = default)
        => _session.ExecuteScalarAsync<int>(
            new CommandSpec(_state.BuildCount(), _state.Parameters), ct);

    /// <inheritdoc />
    public Task<int> CountAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
    {
        Where(predicate);
        return CountAsync(ct);
    }

    /// <inheritdoc />
    public Task<TResult?> MaxAsync<TResult>(Expression<Func<T, TResult>> selector)
        => _session.ExecuteScalarAsync<TResult?>(
            new CommandSpec(_state.BuildMax(selector), _state.Parameters), CancellationToken.None);

    private Task<T?> FirstCoreAsync(CancellationToken ct)
        => _session.QueryFirstOrDefaultAsync<T>(
            new CommandSpec(_state.BuildSelect(), _state.Parameters), ct);
}
