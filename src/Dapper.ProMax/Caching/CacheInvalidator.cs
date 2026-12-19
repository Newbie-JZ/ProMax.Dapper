using Dapper.ProMax.Abstractions;

namespace Dapper.ProMax.Caching;

/// <summary>
/// 提交后缓存失效端口：写服务登记标签，真正删除发生在根事务提交成功之后。
/// </summary>
public interface ICacheInvalidator
{
    /// <summary>登记标签失效（提交后执行）。</summary>
    /// <param name="tag">标签。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>登记完成。</returns>
    Task InvalidateTagAsync(string tag, CancellationToken ct = default);
}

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
