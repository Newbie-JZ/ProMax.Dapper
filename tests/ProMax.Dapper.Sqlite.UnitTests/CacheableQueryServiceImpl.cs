using ProMax.Dapper.Abstractions;

namespace ProMax.Dapper.Sqlite.UnitTests;

/// <summary>声明式缓存验证用的服务实现：方法本身不传 CacheSpec，靠 [Cacheable] 自动生效。</summary>
public sealed class CacheableQueryServiceImpl : ICacheableQueryService
{
    private readonly IDbSession _session;

    public CacheableQueryServiceImpl(IDbSession session) => _session = session;

    public async Task<int> CountAsync(CancellationToken ct = default) =>
        await _session.QueryFirstOrDefaultAsync<int>(new CommandSpec("SELECT COUNT(*) FROM item"), ct)
            .ConfigureAwait(false);
}
