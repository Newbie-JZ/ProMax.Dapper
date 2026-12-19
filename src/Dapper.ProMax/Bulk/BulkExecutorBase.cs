using System.Text;
using Dapper;
using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Crud;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.Bulk;

/// <summary>
/// 批量执行器抽象基类：承载所有方言无关的通用逻辑（分批、多值插入、Upsert、逐行更新、按主键删除）。
/// Provider 只需覆写 <see cref="ShouldUseFastPath"/> 与 <see cref="FastInsertAsync"/> 接入数据库专项快速路径。
/// </summary>
public abstract class BulkExecutorBase : IBulkExecutor
{
    /// <summary>当前会话。</summary>
    protected IDbSession Session { get; }

    /// <summary>元数据提供者。</summary>
    protected IEntityMetadataProvider MetadataProvider { get; }

    /// <summary>方言。</summary>
    protected IDbDialect Dialect { get; }

    /// <summary>批量默认参数。</summary>
    protected BulkDefaultsOptions Defaults { get; }

    /// <summary>创建批量执行器基类。</summary>
    /// <param name="session">当前会话。</param>
    /// <param name="metadataProvider">元数据提供者。</param>
    /// <param name="dialect">方言。</param>
    /// <param name="defaults">批量默认参数。</param>
    protected BulkExecutorBase(
        IDbSession session,
        IEntityMetadataProvider metadataProvider,
        IDbDialect dialect,
        BulkDefaultsOptions defaults)
    {
        Session = session;
        MetadataProvider = metadataProvider;
        Dialect = dialect;
        Defaults = defaults;
    }

    /// <inheritdoc />
    public virtual async Task<int> BulkInsertAsync<T>(
        IReadOnlyList<T> rows, BulkOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0) return 0;
        var metadata = MetadataProvider.Get<T>();
        var option = Resolve(options);
        if (ShouldUseFastPath(option, metadata, rows.Count))
        {
            var objects = rows.Cast<object>().ToList();
            return await FastInsertAsync(metadata, objects, option, ct).ConfigureAwait(false);
        }
        return await InsertChunksAsync(
            metadata, metadata.TableName, metadata.WritableColumns, rows.Cast<object>().ToList(), option, ct)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public virtual Task<int> BulkUpsertAsync<T>(
        IReadOnlyList<T> rows, BulkOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0) return Task.FromResult(0);
        var metadata = MetadataProvider.Get<T>();
        var key = metadata.PrimaryKey ?? throw new InvalidOperationException("Upsert 要求实体有主键。");
        return UpsertChunksAsync(
            metadata, metadata.WritableColumns, key, rows.Cast<object>().ToList(), Resolve(options), ct);
    }

    /// <inheritdoc />
    public virtual async Task<int> BulkUpdateAsync<T>(
        IReadOnlyList<T> rows, string[] columns, BulkOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(columns);
        if (rows.Count == 0 || columns.Length == 0) return 0;
        var metadata = MetadataProvider.Get<T>();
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
            var (sql, parameters) = BuildUpdateRow(metadata, key, selected, row);
            affected += await Session.ExecuteAsync(
                new CommandSpec(sql, parameters, TimeSpan.FromSeconds(option.TimeoutSeconds)), ct)
                .ConfigureAwait(false);
        }
        return affected;
    }

    /// <inheritdoc />
    public virtual async Task<int> BulkDeleteByKeyAsync<T>(
        IReadOnlyList<object> keys, BulkOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Count == 0) return 0;
        var metadata = MetadataProvider.Get<T>();
        var key = metadata.PrimaryKey ?? throw new InvalidOperationException("批量删除要求实体有主键。");
        var option = Resolve(options);
        var maxKeys = Dialect.MaxBindParameters;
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
            var sql = $"DELETE FROM {Dialect.Quote(metadata.TableName)} " +
                      $"WHERE {Dialect.Quote(key.ColumnName)} IN ({string.Join(", ", names)})";
            affected += await Session.ExecuteAsync(
                new CommandSpec(sql, parameters, TimeSpan.FromSeconds(option.TimeoutSeconds)), ct)
                .ConfigureAwait(false);
        }
        return affected;
    }

    /// <summary>是否走数据库专项快速路径；默认不走。</summary>
    /// <param name="option">批量选项。</param>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="rowCount">行数。</param>
    /// <returns>走快速路径返回 true。</returns>
    protected virtual bool ShouldUseFastPath(BulkOptions option, EntityMetadata metadata, int rowCount) => false;

    /// <summary>数据库专项快速插入；基类实现为通用多值插入。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="rows">数据行。</param>
    /// <param name="option">批量选项。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>受影响行数。</returns>
    protected virtual Task<int> FastInsertAsync(
        EntityMetadata metadata, IReadOnlyList<object> rows, BulkOptions option, CancellationToken ct) =>
        InsertChunksAsync(metadata, metadata.TableName, metadata.WritableColumns, rows, option, ct);

    /// <summary>解析批量选项（应用注册默认值）。</summary>
    /// <param name="options">调用方选项；可为空。</param>
    /// <returns>解析后的选项。</returns>
    protected BulkOptions Resolve(BulkOptions? options) => options ?? new BulkOptions(
        BatchSize: Math.Max(1, Defaults.BatchSize),
        Strategy: Defaults.Strategy,
        TimeoutSeconds: Math.Max(1, Defaults.TimeoutSeconds));

    /// <summary>生成按主键更新指定列的语句。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="key">主键列。</param>
    /// <param name="selected">更新列。</param>
    /// <param name="row">数据行。</param>
    /// <returns>SQL 与参数。</returns>
    protected (string Sql, object Parameters) BuildUpdateRow(
        EntityMetadata metadata, ColumnMetadata key, IReadOnlyList<ColumnMetadata> selected, object row)
    {
        var parameters = new DynamicParameters();
        var sets = new List<string>();
        foreach (var column in selected)
        {
            var name = "s_" + column.ColumnName;
            parameters.Add(name, column.Property.GetValue(row));
            sets.Add($"{Dialect.Quote(column.ColumnName)} = @{name}");
        }
        parameters.Add("Key", key.Property.GetValue(row));
        var sql = $"UPDATE {Dialect.Quote(metadata.TableName)} SET {string.Join(", ", sets)} " +
                  $"WHERE {Dialect.Quote(key.ColumnName)} = @Key";
        return (sql, parameters);
    }

    /// <summary>分批 Upsert。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="columns">写入列。</param>
    /// <param name="key">主键列。</param>
    /// <param name="rows">数据行。</param>
    /// <param name="options">批量选项。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>受影响行数。</returns>
    protected async Task<int> UpsertChunksAsync(
        EntityMetadata metadata,
        IReadOnlyList<ColumnMetadata> columns,
        ColumnMetadata key,
        IReadOnlyList<object> rows,
        BulkOptions options,
        CancellationToken ct)
    {
        if (columns.Count == 0) return 0;
        var effectiveBatch = Math.Max(1, Math.Min(options.BatchSize, Dialect.MaxRowsPerBatch(columns.Count)));
        var affected = 0;
        var prefix = "u" + Guid.NewGuid().ToString("N")[..6] + "_";
        var batch = 0;
        foreach (var chunk in Chunk(rows, effectiveBatch))
        {
            var (sourceSql, parameters) = BuildUpsertSource(columns, chunk, prefix + batch++ + "_");
            var updateColumns = columns.Where(c => !c.IsKey).ToList();
            var sql = Dialect.BuildUpsert(
                metadata.TableName,
                columns.Select(c => c.ColumnName).ToList(),
                [key.ColumnName],
                updateColumns.Select(c => c.ColumnName).ToList(),
                sourceSql);
            affected += await Session.ExecuteAsync(
                new CommandSpec(sql, parameters, TimeSpan.FromSeconds(options.TimeoutSeconds)), ct)
                .ConfigureAwait(false);
        }
        return affected;
    }

    /// <summary>生成 Upsert 的来源行集；默认 VALUES 形式。</summary>
    /// <param name="columns">写入列。</param>
    /// <param name="rows">数据行。</param>
    /// <param name="prefix">参数前缀。</param>
    /// <returns>SQL 片段与参数。</returns>
    protected (string Sql, object Parameters) BuildUpsertSource(
        IReadOnlyList<ColumnMetadata> columns, IReadOnlyList<object> rows, string prefix) =>
        BuildValuesSelect(columns, rows, prefix);

    /// <summary>分批多值插入。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="tableName">目标表名。</param>
    /// <param name="columns">写入列。</param>
    /// <param name="rows">数据行。</param>
    /// <param name="options">批量选项。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>受影响行数。</returns>
    protected async Task<int> InsertChunksAsync(
        EntityMetadata metadata,
        string tableName,
        IReadOnlyList<ColumnMetadata> columns,
        IReadOnlyList<object> rows,
        BulkOptions options,
        CancellationToken ct)
    {
        if (columns.Count == 0) return 0;
        var effectiveBatch = Math.Max(1, Math.Min(options.BatchSize, Dialect.MaxRowsPerBatch(columns.Count)));
        var affected = 0;
        var prefix = "b" + Guid.NewGuid().ToString("N")[..6] + "_";
        var batch = 0;
        foreach (var chunk in Chunk(rows, effectiveBatch))
        {
            var (sql, parameters) = SqlBuilder.BuildMultiValueInsert(
                metadata, tableName, columns, chunk, prefix + batch++ + "_", Dialect);
            affected += await Session.ExecuteAsync(
                new CommandSpec(sql, parameters, TimeSpan.FromSeconds(options.TimeoutSeconds)), ct)
                .ConfigureAwait(false);
        }
        return affected;
    }

    /// <summary>生成 VALUES 行集。</summary>
    /// <param name="columns">写入列。</param>
    /// <param name="rows">数据行。</param>
    /// <param name="prefix">参数前缀。</param>
    /// <returns>SQL 片段与参数。</returns>
    protected (string Sql, object Parameters) BuildValuesSelect(
        IReadOnlyList<ColumnMetadata> columns, IReadOnlyList<object> rows, string prefix)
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
        return (builder.ToString(), parameters);
    }

    /// <summary>按大小分块。</summary>
    /// <typeparam name="TItem">元素类型。</typeparam>
    /// <param name="source">源集合。</param>
    /// <param name="size">块大小。</param>
    /// <returns>分块序列。</returns>
    protected static IEnumerable<IReadOnlyList<TItem>> Chunk<TItem>(IReadOnlyList<TItem> source, int size)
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
