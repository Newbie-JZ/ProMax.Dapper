using System.Linq.Expressions;

namespace Dapper.ProMax.Crud;

/// <summary>
/// 写仓储工厂：按实体类型创建仓储，与 <see cref="Query.IQueryFactory"/> 对称。
/// <para>
/// 解决"一个 Service 操作多个实体"时按开放泛型注入 N 个 <see cref="IRepository{T,TKey}"/>
/// 导致构造函数膨胀的问题：Service 注入单一工厂，按类型取仓储，共享同一 scoped 会话/事务。
/// </para>
/// </summary>
public interface IWriteFactory
{
    /// <summary>创建强类型写仓储（主键 long，雪花 ID 场景）。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    IRepository<T, long> Repo<T>() where T : class;

    /// <summary>创建任意主键类型的写仓储。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <typeparam name="TKey">主键类型。</typeparam>
    IRepository<T, TKey> Repo<T, TKey>() where T : class;

    /// <summary>创建扩展写仓储（表达式列更新/条件删除/带审计软删）。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    IExtendedRepository<T> Extended<T>() where T : class;

    /// <summary>插入实体（类型从参数推断，内部委托强类型仓储，写故障经 IFaultGuard 翻译）。</summary>
    Task InsertAsync<T>(T entity, CancellationToken ct = default) where T : class;

    /// <summary>更新实体（类型从参数推断，含乐观锁 CAS，写故障经 IFaultGuard 翻译）。</summary>
    Task UpdateAsync<T>(T entity, CancellationToken ct = default) where T : class;
}
