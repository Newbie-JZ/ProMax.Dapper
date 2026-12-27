using ProMax.Dapper.Query;

namespace ProMax.Dapper.Crud;

/// <summary>
/// 动态查询仓储：谓词条件 + 偏移分页 + 键集游标分页。
/// 与基础 <see cref="IRepository{T,TKey}"/> 并列注册，按需注入。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
public interface IQueryRepository<T> where T : class
{
    /// <summary>按谓词查询全部匹配行。</summary>
    /// <param name="predicate">谓词；为空返回全部。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>匹配行。</returns>
    Task<IReadOnlyList<T>> QueryAsync(QueryPredicate<T>? predicate = null, CancellationToken ct = default);

    /// <summary>按谓词统计行数。</summary>
    /// <param name="predicate">谓词；为空统计全部。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>匹配行数。</returns>
    Task<long> CountAsync(QueryPredicate<T>? predicate = null, CancellationToken ct = default);

    /// <summary>偏移分页查询（同时返回总数）。</summary>
    /// <param name="page">分页规格。</param>
    /// <param name="predicate">谓词；为空查询全部。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>分页结果。</returns>
    Task<PageResult<T>> QueryPageAsync(PageSpec page, QueryPredicate<T>? predicate = null, CancellationToken ct = default);

    /// <summary>键集游标分页：深分页保持 O(log N)。</summary>
    /// <param name="cursor">游标规格。</param>
    /// <param name="predicate">附加谓词；为空仅按游标条件。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>当前页数据（Total 为 null）。</returns>
    Task<PageResult<T>> QueryCursorPageAsync(
        CursorPageSpec cursor, QueryPredicate<T>? predicate = null, CancellationToken ct = default);
}
