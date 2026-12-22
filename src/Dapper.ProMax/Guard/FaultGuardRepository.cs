using Dapper.ProMax.Crud;

namespace Dapper.ProMax.Guard;

/// <summary>
/// 写仓储装饰器：写操作委托给内部仓储并经 <see cref="IFaultGuard"/> 翻译存储故障，读操作原样转发。
/// 由 <see cref="WriteFactory.Repo{T}()"/> / <see cref="WriteFactory.Repo{T,TKey}()"/> 返回，
/// 使工厂产出的仓储写路径与工厂自身的 Insert/Update 语义一致。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
/// <typeparam name="TKey">主键类型。</typeparam>
internal sealed class FaultGuardRepository<T, TKey> : IRepository<T, TKey> where T : class
{
    private readonly IRepository<T, TKey> _inner;
    private readonly IFaultGuard _faultGuard;

    /// <summary>创建装饰器。</summary>
    /// <param name="inner">被装饰的仓储。</param>
    /// <param name="faultGuard">故障守卫。</param>
    public FaultGuardRepository(IRepository<T, TKey> inner, IFaultGuard faultGuard)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _faultGuard = faultGuard ?? throw new ArgumentNullException(nameof(faultGuard));
    }

    /// <inheritdoc />
    public Task<T?> GetAsync(TKey id, CancellationToken ct = default) => _inner.GetAsync(id, ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default) => _inner.GetAllAsync(ct);

    /// <inheritdoc />
    public Task<TKey> InsertAsync(T entity, CancellationToken ct = default)
        => _faultGuard.ExecuteAsync(() => _inner.InsertAsync(entity, ct), ct);

    /// <inheritdoc />
    public Task<int> UpdateAsync(T entity, CancellationToken ct = default)
        => _faultGuard.ExecuteAsync(() => _inner.UpdateAsync(entity, ct), ct);

    /// <inheritdoc />
    public Task<int> DeleteAsync(TKey id, CancellationToken ct = default)
        => _faultGuard.ExecuteAsync(() => _inner.DeleteAsync(id, ct), ct);

    /// <inheritdoc />
    public Task<bool> ExistsAsync(TKey id, CancellationToken ct = default) => _inner.ExistsAsync(id, ct);
}
