namespace Dapper.ProMax.Crud;

/// <summary>
/// 泛型仓储（强类型主键）：默认无隐式软删除，软删除交由业务层显式 where。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
/// <typeparam name="TKey">主键类型。</typeparam>
public interface IRepository<T, TKey> where T : class
{
    /// <summary>按主键查询。</summary>
    /// <param name="id">主键值。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>实体或 <see langword="null"/>。</returns>
    Task<T?> GetAsync(TKey id, CancellationToken ct = default);

    /// <summary>查询全部行。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>实体列表。</returns>
    Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default);

    /// <summary>插入并返回主键。</summary>
    /// <param name="entity">实体。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>主键值。</returns>
    Task<TKey> InsertAsync(T entity, CancellationToken ct = default);

    /// <summary>按实体主键更新。</summary>
    /// <param name="entity">实体。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>受影响行数。</returns>
    Task<int> UpdateAsync(T entity, CancellationToken ct = default);

    /// <summary>按主键删除。</summary>
    /// <param name="id">主键值。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>受影响行数。</returns>
    Task<int> DeleteAsync(TKey id, CancellationToken ct = default);

    /// <summary>按主键判存在。</summary>
    /// <param name="id">主键值。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>存在返回 <see langword="true"/>。</returns>
    Task<bool> ExistsAsync(TKey id, CancellationToken ct = default);
}

/// <summary>
/// 泛型仓储（object 主键便捷面），继承强类型接口。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
public interface IRepository<T> : IRepository<T, object> where T : class
{
}
