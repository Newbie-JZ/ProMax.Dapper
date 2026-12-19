using System.Globalization;
using System.Text;
using Dapper;
using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Crud;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Mapping;
using Dapper.ProMax.Observability;
using MySqlConnector;

namespace Dapper.ProMax.Bulk;

/// <summary>
/// MySQL 批量执行器：多值 INSERT / LOAD DATA / 暂存表合并三种路径。
/// </summary>
public sealed class MySqlBulkExecutor : IBulkExecutor
{
    private readonly IDbSession _session;
    private readonly IEntityMetadataProvider _metadataProvider;
    private readonly BulkDefaultsOptions _defaults;
    private readonly StagingTableManager _staging;

    /// <summary>创建批量执行器。</summary>
    /// <param name="session">当前会话。</param>
    /// <param name="metadataProvider">元数据提供者。</param>
    /// <param name="defaults">注册默认参数。</param>
    /// <param name="staging">暂存表管理器。</param>
    public MySqlBulkExecutor(
        IDbSession session,
        IEntityMetadataProvider metadataProvider,
        BulkDefaultsOptions defaults,
        StagingTableManager staging)
    {
        _session = session;
        _metadataProvider = metadataProvider;
        _defaults = defaults;
        _staging = staging;
    }

    /// <inheritdoc />
    public async Task<int> BulkInsertAsync<T>(
        IReadOnlyList<T> rows, BulkOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0) return 0;
        var metadata = _metadataProvider.Get<T>();
        var option = Resolve(options);
        if (option.Strategy == BulkStrategy.LoadData &&
            option.Conflict == BulkConflictOption.None && !option.UseStagingTable)
        {
            return await LoadDataAsync(metadata, rows.Cast<object>().ToList(), option, ct).ConfigureAwait(false);
        }
        return await InsertChunksAsync(
            metadata, metadata.TableName, metadata.WritableColumns, rows.Cast<object>().ToList(), option, ct)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<int> BulkUpsertAsync<T>(
        IReadOnlyList<T> rows, BulkOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0) return 0;
        var metadata = _metadataProvider.Get<T>();
        var option = Resolve(options);
        var staging = await _staging.CreateAsync(metadata.TableName, ct).ConfigureAwait(false);
        try
        {
            await InsertChunksAsync(
                metadata, staging, metadata.WritableColumns, rows.Cast<object>().ToList(), option, ct)
                .ConfigureAwait(false);
            return await _staging.MergeUpsertAsync(metadata, staging, metadata.WritableColumns, ct)
                .ConfigureAwait(false);
        }
        finally
        {
            await _staging.DropAsync(staging, CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task<int> BulkUpdateAsync<T>(
        IReadOnlyList<T> rows, string[] columns, BulkOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(columns);
        if (rows.Count == 0 || columns.Length == 0) return 0;
        var metadata = _metadataProvider.Get<T>();
        var selected = columns
            .Select(name => metadata.FindByMemberName(name) ?? metadata.FindByColumnName(name))
            .Where(c => c is not null && !c.IsComputed && !c.IsKey)
            .Select(c => c!)
            .Distinct()
            .ToList();
        if (selected.Count == 0) return 0;

        var option = Resolve(options);
        var staging = await _staging.CreateAsync(metadata.TableName, ct).ConfigureAwait(false);
        try
        {
            await InsertChunksAsync(
                metadata, staging, metadata.WritableColumns, rows.Cast<object>().ToList(), option, ct)
                .ConfigureAwait(false);
            return await _staging.MergeUpdateAsync(metadata, staging, selected, ct).ConfigureAwait(false);
        }
        finally
        {
            await _staging.DropAsync(staging, CancellationToken.None).ConfigureAwait(false);
        }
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
        var affected = 0;
        foreach (var chunk in Chunk(keys, option.BatchSize))
        {
            var parameters = new DynamicParameters();
            var names = new List<string>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var name = $"k{i}";
                names.Add("@" + name);
                parameters.Add(name, chunk[i]);
            }
            var sql = $"DELETE FROM {SqlBuilder.Quote(metadata.TableName)} " +
                      $"WHERE {SqlBuilder.Quote(key.ColumnName)} IN ({string.Join(", ", names)})";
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

    private async Task<int> InsertChunksAsync(
        EntityMetadata metadata,
        string tableName,
        IReadOnlyList<ColumnMetadata> columns,
        IReadOnlyList<object> rows,
        BulkOptions options,
        CancellationToken ct)
    {
        var affected = 0;
        var prefix = "b" + Guid.NewGuid().ToString("N")[..6] + "_";
        var batch = 0;
        foreach (var chunk in Chunk(rows, options.BatchSize))
        {
            var (sql, parameters) = SqlBuilder.BuildMultiValueInsert(
                metadata, tableName, columns, chunk, prefix + batch++ + "_");
            affected += await _session.ExecuteAsync(
                new CommandSpec(sql, parameters, TimeSpan.FromSeconds(options.TimeoutSeconds)), ct)
                .ConfigureAwait(false);
        }
        return affected;
    }

    private async Task<int> LoadDataAsync(
        EntityMetadata metadata, IReadOnlyList<object> rows, BulkOptions options, CancellationToken ct)
    {
        if (_session is not ISessionConnectionAccessor accessor)
        {
            throw new InvalidOperationException("LOAD DATA 需要 Dapper.ProMax 会话实现。");
        }
        var raw = accessor.Connection is ProfiledDbConnection profiled
            ? profiled.Inner as MySqlConnection
            : accessor.Connection as MySqlConnection;
        if (raw is null)
        {
            throw new InvalidOperationException("LOAD DATA 需要 MySqlConnector 连接。");
        }
        if (raw.State != System.Data.ConnectionState.Open) await raw.OpenAsync(ct).ConfigureAwait(false);

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(BuildCsv(metadata, rows)));
        var loader = new MySqlBulkLoader(raw)
        {
            TableName = SqlBuilder.Quote(metadata.TableName),
            FieldTerminator = ",",
            LineTerminator = "\n",
            FieldQuotationCharacter = '"',
            FieldQuotationOptional = true,
            EscapeCharacter = '\\',
            NumberOfLinesToSkip = 0,
            ConflictOption = MySqlBulkLoaderConflictOption.None,
            Timeout = options.TimeoutSeconds,
            SourceStream = stream
        };
        return await loader.LoadAsync(ct).ConfigureAwait(false);
    }

    private static string BuildCsv(EntityMetadata metadata, IReadOnlyList<object> rows)
    {
        var columns = metadata.WritableColumns;
        var builder = new StringBuilder();
        foreach (var row in rows)
        {
            for (var i = 0; i < columns.Count; i++)
            {
                if (i > 0) builder.Append(',');
                var value = columns[i].Property.GetValue(row);
                if (value is null)
                {
                    builder.Append(@"\N");
                }
                else if (value is string text)
                {
                    builder.Append('"').Append(text
                        .Replace("\\", "\\\\", StringComparison.Ordinal)
                        .Replace("\"", "\\\"", StringComparison.Ordinal)
                        .Replace("\r", " ", StringComparison.Ordinal)
                        .Replace("\n", " ", StringComparison.Ordinal)).Append('"');
                }
                else
                {
                    builder.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                }
            }
            builder.Append('\n');
        }
        return builder.ToString();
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
