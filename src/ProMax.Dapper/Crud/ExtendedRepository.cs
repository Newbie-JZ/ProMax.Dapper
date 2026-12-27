using System.Linq.Expressions;
using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Dialects;
using ProMax.Dapper.Mapping;
using ProMax.Dapper.Query;

namespace ProMax.Dapper.Crud;

/// <summary>
/// 扩展写语义实现：复用 <see cref="ExpressionCompiler"/> 编译表达式，经会话执行参数化 SQL。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
internal sealed class ExtendedRepository<T> : IExtendedRepository<T> where T : class
{
    private readonly IDbSession _session;
    private readonly EntityMetadata _metadata;
    private readonly ExpressionCompiler _compiler;
    private readonly IDbDialect _dialect;

    /// <summary>创建扩展仓储。</summary>
    /// <param name="session">数据会话。</param>
    /// <param name="metadataProvider">元数据提供者。</param>
    /// <param name="dialect">方言。</param>
    public ExtendedRepository(
        IDbSession session,
        IEntityMetadataProvider metadataProvider,
        IDbDialect dialect)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        ArgumentNullException.ThrowIfNull(metadataProvider);
        _dialect = dialect ?? throw new ArgumentNullException(nameof(dialect));
        _metadata = metadataProvider.Get<T>();
        _compiler = new ExpressionCompiler(_metadata, dialect);
    }

    /// <inheritdoc />
    public Task<int> UpdateColumnsAsync(
        Expression<Func<T, T>> setters,
        Expression<Func<T, bool>> where,
        DateTime updatedAt,
        CancellationToken ct = default)
    {
        var (sql, parameters) = _compiler.BuildUpdateColumns(setters, where, updatedAt);
        return _session.ExecuteAsync(new CommandSpec(sql, parameters), ct);
    }

    /// <inheritdoc />
    public Task<int> DeleteAsync(Expression<Func<T, bool>> where, CancellationToken ct = default)
    {
        var (sql, parameters) = _compiler.BuildDelete(where);
        return _session.ExecuteAsync(new CommandSpec(sql, parameters), ct);
    }

    /// <inheritdoc />
    public Task<int> SoftDeleteAsync(T entity, long actorId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        var soft = _metadata.SoftDeleteKey
            ?? throw new InvalidOperationException($"实体 {typeof(T).Name} 未标记 [SoftDelete]，无法软删除。");
        var key = _metadata.PrimaryKey
            ?? throw new InvalidOperationException($"实体 {typeof(T).Name} 缺少主键，无法软删除。");

        var sets = new List<string> { $"{_dialect.Quote(soft.ColumnName)} = @__deleted" };
        var parameters = new global::Dapper.DynamicParameters();
        parameters.Add("__deleted", true);
        parameters.Add("__key", key.Property.GetValue(entity));

        // 版本列自增（乐观锁语义）
        if (_metadata.VersionKey is { } version)
            sets.Add($"{_dialect.Quote(version.ColumnName)} = {_dialect.Quote(version.ColumnName)} + 1");

        // 审计时间列由框架写入
        if (_metadata.FindByMemberName("UpdatedAt") is { } updated)
        {
            parameters.Add("__updatedAt", DateTimeOffset.UtcNow);
            sets.Add($"{_dialect.Quote(updated.ColumnName)} = @__updatedAt");
        }

        // 审计人列：按常见命名约定探测（ActorId / UpdatedBy / ModifierId）
        foreach (var member in new[] { "ActorId", "UpdatedBy", "ModifierId" })
        {
            if (_metadata.FindByMemberName(member) is { } actor)
            {
                parameters.Add("__actor", actorId);
                sets.Add($"{_dialect.Quote(actor.ColumnName)} = @__actor");
                break;
            }
        }

        var sql = $"UPDATE {_dialect.Quote(_metadata.TableName)} SET {string.Join(", ", sets)} " +
                  $"WHERE {_dialect.Quote(key.ColumnName)} = @__key";
        return _session.ExecuteAsync(new CommandSpec(sql, parameters), ct);
    }
}
