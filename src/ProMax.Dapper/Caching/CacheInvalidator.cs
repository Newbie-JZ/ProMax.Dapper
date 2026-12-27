using ProMax.Dapper.Abstractions;

namespace ProMax.Dapper.Caching;

/// <summary>
/// 基于 IUnitOfWork.AfterCommitAsync 的缓存失效实现。
/// </summary>
public sealed class CacheInvalidator : ICacheInvalidator
{
    private readonly IQueryCache _cache;
    private readonly IUnitOfWork _unitOfWork;

    /// <summary>创建失效器。</summary>
    /// <param name="cache">查询缓存。</param>
    /// <param name="unitOfWork">工作单元。</param>
    public CacheInvalidator(IQueryCache cache, IUnitOfWork unitOfWork)
    {
        _cache = cache;
        _unitOfWork = unitOfWork;
    }

    /// <inheritdoc />
    public Task InvalidateTagAsync(string tag, CancellationToken ct = default) =>
        _unitOfWork.AfterCommitAsync(token => _cache.InvalidateTagAsync(tag, token), ct);
}
