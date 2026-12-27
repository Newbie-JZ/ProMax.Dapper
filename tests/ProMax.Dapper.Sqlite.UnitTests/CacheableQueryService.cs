using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Caching;

namespace ProMax.Dapper.Sqlite.UnitTests;

/// <summary>声明式缓存验证用的服务接口。</summary>
public interface ICacheableQueryService
{
    /// <summary>带声明式缓存的查询。</summary>
    [Cacheable(Seconds = 60, Tags = ["q"])]
    Task<int> CountAsync(CancellationToken ct = default);
}
