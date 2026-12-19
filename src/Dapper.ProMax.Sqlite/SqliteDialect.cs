using Dapper.ProMax.Dialects;

namespace Dapper.ProMax.Sqlite;

/// <summary>
/// SQLite 方言：双引号标识符、<c>last_insert_rowid()</c>、<c>ON CONFLICT ... DO UPDATE</c>。
/// 参数上限取 SQLite 保守默认 999（SQLITE_MAX_VARIABLE_NUMBER），低于 MySQL 故批量会切得更细。
/// </summary>
public sealed class SqliteDialect : DialectBase
{
    /// <summary>默认单例。</summary>
    public static SqliteDialect Instance { get; } = new();

    /// <summary>创建 SQLite 方言。</summary>
    public SqliteDialect()
        : base(nameof(SqliteDialect), '"', '"', 999, supportsLoadData: false, supportsTemporaryTableLike: false)
    {
    }

    /// <inheritdoc />
    public override string BuildLastInsertId(string tableName) => "SELECT last_insert_rowid()";

    /// <summary>
    /// 生成 SQLite 幂等 Upsert：冲突时更新列取 <c>excluded.&lt;col&gt;</c>。
    /// </summary>
    /// <param name="table">目标表。</param>
    /// <param name="columns">写入列。</param>
    /// <param name="conflictColumns">冲突判定列（主键或唯一键）。</param>
    /// <param name="updateColumns">冲突时更新的列。</param>
    /// <param name="sourceSelect">来源 SELECT 子句。</param>
    /// <returns>SQL 文本。</returns>
    public override string BuildUpsert(
        string table,
        IReadOnlyList<string> columns,
        IReadOnlyList<string> conflictColumns,
        IReadOnlyList<string> updateColumns,
        string sourceSelect)
    {
        if (conflictColumns.Count == 0)
        {
            throw new ArgumentException("SQLite Upsert 至少需要一列冲突判定键。", nameof(conflictColumns));
        }
        var names = string.Join(", ", columns.Select(Quote));
        var conflicts = string.Join(", ", conflictColumns.Select(Quote));
        var updates = string.Join(", ", updateColumns.Select(c => $"{Quote(c)} = excluded.{Quote(c)}"));
        return $"INSERT INTO {Quote(table)} ({names}) {sourceSelect} " +
               $"ON CONFLICT({conflicts}) DO UPDATE SET {updates}";
    }
}
