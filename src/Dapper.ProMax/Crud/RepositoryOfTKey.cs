using Dapper;
using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.Crud;

/// <summary>
/// 泛型仓储实现：读写共用元数据，走当前会话连接/事务。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
/// <typeparam name="TKey">主键类型。</typeparam>
public class Repository<T, TKey> : IRepository<T, TKey> where T : class
{
    private readonly IDbSession _session;
    private readonly EntityMetadata _metadata;
    private readonly IDbDialect _dialect;
    private readonly EntityQueryPolicy _policy;
    private readonly IMappingRegistry _registry;

    /// <summary>创建仓储。</summary>
    /// <param name="session">当前会话。</param>
    /// <param name="metadataProvider">元数据提供者。</param>
    /// <param name="dialect">数据库方言；为空用默认方言。</param>
    /// <param name="policy">查询策略（逻辑删除/租户过滤）；为空不过滤。</param>
    /// <param name="registry">映射注册中心；为空用进程内共享实例。</param>
    /// <exception cref="InvalidOperationException">实体无主键时抛出。</exception>
    public Repository(
        IDbSession session,
        IEntityMetadataProvider metadataProvider,
        IDbDialect? dialect = null,
        EntityQueryPolicy? policy = null,
        IMappingRegistry? registry = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(metadataProvider);
        _session = session;
        _dialect = DialectResolver.Resolve(dialect);
        _policy = policy ?? new EntityQueryPolicy();
        _registry = registry ?? MappingRegistry.Ambient;
        _metadata = metadataProvider.Get<T>();
        _registry.Register<T>(metadataProvider);
        if (_metadata.PrimaryKey is null)
        {
            throw new InvalidOperationException($"实体 {typeof(T).Name} 缺少主键，无法使用仓储。");
        }
    }

    /// <inheritdoc />
    public async Task<T?> GetAsync(TKey id, CancellationToken ct = default)
    {
        var (sql, raw) = SqlBuilder.BuildGet(_metadata, _dialect);
        var parameters = (DynamicParameters)raw;
        parameters.Add("Key", id);
        var (filtered, finalParams) = _policy.ApplyFilter(sql, _metadata, _dialect, parameters);
        return await _session.QueryFirstOrDefaultAsync<T>(new CommandSpec(filtered, finalParams), ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default)
    {
        var (sql, parameters) = SqlBuilder.BuildGetAll(_metadata, _dialect);
        var (filtered, finalParams) = _policy.ApplyFilter(sql, _metadata, _dialect, parameters);
        return await _session.QueryAsync<T>(new CommandSpec(filtered, finalParams), ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<TKey> InsertAsync(T entity, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        AuditFields.OnInsert(entity);
        var (sql, parameters) = SqlBuilder.BuildInsert(_metadata, entity, _dialect);
        await _session.ExecuteAsync(new CommandSpec(sql, parameters), ct).ConfigureAwait(false);

        var identity = _metadata.IdentityKey;
        if (identity is null)
        {
            return (TKey)_metadata.PrimaryKey!.Property.GetValue(entity)!;
        }
        var lastId = await _session.ExecuteScalarAsync<long>(
            new CommandSpec(SqlBuilder.BuildLastInsertId(_metadata, _dialect)), ct).ConfigureAwait(false);
        return (TKey)Convert.ChangeType(lastId, typeof(TKey));
    }

    /// <inheritdoc />
    public async Task<int> UpdateAsync(T entity, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        AuditFields.OnUpdate(entity);
        if (_metadata.VersionKey is not null)
        {
            var (versionSql, versionParams) = SqlBuilder.BuildUpdateWithVersion(_metadata, entity, _dialect);
            var affected = await _session.ExecuteAsync(new CommandSpec(versionSql, versionParams), ct)
                .ConfigureAwait(false);
            if (affected == 0) throw new OptimisticConcurrencyException(typeof(T).Name);
            // 同步内存版本，便于调用方后续更新。
            var version = _metadata.VersionKey;
            var current = Convert.ToInt64(version.Property.GetValue(entity));
            version.Property.SetValue(entity, Convert.ChangeType(current + 1, version.Property.PropertyType));
            return affected;
        }
        var (sql, parameters) = SqlBuilder.BuildUpdate(_metadata, entity, _dialect);
        return await _session.ExecuteAsync(new CommandSpec(sql, parameters), ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<int> DeleteAsync(TKey id, CancellationToken ct = default)
    {
        if (_policy.HasSoftDelete(_metadata))
        {
            var (softSql, softParams) = _policy.BuildSoftDelete(_metadata, _dialect, id!);
            return await _session.ExecuteAsync(new CommandSpec(softSql, softParams), ct).ConfigureAwait(false);
        }
        var (sql, raw) = SqlBuilder.BuildDelete(_metadata, _dialect);
        var parameters = (DynamicParameters)raw;
        parameters.Add("Key", id);
        return await _session.ExecuteAsync(new CommandSpec(sql, parameters), ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(TKey id, CancellationToken ct = default)
    {
        var (sql, raw) = SqlBuilder.BuildExists(_metadata, _dialect);
        var parameters = (DynamicParameters)raw;
        parameters.Add("Key", id);
        var (filtered, finalParams) = _policy.ApplyFilter(sql, _metadata, _dialect, parameters);
        var count = await _session.ExecuteScalarAsync<int>(new CommandSpec(filtered, finalParams), ct).ConfigureAwait(false);
        return count > 0;
    }
}
