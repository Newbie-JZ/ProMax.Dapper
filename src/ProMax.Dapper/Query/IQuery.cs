using System.Linq.Expressions;

namespace ProMax.Dapper.Query;

/// <summary>
/// 链式查询契约 · 表段：过滤、排序、分页、连接、投影与终止方法。
/// 投影后进入 <see cref="IProjection{TResult}"/>，投影段不再接受过滤与排序。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
public interface IQuery<T> where T : class
{
    /// <summary>追加条件。</summary>
    /// <param name="predicate">谓词表达式。</param>
    /// <returns>查询构造器。</returns>
    IQuery<T> Where(Expression<Func<T, bool>> predicate);

    /// <summary>升序；链式多键按调用顺序确定优先级。</summary>
    /// <param name="key">排序键。</param>
    /// <returns>查询构造器。</returns>
    IQuery<T> OrderBy(Expression<Func<T, object?>> key);

    /// <summary>降序。</summary>
    /// <param name="key">排序键。</param>
    /// <returns>查询构造器。</returns>
    IQuery<T> OrderByDescending(Expression<Func<T, object?>> key);

    /// <summary>跳过指定行数。</summary>
    /// <param name="count">行数。</param>
    /// <returns>查询构造器。</returns>
    IQuery<T> Skip(int count);

    /// <summary>取指定行数。</summary>
    /// <param name="count">行数。</param>
    /// <returns>查询构造器。</returns>
    IQuery<T> Take(int count);

    /// <summary>内连接进入双表段。</summary>
    /// <typeparam name="T2">右表实体类型。</typeparam>
    /// <param name="on">连接条件。</param>
    /// <returns>双表查询构造器。</returns>
    IQuery<T, T2> InnerJoin<T2>(Expression<Func<T, T2, bool>> on) where T2 : class;

    /// <summary>投影进入投影段。</summary>
    /// <typeparam name="TResult">投影类型。</typeparam>
    /// <param name="selector">投影表达式。</param>
    /// <returns>投影构造器。</returns>
    IProjection<TResult> Select<TResult>(Expression<Func<T, TResult>> selector);

    /// <summary>取首行或默认值。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>实体或默认值。</returns>
    Task<T?> FirstAsync(CancellationToken ct = default);

    /// <summary>按条件取首行或默认值。</summary>
    /// <param name="predicate">谓词表达式。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>实体或默认值。</returns>
    Task<T?> FirstAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);

    /// <summary>物化全部结果。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>结果列表。</returns>
    Task<List<T>> ToListAsync(CancellationToken ct = default);

    /// <summary>是否存在匹配行。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>存在返回 true。</returns>
    Task<bool> AnyAsync(CancellationToken ct = default);

    /// <summary>按条件判断是否存在。</summary>
    /// <param name="predicate">谓词表达式。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>存在返回 true。</returns>
    Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);

    /// <summary>统计匹配行数。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>行数。</returns>
    Task<int> CountAsync(CancellationToken ct = default);

    /// <summary>按条件统计行数。</summary>
    /// <param name="predicate">谓词表达式。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>行数。</returns>
    Task<int> CountAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);

    /// <summary>取投影列最大值。</summary>
    /// <typeparam name="TResult">投影类型。</typeparam>
    /// <param name="selector">成员选择表达式。</param>
    /// <returns>最大值。</returns>
    Task<TResult?> MaxAsync<TResult>(Expression<Func<T, TResult>> selector);
}
