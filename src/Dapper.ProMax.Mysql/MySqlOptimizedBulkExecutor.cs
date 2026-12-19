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
using MySqlConnector;

namespace Dapper.ProMax.Mysql;

/// <summary>
/// MySQL 优化批量执行器：相比主库实现，增加两点针对性处理：
/// 1) 按方言绑定参数上限动态收紧每批行数，避免 65,535 参数溢出；
/// 2) 大批量纯插入走 LOAD DATA LOCAL INFILE 快速路径。
/// Upsert / Update 复用主库暂存表合并能力。
/// </summary>
public sealed class MySqlOptimizedBulkExecutor : IBulkExecutor
{
    private readonly IDbSession _session;
    private readonly IEntityMetadataProvider _metadataProvider;
    private readonly StagingTableManager _staging;
    private readonly IDbDialect _dialect;
    private readonly MySqlProviderOptions _providerOptions;
    private readonly BulkDefaultsOptions _defaults;

    /// <summary>创建批量执行器。</summary>
    /// <param name="session">当前会话。</param>
    /// <param name="metadataProvider">元数据提供者。</param>
    /// <param name="staging">暂存表管理器。</param>
    /// <param name="dialect">方言。</param>
    /// <param name="providerOptions">MySQL 调优选项。</param>
    /// <param name="defaults">批量默认参数。</param>
    public MySqlOptimizedBulkExecutor(
        IDbSession session,
        IEntityMetadataProvider metadataProvider,
        StagingTableManager staging,
        IDbDialect dialect,
        IOptions<MySqlProviderOptions> providerOptions,
        BulkDefaultsOptions defaults)
    {
        _session = session;
        _metadataProvider = metadataProvider;
        _staging = staging;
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
        if (ShouldUseLoadData(option, metadata, rows.Count))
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

    private bool ShouldUseLoadData(BulkOptions option, EntityMetadata metadata, int rowCount)
    {
        var tuning = _providerOptions.LoadData;
        if (!tuning.Enabled || !_dialect.SupportsLoadData) return false;
        if (option.Strategy != BulkStrategy.LoadData) return false;
        if (option.Conflict != BulkConflictOption.None || option.UseStagingTable) return false;
        if (metadata.WritableColumns.Count == 0) return false;
        return rowCount >= Math.Max(1, tuning.MinRows);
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

        var tuning = _providerOptions.LoadData;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(
            BuildCsv(metadata, rows, tuning)));
        var loader = new MySqlBulkLoader(raw)
        {
            TableName = _dialect.Quote(metadata.TableName),
            FieldTerminator = tuning.FieldTerminator.ToString(),
            LineTerminator = tuning.LineTerminator.ToString(),
            FieldQuotationCharacter = tuning.QuoteCharacter,
            FieldQuotationOptional = true,
            EscapeCharacter = tuning.EscapeCharacter,
            NumberOfLinesToSkip = 0,
            ConflictOption = MySqlBulkLoaderConflictOption.None,
            Timeout = options.TimeoutSeconds,
            SourceStream = stream
        };
        return await loader.LoadAsync(ct).ConfigureAwait(false);
    }

    private static string BuildCsv(EntityMetadata metadata, IReadOnlyList<object> rows, MySqlLoadDataTuning tuning)
    {
        var columns = metadata.WritableColumns;
        var builder = new StringBuilder();
        foreach (var row in rows)
        {
            for (var i = 0; i < columns.Count; i++)
            {
                if (i > 0) builder.Append(tuning.FieldTerminator);
                var value = columns[i].Property.GetValue(row);
                builder.Append(Format(value, tuning));
            }
            builder.Append(tuning.LineTerminator);
        }
        return builder.ToString();
    }

    private static string Format(object? value, MySqlLoadDataTuning tuning)
    {
        if (value is null) return @"\N";
        var escape = tuning.EscapeCharacter;
        var quote = tuning.QuoteCharacter;
        string Escape(string text) => text
            .Replace(escape.ToString(), escape.ToString() + escape.ToString(), StringComparison.Ordinal)
            .Replace(quote.ToString(), escape.ToString() + quote.ToString(), StringComparison.Ordinal)
            .Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal)
            .Replace(tuning.LineTerminator.ToString(), " ", StringComparison.Ordinal);
        return value switch
        {
            string text => quote + Escape(text) + quote,
            bool flag => flag ? "1" : "0",
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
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
