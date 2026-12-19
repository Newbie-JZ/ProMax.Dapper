using System.Globalization;
using System.Text;
using Dapper;
using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Bulk;
using Dapper.ProMax.Crud;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Mapping;
using Dapper.ProMax.Observability;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Dapper.ProMax.PostgreSql;

/// <summary>
/// PostgreSQL 优化批量执行器：相比通用实现，增加 COPY TEXT 高速导入快速路径。
/// Upsert 走 <c>ON CONFLICT DO UPDATE</c>，参数上限感知分批，删除/更新参数化。
/// </summary>
public sealed class PostgreSqlOptimizedBulkExecutor : IBulkExecutor
{
    private readonly IDbSession _session;
    private readonly IEntityMetadataProvider _metadataProvider;
    private readonly IDbDialect _dialect;
    private readonly PostgreSqlProviderOptions _providerOptions;
    private readonly BulkDefaultsOptions _defaults;

    /// <summary>创建批量执行器。</summary>
    /// <param name="session">当前会话。</param>
    /// <param name="metadataProvider">元数据提供者。</param>
    /// <param name="dialect">方言。</param>
    /// <param name="providerOptions">PostgreSQL 调优选项。</param>
    /// <param name="defaults">批量默认参数。</param>
    public PostgreSqlOptimizedBulkExecutor(
        IDbSession session,
        IEntityMetadataProvider metadataProvider,
        IDbDialect dialect,
        IOptions<PostgreSqlProviderOptions> providerOptions,
        BulkDefaultsOptions defaults)
    {
        _session = session;
        _metadataProvider = metadataProvider;
        _dialect = dialect;
        _providerOptions = providerOptions.Value;
        _defaults = defaults;
    }

    /// <inheritdoc />
    public async Task<int> BulkInsertAsync<T>(
        IReadOnlyList<T> rows, BulkOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0) return 0;
        var metadata = _metadataProvider.Get<T>();
        var option = Resolve(options);
        if (ShouldUseCopy(option, metadata, rows.Count))
        {
            return await CopyAsync(metadata, rows.Cast<object>().ToList(), option, ct).ConfigureAwait(false);
        }
        return await InsertChunksAsync(
            metadata, metadata.TableName, metadata.WritableColumns, rows.Cast<object>().ToList(), option, ct)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<int> BulkUpsertAsync<T>(
        IReadOnlyList<T> rows, BulkOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0) return Task.FromResult(0);
        var metadata = _metadataProvider.Get<T>();
        var key = metadata.PrimaryKey ?? throw new InvalidOperationException("Upsert 要求实体有主键。");
        return UpsertChunksAsync(
            metadata, metadata.WritableColumns, key, rows.Cast<object>().ToList(), Resolve(options), ct);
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

        var option = Resolve(options);
        var affected = 0;
        foreach (var row in rows)
        {
            if (row is null) continue;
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

    private BulkOptions Resolve(BulkOptions? options) => options ?? new BulkOptions(
        BatchSize: Math.Max(1, _defaults.BatchSize),
        Strategy: _defaults.Strategy,
        TimeoutSeconds: Math.Max(1, _defaults.TimeoutSeconds));

    private bool ShouldUseCopy(BulkOptions option, EntityMetadata metadata, int rowCount)
    {
        var tuning = _providerOptions.Copy;
        if (!tuning.Enabled || !_dialect.SupportsLoadData) return false;
        if (option.Strategy != BulkStrategy.LoadData) return false;
        if (option.Conflict != BulkConflictOption.None || option.UseStagingTable) return false;
        if (metadata.WritableColumns.Count == 0) return false;
        return rowCount >= Math.Max(1, tuning.MinRows);
    }

    private async Task<int> CopyAsync(
        EntityMetadata metadata, IReadOnlyList<object> rows, BulkOptions options, CancellationToken ct)
    {
        if (_session is not ISessionConnectionAccessor accessor)
        {
            throw new InvalidOperationException("COPY 需要 Dapper.ProMax 会话实现。");
        }
        var raw = accessor.Connection is ProfiledDbConnection profiled
            ? profiled.Inner as NpgsqlConnection
            : accessor.Connection as NpgsqlConnection;
        if (raw is null)
        {
            throw new InvalidOperationException("COPY 需要 Npgsql 连接。");
        }
        if (raw.State != System.Data.ConnectionState.Open) await raw.OpenAsync(ct).ConfigureAwait(false);

        var tuning = _providerOptions.Copy;
        var columns = metadata.WritableColumns;
        var copySql = $"COPY {_dialect.Quote(metadata.TableName)} (" +
                      string.Join(", ", columns.Select(c => _dialect.Quote(c.ColumnName))) + ") FROM STDIN";
        var written = 0;
        await using (var writer = await raw.BeginTextImportAsync(copySql, ct).ConfigureAwait(false))
        {
            foreach (var row in rows)
            {
                var fields = new string[columns.Count];
                for (var i = 0; i < columns.Count; i++)
                {
                    fields[i] = Format(columns[i].Property.GetValue(row), tuning);
                }
                await writer.WriteLineAsync(string.Join(tuning.FieldTerminator.ToString(), fields))
                    .ConfigureAwait(false);
                written++;
            }
        }
        return written;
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
            var batchPrefix = prefix + batch++ + "_";
            var parameters = new DynamicParameters();
            var builder = new StringBuilder("VALUES ");
            for (var rowIndex = 0; rowIndex < chunk.Count; rowIndex++)
            {
                if (rowIndex > 0) builder.Append(',');
                builder.Append('(');
                for (var columnIndex = 0; columnIndex < columns.Count; columnIndex++)
                {
                    if (columnIndex > 0) builder.Append(',');
                    var name = $"{batchPrefix}{rowIndex}_{columns[columnIndex].ColumnName}";
                    builder.Append('@').Append(name);
                    parameters.Add(name, columns[columnIndex].Property.GetValue(chunk[rowIndex]));
                }
                builder.Append(')');
            }
            var updateColumns = columns.Where(c => !c.IsKey).ToList();
            var sql = _dialect.BuildUpsert(
                metadata.TableName,
                columns.Select(c => c.ColumnName).ToList(),
                [key.ColumnName],
                updateColumns.Select(c => c.ColumnName).ToList(),
                builder.ToString());
            affected += await _session.ExecuteAsync(
                new CommandSpec(sql, parameters, TimeSpan.FromSeconds(options.TimeoutSeconds)), ct)
                .ConfigureAwait(false);
        }
        return affected;
    }

    private static string Format(object? value, PostgreSqlCopyTuning tuning)
    {
        if (value is null) return tuning.NullMarker;
        return value switch
        {
            string text => text
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("\t", "\\t", StringComparison.Ordinal)
                .Replace("\n", "\\n", StringComparison.Ordinal)
                .Replace("\r", "\\r", StringComparison.Ordinal),
            bool flag => flag ? "t" : "f",
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? tuning.NullMarker
        };
    }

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
