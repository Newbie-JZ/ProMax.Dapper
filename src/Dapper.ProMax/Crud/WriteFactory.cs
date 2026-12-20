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
        => new Repository<T, TKey>(_session, _metadataProvider, _dialect, _policy, _registry,
            versionAlreadyBumped: true); // 宿主 Edu 实体 MarkUpdated 已推进内存版本

    public IExtendedRepository<T> Extended<T>() where T : class
        => new ExtendedRepository<T>(_session, _metadataProvider, _dialect);

    public Task InsertAsync(object entity, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        return DispatchCore(InsertCoreMethod, entity, ct);
    }

    public Task UpdateAsync(object entity, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        return DispatchCore(UpdateCoreMethod, entity, ct);
    }

    private static readonly System.Reflection.MethodInfo InsertCoreMethod =
        typeof(WriteFactory).GetMethod(nameof(InsertCore),
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
    private static readonly System.Reflection.MethodInfo UpdateCoreMethod =
        typeof(WriteFactory).GetMethod(nameof(UpdateCore),
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

    private Task DispatchCore(System.Reflection.MethodInfo core, object entity, CancellationToken ct)
    {
        var task = (Task)core.MakeGenericMethod(entity.GetType()).Invoke(this, new object[] { entity, ct })!;
        return UnwrapAsync(task);
    }

    private static async Task UnwrapAsync(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (System.Reflection.TargetInvocationException ex) when (ex.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
        }
    }

    private async Task InsertCore<T>(T entity, CancellationToken ct) where T : class
        => await _faultGuard.ExecuteAsync(async () =>
        {
            await Repo<T>().InsertAsync(entity, ct).ConfigureAwait(false);
            return 0;
        }, ct).ConfigureAwait(false);

    private async Task UpdateCore<T>(T entity, CancellationToken ct) where T : class
        => await _faultGuard.ExecuteAsync(async () =>
        {
            await Repo<T>().UpdateAsync(entity, ct).ConfigureAwait(false);
            return 0;
        }, ct).ConfigureAwait(false);
}
