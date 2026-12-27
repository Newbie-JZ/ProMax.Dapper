using System.Globalization;
using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Bulk;
using ProMax.Dapper.DependencyInjection;
using ProMax.Dapper.Dialects;
using ProMax.Dapper.Mapping;
using ProMax.Dapper.Observability;
using Microsoft.Extensions.Options;
using Npgsql;

namespace ProMax.Dapper.PostgreSql;

/// <summary>
/// PostgreSQL 批量执行器：通用逻辑由 <see cref="BulkExecutorBase"/> 提供，
/// 覆写快速路径接入 COPY TEXT 高速导入；Upsert 走 ON CONFLICT DO UPDATE。
/// </summary>
public sealed class PostgreSqlOptimizedBulkExecutor : BulkExecutorBase
{
    private readonly PostgreSqlProviderOptions _providerOptions;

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
        : base(session, metadataProvider, dialect, defaults) => _providerOptions = providerOptions.Value;

    /// <inheritdoc />
    protected override bool ShouldUseFastPath(BulkOptions option, EntityMetadata metadata, int rowCount)
    {
        var tuning = _providerOptions.Copy;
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
            throw new InvalidOperationException("COPY 需要 ProMax.Dapper 会话实现。");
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
        var copySql = $"COPY {Dialect.Quote(metadata.TableName)} (" +
                      string.Join(", ", columns.Select(c => Dialect.Quote(c.ColumnName))) + ") FROM STDIN";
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
}
