using System.Linq.Expressions;
using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Dialects;

namespace Dapper.ProMax.Query;

/// <summary>
/// 链式查询实现 · 双表段：共享表段状态，仅暴露双表可用操作。
/// </summary>
/// <typeparam name="T">主表实体类型。</typeparam>
/// <typeparam name="T2">右表实体类型。</typeparam>
internal sealed class Query<T, T2> : IQuery<T, T2> where T : class where T2 : class
{
    private readonly IDbSession _session;
    private readonly IDbDialect _dialect;
    private readonly QueryState _state;

    /// <summary>创建双表查询。</summary>
    /// <param name="session">数据会话。</param>
    /// <param name="dialect">方言。</param>
    /// <param name="state">共享的查询状态。</param>
    public Query(IDbSession session, IDbDialect dialect, QueryState state)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _dialect = dialect ?? throw new ArgumentNullException(nameof(dialect));
        _state = state ?? throw new ArgumentNullException(nameof(state));
    }

    /// <inheritdoc />
    public IQuery<T, T2> Where(Expression<Func<T, T2, bool>> predicate)
    {
        _state.AddWhere<T, T2>(predicate);
        return this;
    }

    /// <inheritdoc />
    public IQuery<T, T2> OrderBy(Expression<Func<T, T2, object?>> key)
    {
        _state.AddOrder<T, T2>(key, desc: false);
        return this;
    }

    /// <inheritdoc />
    public IQuery<T, T2> OrderByDescending(Expression<Func<T, T2, object?>> key)
    {
        _state.AddOrder<T, T2>(key, desc: true);
        return this;
    }

    /// <inheritdoc />
    public IQuery<T, T2> Take(int count)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        _state.Take = count;
        return this;
    }

    /// <inheritdoc />
    public IProjection<TResult> Select<TResult>(Expression<Func<T, T2, TResult>> selector)
    {
        _state.SetSelect(selector);
        return new Projection<TResult>(_session, _state);
    }
}
