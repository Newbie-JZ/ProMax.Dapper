using System.Linq.Expressions;

namespace Dapper.ProMax.Crud;

/// <summary>
/// 扩展写语义：表达式列更新、条件删除、带审计人的软删除。
/// 与 <see cref="IRepository{T,TKey}"/> 并列，按实体开放式泛型注册。
/// </summary>
public interface IExtendedRepository<T> where T : class
{
    /// <summary>
    /// 表达式列更新（CAS）：setters 为成员初始化表达式，可引用参数做 AttemptCount+1 等推进；
    /// 返回受影响行数（0 = 条件未命中）。不施加版本条件、不自增版本。
    /// </summary>
    /// <param name="setters">列赋值表达式。</param>
    /// <param name="where">更新条件。</param>
    /// <param name="updatedAt">由调用方给定的更新时间（同批共用）。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>受影响行数。</returns>
    Task<int> UpdateColumnsAsync(
        Expression<Func<T, T>> setters,
        Expression<Func<T, bool>> where,
        DateTime updatedAt,
        CancellationToken ct = default);

    /// <summary>按条件硬删除，返回受影响行数。</summary>
    /// <param name="where">删除条件。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>受影响行数。</returns>
    Task<int> DeleteAsync(Expression<Func<T, bool>> where, CancellationToken ct = default);

    /// <summary>软删除（置软删标记并推进版本），返回受影响行数。</summary>
    /// <param name="entity">要软删的实体（取其主键）。</param>
    /// <param name="actorId">操作人 ID（实体有对应审计成员时写入）。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>受影响行数。</returns>
    Task<int> SoftDeleteAsync(T entity, long actorId, CancellationToken ct = default);
}
