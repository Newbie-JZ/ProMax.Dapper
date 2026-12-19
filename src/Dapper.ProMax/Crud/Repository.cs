using Dapper;
using Dapper.ProMax.Abstractions;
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

    /// <summary>创建仓储。</summary>
    /// <param name="session">当前会话。</param>
    /// <param name="metadataProvider">元数据提供者。</param>
    /// <exception cref="InvalidOperationException">实体无主键时抛出。</exception>
    public Repository(IDbSession session, IEntityMetadataProvider metadataProvider)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(metadataProvider);
        _session = session;
        _metadata = metadataProvider.Get<T>();
        MappingRegistry.Register<T>(metadataProvider);
        if (_metadata.PrimaryKey is null)
        {
            throw new InvalidOperationException($"实体 {typeof(T).Name} 缺少主键，无法使用仓储。");
        }
    }

    /// <inheritdoc />
    public async Task<T?> GetAsync(TKey id, CancellationToken ct = default)
    {
        var (sql, raw) = SqlBuilder.BuildGet(_metadata);
        var parameters = (DynamicParameters)raw;
        parameters.Add("Key", id);
        return await _session.QueryFirstOrDefaultAsync<T>(new CommandSpec(sql, parameters), ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default)
    {
        var (sql, parameters) = SqlBuilder.BuildGetAll(_metadata);
        return await _session.QueryAsync<T>(new CommandSpec(sql, parameters), ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<TKey> InsertAsync(T entity, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        var (sql, parameters) = SqlBuilder.BuildInsert(_metadata, entity);
        await _session.ExecuteAsync(new CommandSpec(sql, parameters), ct).ConfigureAwait(false);

        var identity = _metadata.IdentityKey;
        if (identity is null)
        {
            return (TKey)_metadata.PrimaryKey!.Property.GetValue(entity)!;
        }
        var lastId = await _session.ExecuteScalarAsync<long>(
            new CommandSpec(SqlBuilder.BuildLastInsertId(_metadata)), ct).ConfigureAwait(false);
        return (TKey)Convert.ChangeType(lastId, typeof(TKey));
    }

    /// <inheritdoc />
    public async Task<int> UpdateAsync(T entity, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        var (sql, parameters) = SqlBuilder.BuildUpdate(_metadata, entity);
        return await _session.ExecuteAsync(new CommandSpec(sql, parameters), ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<int> DeleteAsync(TKey id, CancellationToken ct = default)
    {
        var (sql, raw) = SqlBuilder.BuildDelete(_metadata);
        var parameters = (DynamicParameters)raw;
        parameters.Add("Key", id);
        return await _session.ExecuteAsync(new CommandSpec(sql, parameters), ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(TKey id, CancellationToken ct = default)
    {
        var (sql, raw) = SqlBuilder.BuildExists(_metadata);
        var parameters = (DynamicParameters)raw;
        parameters.Add("Key", id);
        var count = await _session.ExecuteScalarAsync<int>(new CommandSpec(sql, parameters), ct).ConfigureAwait(false);
        return count > 0;
    }
}

/// <summary>
/// object 主键便捷仓储。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
public sealed class Repository<T> : Repository<T, object>, IRepository<T> where T : class
{
    /// <summary>创建仓储。</summary>
    /// <param name="session">当前会话。</param>
    /// <param name="metadataProvider">元数据提供者。</param>
    public Repository(IDbSession session, IEntityMetadataProvider metadataProvider)
        : base(session, metadataProvider)
    {
    }
}
