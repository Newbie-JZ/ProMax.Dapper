using System.Text;
using Dapper;
using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Bulk;
using Dapper.ProMax.Crud;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.Sqlite;

/// <summary>
/// SQLite 优化批量执行器：相比 MySQL 实现的针对性处理：
/// 1) Upsert 走 <c>ON CONFLICT DO UPDATE</c>，无需暂存表（SQLite 无 TEMP TABLE LIKE）；
/// 2) 按方言参数上限（999）动态收紧分批，避免变量数溢出；
/// 3) 不自行开启事务，复用会话/工作单元的事务边界，契合 SQLite 单写者模型。
/// 并发写冲突由工作单元层的 <c>IRetryPolicy</c> 整单元重试兜底。
/// </summary>
public sealed class SqliteOptimizedBulkExecutor : IBulkExecutor
{
    private readonly IDbSession _session;
    private readonly IEntityMetadataProvider _metadataProvider;
    private readonly IDbDialect _dialect;
    private readonly BulkDefaultsOptions _defaults;

    /// <summary>创建批量执行器。</summary>
    /// <param name="session">当前会话。</param>
    /// <param name="metadataProvider">元数据提供者。</param>
    /// <param name="dialect">方言。</param>
    /// <param name="defaults">批量默认参数。</param>
    public SqliteOptimizedBulkExecutor(
        IDbSession session,
        IEntityMetadataProvider metadataProvider,
        IDbDialect dialect,
        BulkDefaultsOptions defaults)
    {
        _session = session;
        _metadataProvider = metadataProvider;
        _dialect = dialect;
        _defaults = defaults;
    }

    /// <inheritdoc />
    public Task<int> BulkInsertAsync<T>(
        IReadOnlyList<T> rows, BulkOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0) return Task.FromResult(0);
        var metadata = _metadataProvider.Get<T>();
        var option = Resolve(options);
        return InsertChunksAsync(
            metadata, metadata.TableName, metadata.WritableColumns, rows.Cast<object>().ToList(), option, ct);
    }

    /// <inheritdoc />
    public Task<int> BulkUpsertAsync<T>(
        IReadOnlyList<T> rows, BulkOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0) return Task.FromResult(0);
        var metadata = _metadataProvider.Get<T>();
        var key = metadata.PrimaryKey ?? throw new InvalidOperationException("SQLite Upsert 要求实体有主键。");
        var option = Resolve(options);
        return UpsertChunksAsync(
            metadata, metadata.WritableColumns, key, rows.Cast<object>().ToList(), option, ct);
    }

    /// <inheritdoc />
    public async Task<int> BulkUpdateAsync<T>(
        IReadOnlyList<T> rows, string[] columns, BulkOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(columns);
        if (rows.Count == 0 || columns.Length == 0) return 0;
        var metadata = _metadataProvider.Get<T>();
        var key = metadata.PrimaryKey ?? throw new InvalidOperationException("批量更新要求实体有主键。");
        var selected = columns
            .Select(name => metadata.FindByMemberName(name) ?? metadata.FindByColumnName(name))
            .Where(c => c is not null && !c.IsComputed && !c.IsKey)
            .Select(c => c!)
            .Distinct()
            .ToList();
        if (selected.Count == 0) return 0;

        // SQLite 无 UPDATE ... FROM JOIN 的跨表高效合并（老版本），逐行参数化更新更稳妥。
        var option = Resolve(options);
        var affected = 0;
        foreach (var row in rows)
        {
            if (row is null) continue;
            var (sql, parameters) = BuildUpdateRow(metadata, key, selected, row);
            affected += await _session.ExecuteAsync(
                new CommandSpec(sql, parameters, TimeSpan.FromSeconds(option.TimeoutSeconds)), ct)
                .ConfigureAwait(false);
        }
        return affected;
    }

    /// <inheritdoc />
    public async Task<int> BulkDeleteByKeyAsync<T>(
        IReadOnlyList<object> keys, BulkOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Count == 0) return 0;
        var metadata = _metadataProvider.Get<T>();
        var key = metadata.PrimaryKey ?? throw new InvalidOperationException("批量删除要求实体有主键。");
        var option = Resolve(options);
        var maxKeys = _dialect.MaxBindParameters;
        var affected = 0;
        foreach (var chunk in Chunk(keys, Math.Max(1, Math.Min(option.BatchSize, maxKeys))))
        {
            var parameters = new DynamicParameters();
            var names = new List<string>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var name = $"k{i}";
                names.Add("@" + name);
                parameters.Add(name, chunk[i]);
            }
            var sql = $"DELETE FROM {_dialect.Quote(metadata.TableName)} " +
                      $"WHERE {_dialect.Quote(key.ColumnName)} IN ({string.Join(", ", names)})";
            affected += await _session.ExecuteAsync(
                new CommandSpec(sql, parameters, TimeSpan.FromSeconds(option.TimeoutSeconds)), ct)
                .ConfigureAwait(false);
        }
        return affected;
    }

    private (string Sql, object Parameters) BuildUpdateRow(
        EntityMetadata metadata, ColumnMetadata key, IReadOnlyList<ColumnMetadata> selected, object row)
    {
        var parameters = new DynamicParameters();
        var sets = new List<string>();
        foreach (var column in selected)
        {
            var name = "s_" + column.ColumnName;
            parameters.Add(name, column.Property.GetValue(row));
            sets.Add($"{_dialect.Quote(column.ColumnName)} = @{name}");
        }
        parameters.Add("Key", key.Property.GetValue(row));
        var sql = $"UPDATE {_dialect.Quote(metadata.TableName)} SET {string.Join(", ", sets)} " +
                  $"WHERE {_dialect.Quote(key.ColumnName)} = @Key";
        return (sql, parameters);
    }

    private async Task<int> UpsertChunksAsync(
        EntityMetadata metadata,
        IReadOnlyList<ColumnMetadata> columns,
        ColumnMetadata key,
        IReadOnlyList<object> rows,
        BulkOptions options,
        CancellationToken ct)
    {
        if (columns.Count == 0) return 0;
        var effectiveBatch = Math.Max(1, Math.Min(options.BatchSize, _dialect.MaxRowsPerBatch(columns.Count)));
        var affected = 0;
        var prefix = "u" + Guid.NewGuid().ToString("N")[..6] + "_";
        var batch = 0;
        foreach (var chunk in Chunk(rows, effectiveBatch))
        {
            var (selectSql, parameters) = BuildValuesSelect(metadata, columns, chunk, prefix + batch++ + "_");
            var updateColumns = columns.Where(c => !c.IsKey).ToList();
            var sql = _dialect.BuildUpsert(
                metadata.TableName,
                columns.Select(c => c.ColumnName).ToList(),
                [key.ColumnName],
                updateColumns.Select(c => c.ColumnName).ToList(),
                selectSql);
            affected += await _session.ExecuteAsync(
                new CommandSpec(sql, parameters, TimeSpan.FromSeconds(options.TimeoutSeconds)), ct)
                .ConfigureAwait(false);
        }
        return affected;
    }

    private async Task<int> InsertChunksAsync(
        EntityMetadata metadata,
        string tableName,
        IReadOnlyList<ColumnMetadata> columns,
        IReadOnlyList<object> rows,
        BulkOptions options,
        CancellationToken ct)
    {
        if (columns.Count == 0) return 0;
        var effectiveBatch = Math.Max(1, Math.Min(options.BatchSize, _dialect.MaxRowsPerBatch(columns.Count)));
        var affected = 0;
        var prefix = "b" + Guid.NewGuid().ToString("N")[..6] + "_";
        var batch = 0;
        foreach (var chunk in Chunk(rows, effectiveBatch))
        {
            var (sql, parameters) = SqlBuilder.BuildMultiValueInsert(
                metadata, tableName, columns, chunk, prefix + batch++ + "_", _dialect);
            affected += await _session.ExecuteAsync(
                new CommandSpec(sql, parameters, TimeSpan.FromSeconds(options.TimeoutSeconds)), ct)
                .ConfigureAwait(false);
        }
        return affected;
    }

    /// <summary>构造 VALUES 行集作为 Upsert 的 SELECT 来源，参数与列一一对应。</summary>
    private (string Sql, object Parameters) BuildValuesSelect(
        EntityMetadata metadata, IReadOnlyList<ColumnMetadata> columns, IReadOnlyList<object> rows, string prefix)
    {
        var parameters = new DynamicParameters();
        var builder = new StringBuilder("VALUES ");
        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            if (rowIndex > 0) builder.Append(',');
            builder.Append('(');
            for (var columnIndex = 0; columnIndex < columns.Count; columnIndex++)
            {
                if (columnIndex > 0) builder.Append(',');
                var name = $"{prefix}{rowIndex}_{columns[columnIndex].ColumnName}";
                builder.Append('@').Append(name);
                parameters.Add(name, columns[columnIndex].Property.GetValue(rows[rowIndex]));
            }
            builder.Append(')');
        }
        // SQLite 支持 VALUES(...) 直接作为 INSERT 的来源；无需 SELECT。
        return (builder.ToString(), parameters);
    }

    private BulkOptions Resolve(BulkOptions? options) => options ?? new BulkOptions(
        BatchSize: Math.Max(1, _defaults.BatchSize),
        Strategy: BulkStrategy.MultiValueInsert,
        TimeoutSeconds: Math.Max(1, _defaults.TimeoutSeconds));

    private static IEnumerable<IReadOnlyList<TItem>> Chunk<TItem>(IReadOnlyList<TItem> source, int size)
    {
        for (var offset = 0; offset < source.Count; offset += size)
        {
            var take = Math.Min(size, source.Count - offset);
            var buffer = new TItem[take];
            for (var i = 0; i < take; i++) buffer[i] = source[offset + i];
            yield return buffer;
        }
    }
}
