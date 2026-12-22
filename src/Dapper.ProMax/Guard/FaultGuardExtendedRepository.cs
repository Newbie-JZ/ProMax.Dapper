using System.Linq.Expressions;
using Dapper.ProMax.Crud;

namespace Dapper.ProMax.Guard;

/// <summary>
/// 扩展写仓储装饰器：三个写方法委托给内部仓储并经 <see cref="IFaultGuard"/> 翻译存储故障。
/// 由 <c>WriteFactory.Extended&lt;T&gt;()</c> 返回，覆盖表达式列更新、条件删除与软删除写路径。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
internal sealed class FaultGuardExtendedRepository<T> : IExtendedRepository<T> where T : class
{
    private readonly IExtendedRepository<T> _inner;
    private readonly IFaultGuard _faultGuard;

    /// <summary>创建装饰器。</summary>
    /// <param name="inner">被装饰的扩展仓储。</param>
    /// <param name="faultGuard">故障守卫。</param>
    public FaultGuardExtendedRepository(IExtendedRepository<T> inner, IFaultGuard faultGuard)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _faultGuard = faultGuard ?? throw new ArgumentNullException(nameof(faultGuard));
    }

    /// <inheritdoc />
    public Task<int> UpdateColumnsAsync(Expression<Func<T, T>> setters, Expression<Func<T, bool>> where, DateTime updatedAt, CancellationToken ct = default) => _faultGuard.ExecuteAsync(() => _inner.UpdateColumnsAsync(setters, where, updatedAt, ct), ct);

    /// <inheritdoc />
    public Task<int> DeleteAsync(Expression<Func<T, bool>> where, CancellationToken ct = default)
        => _faultGuard.ExecuteAsync(() => _inner.DeleteAsync(where, ct), ct);

    /// <inheritdoc />
    public Task<int> SoftDeleteAsync(T entity, long actorId, CancellationToken ct = default)
        => _faultGuard.ExecuteAsync(() => _inner.SoftDeleteAsync(entity, actorId, ct), ct);
}
