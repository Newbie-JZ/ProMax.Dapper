using Dapper;
using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Mapping;
using Dapper.ProMax.Query;

namespace Dapper.ProMax.Crud;

/// <summary>
/// 动态查询仓储实现：谓词 + 偏移分页 + 键集游标分页，全部参数化。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
public sealed class QueryRepository<T> : IQueryRepository<T> where T : class
{
    private readonly IDbSession _session;
    private readonly EntityMetadata _metadata;
    private readonly IDbDialect _dialect;

    /// <summary>创建查询仓储。</summary>
    /// <param name="session">当前会话。</param>
    /// <param name="metadataProvider">元数据提供者。</param>
    /// <param name="dialect">方言；为空用 MySQL。</param>
    public QueryRepository(
        IDbSession session, IEntityMetadataProvider metadataProvider, IDbDialect? dialect = null)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        ArgumentNullException.ThrowIfNull(metadataProvider);
        _dialect = dialect ?? MySqlDialect.Instance;
        _metadata = metadataProvider.Get<T>();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<T>> QueryAsync(
        QueryPredicate<T>? predicate = null, CancellationToken ct = default)
    {
        var (where, parameters) = PredicateCompiler.Compile(predicate, _metadata, _dialect);
        var sql = $"{BuildSelect()} WHERE {where}";
        return await _session.QueryAsync<T>(new CommandSpec(sql, parameters), ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<long> CountAsync(QueryPredicate<T>? predicate = null, CancellationToken ct = default)
    {
        var (where, parameters) = PredicateCompiler.Compile(predicate, _metadata, _dialect);
        var sql = $"SELECT COUNT(*) FROM {_dialect.Quote(_metadata.TableName)} WHERE {where}";
        return await _session.ExecuteScalarAsync<long>(new CommandSpec(sql, parameters), ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<PageResult<T>> QueryPageAsync(
        PageSpec page, QueryPredicate<T>? predicate = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        var (where, parameters) = PredicateCompiler.Compile(predicate, _metadata, _dialect);
        var table = _dialect.Quote(_metadata.TableName);

        var total = await _session.ExecuteScalarAsync<long>(
            new CommandSpec($"SELECT COUNT(*) FROM {table} WHERE {where}", parameters), ct).ConfigureAwait(false);

        var sql = $"{BuildSelect()} WHERE {where} {_dialect.BuildOffsetLimit(page.Offset, page.Take)}";
        var items = await _session.QueryAsync<T>(new CommandSpec(sql, parameters), ct).ConfigureAwait(false);
        return new PageResult<T>(items, total, Math.Max(1, page.Page), page.Take);
    }

    /// <inheritdoc />
    public async Task<PageResult<T>> QueryCursorPageAsync(
        CursorPageSpec cursor, QueryPredicate<T>? predicate = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(cursor);
        ArgumentException.ThrowIfNullOrWhiteSpace(cursor.OrderByMember);
        var column = _metadata.FindByMemberName(cursor.OrderByMember)
            ?? _metadata.FindByColumnName(cursor.OrderByMember)
            ?? throw new ArgumentException($"实体 {_metadata.TableName} 无排序列：{cursor.OrderByMember}", nameof(cursor));

        var (where, rawParameters) = PredicateCompiler.Compile(predicate, _metadata, _dialect);
        var parameters = (DynamicParameters)rawParameters;

        if (cursor.AfterValue is not null)
        {
            // 游标参数用独立名字，避开谓词编译产生的 p0/p1...。
            const string cursorParam = "cursor";
            parameters.Add(cursorParam, cursor.AfterValue);
            var op = cursor.Descending ? "<" : ">";
            where = $"({where}) AND {_dialect.Quote(column.ColumnName)} {op} @{cursorParam}";
        }

        var quotedColumn = _dialect.Quote(column.ColumnName);
        var sql = $"{BuildSelect()} WHERE {where} " +
                  _dialect.BuildKeysetOrderLimit(quotedColumn, cursor.Descending, cursor.EffectiveTake);
        var items = await _session.QueryAsync<T>(new CommandSpec(sql, parameters), ct).ConfigureAwait(false);
        return new PageResult<T>(items, null, 0, cursor.EffectiveTake);
    }

    private string BuildSelect() =>
        $"SELECT {string.Join(", ", _metadata.Columns.Select(c => _dialect.Quote(c.ColumnName)))} " +
        $"FROM {_dialect.Quote(_metadata.TableName)}";
}
