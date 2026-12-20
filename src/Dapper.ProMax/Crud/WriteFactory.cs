using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Guard;
using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.Crud;

/// <summary>
/// 写仓储工厂实现：按实体类型创建仓储，复用会话/元数据/方言/策略，与 QueryFactory 同构。
/// 每次创建返回轻量实例，共享同一 scoped IDbSession → 跨仓储调用同事务。
/// </summary>
internal sealed class WriteFactory : IWriteFactory
{
    private readonly IDbSession _session;
    private readonly IEntityMetadataProvider _metadataProvider;
    private readonly IMappingRegistry _registry;
    private readonly IDbDialect _dialect;
    private readonly EntityQueryPolicy _policy;
    private readonly IFaultGuard _faultGuard;

    public WriteFactory(
        IDbSession session,
        IEntityMetadataProvider metadataProvider,
        IMappingRegistry registry,
        IDbDialect dialect,
        EntityQueryPolicy policy,
        IFaultGuard faultGuard)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _metadataProvider = metadataProvider ?? throw new ArgumentNullException(nameof(metadataProvider));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _dialect = dialect ?? throw new ArgumentNullException(nameof(dialect));
        _policy = policy ?? throw new ArgumentNullException(nameof(policy));
        _faultGuard = faultGuard ?? throw new ArgumentNullException(nameof(faultGuard));
    }

    public IRepository<T, long> Repo<T>() where T : class => Repo<T, long>();

    public IRepository<T, TKey> Repo<T, TKey>() where T : class
        => new Repository<T, TKey>(_session, _metadataProvider, _dialect, _policy, _registry);

    public IExtendedRepository<T> Extended<T>() where T : class
        => new ExtendedRepository<T>(_session, _metadataProvider, _dialect);

    public async Task InsertAsync<T>(T entity, CancellationToken ct = default) where T : class
        => await _faultGuard.ExecuteAsync(async () =>
        {
            await Repo<T>().InsertAsync(entity, ct).ConfigureAwait(false);
            return 0;
        }, ct).ConfigureAwait(false);

    public async Task UpdateAsync<T>(T entity, CancellationToken ct = default) where T : class
        => await _faultGuard.ExecuteAsync(async () =>
        {
            await Repo<T>().UpdateAsync(entity, ct).ConfigureAwait(false);
            return 0;
        }, ct).ConfigureAwait(false);
}
