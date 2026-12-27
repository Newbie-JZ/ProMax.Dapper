using System.Globalization;
using System.Text;
using Dapper;
using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Bulk;
using ProMax.Dapper.Crud;
using ProMax.Dapper.DependencyInjection;
using ProMax.Dapper.Dialects;
using ProMax.Dapper.Mapping;
using ProMax.Dapper.Observability;
using Microsoft.Extensions.Options;
using MySqlConnector;

namespace ProMax.Dapper.Mysql;

/// <summary>
/// MySQL 优化批量执行器：通用逻辑由 <see cref="BulkExecutorBase"/> 提供，
/// 覆写：大批量纯插入走 LOAD DATA LOCAL INFILE；Upsert / Update 走暂存表合并。
/// </summary>
public sealed class MySqlOptimizedBulkExecutor : BulkExecutorBase
{
    private readonly StagingTableManager _staging;
    private readonly MySqlProviderOptions _providerOptions;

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
        : base(session, metadataProvider, dialect, defaults)
    {
        _staging = staging;
        _providerOptions = providerOptions.Value;
    }

    /// <inheritdoc />
    public override async Task<int> BulkUpsertAsync<T>(
        IReadOnlyList<T> rows, BulkOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0) return 0;
        var metadata = MetadataProvider.Get<T>();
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
    public override async Task<int> BulkUpdateAsync<T>(
        IReadOnlyList<T> rows, string[] columns, BulkOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(columns);
        if (rows.Count == 0 || columns.Length == 0) return 0;
        var metadata = MetadataProvider.Get<T>();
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
    protected override bool ShouldUseFastPath(BulkOptions option, EntityMetadata metadata, int rowCount)
    {
        var tuning = _providerOptions.LoadData;
        if (!tuning.Enabled || !Dialect.SupportsLoadData) return false;
        if (option.Strategy != BulkStrategy.LoadData) return false;
        if (option.Conflict != BulkConflictOption.None || option.UseStagingTable) return false;
        if (metadata.WritableColumns.Count == 0) return false;
        return rowCount >= Math.Max(1, tuning.MinRows);
    }

    /// <inheritdoc />
    protected override async Task<int> FastInsertAsync(
        EntityMetadata metadata, IReadOnlyList<object> rows, BulkOptions option, CancellationToken ct)
    {
        if (Session is not ISessionConnectionAccessor accessor)
        {
            throw new InvalidOperationException("LOAD DATA 需要 ProMax.Dapper 会话实现。");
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
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(BuildCsv(metadata, rows, tuning)));
        var loader = new MySqlBulkLoader(raw)
        {
            TableName = Dialect.Quote(metadata.TableName),
            FieldTerminator = tuning.FieldTerminator.ToString(),
            LineTerminator = tuning.LineTerminator.ToString(),
            FieldQuotationCharacter = tuning.QuoteCharacter,
            FieldQuotationOptional = true,
            EscapeCharacter = tuning.EscapeCharacter,
            NumberOfLinesToSkip = 0,
            ConflictOption = MySqlBulkLoaderConflictOption.None,
            Timeout = option.TimeoutSeconds,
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
            .Replace("\n", " ", StringComparison.Ordinal);
        return value switch
        {
            string text => quote + Escape(text) + quote,
            bool flag => flag ? "1" : "0",
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
        };
    }
}
