using System.Linq.Expressions;

namespace Dapper.ProMax.Query;

/// <summary>
/// 链式查询契约 · 双表段：InnerJoin 之后仅提供 Where / OrderBy / Take / 投影。
/// 终止方法在投影段完成，双表段不直接提供终止方法。
/// </summary>
/// <typeparam name="T">主表实体类型。</typeparam>
/// <typeparam name="T2">右表实体类型。</typeparam>
public interface IQuery<T, T2> where T : class where T2 : class
{
    /// <summary>追加双表条件。</summary>
    /// <param name="predicate">双参谓词。</param>
    /// <returns>双表查询构造器。</returns>
    IQuery<T, T2> Where(Expression<Func<T, T2, bool>> predicate);

    /// <summary>双表升序。</summary>
    /// <param name="key">双参排序键。</param>
    /// <returns>双表查询构造器。</returns>
    IQuery<T, T2> OrderBy(Expression<Func<T, T2, object?>> key);

    /// <summary>双表降序。</summary>
    /// <param name="key">双参排序键。</param>
    /// <returns>双表查询构造器。</returns>
    IQuery<T, T2> OrderByDescending(Expression<Func<T, T2, object?>> key);

    /// <summary>取指定行数。</summary>
    /// <param name="count">行数。</param>
    /// <returns>双表查询构造器。</returns>
    IQuery<T, T2> Take(int count);

    /// <summary>双表投影进入投影段。</summary>
    /// <typeparam name="TResult">投影类型。</typeparam>
    /// <param name="selector">投影表达式。</param>
    /// <returns>投影构造器。</returns>
    IProjection<TResult> Select<TResult>(Expression<Func<T, T2, TResult>> selector);
}
