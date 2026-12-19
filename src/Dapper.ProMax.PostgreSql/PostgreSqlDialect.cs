using Dapper.ProMax.Dialects;

namespace Dapper.ProMax.PostgreSql;

/// <summary>
/// PostgreSQL 方言：双引号标识符、<c>lastval()</c> 自增回读、<c>ON CONFLICT ... DO UPDATE</c>。
/// 参数上限取 PostgreSQL 协议默认 65,535；支持 COPY 高速导入。
/// </summary>
public sealed class PostgreSqlDialect : DialectBase
{
    /// <summary>默认单例。</summary>
    public static PostgreSqlDialect Instance { get; } = new();

    /// <summary>创建 PostgreSQL 方言。</summary>
    public PostgreSqlDialect()
        : base(nameof(PostgreSqlDialect), '"', '"', 65_535, supportsLoadData: true, supportsTemporaryTableLike: false)
    {
    }

    /// <inheritdoc />
    public override string BuildLastInsertId(string tableName) => "SELECT lastval()";

    /// <summary>
    /// 生成 PostgreSQL 幂等 Upsert：冲突时更新列取 <c>EXCLUDED.&lt;col&gt;</c>。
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
            throw new ArgumentException("PostgreSQL Upsert 至少需要一列冲突判定键。", nameof(conflictColumns));
        }
        var names = string.Join(", ", columns.Select(Quote));
        var conflicts = string.Join(", ", conflictColumns.Select(Quote));
        var updates = string.Join(", ", updateColumns.Select(c => $"{Quote(c)} = EXCLUDED.{Quote(c)}"));
        return $"INSERT INTO {Quote(table)} ({names}) {sourceSelect} " +
               $"ON CONFLICT({conflicts}) DO UPDATE SET {updates}";
    }
}
