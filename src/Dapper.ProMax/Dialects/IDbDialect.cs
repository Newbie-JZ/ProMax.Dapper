namespace Dapper.ProMax.Dialects;

/// <summary>
/// 数据库方言：封装标识符引用、自增键回读、分页、Upsert 与绑定参数上限等数据库差异。
/// 主库默认使用 <see cref="MySqlDialect"/>，专项 Provider 可注入自己的实现。
/// </summary>
public interface IDbDialect
{
    /// <summary>方言名称（用于诊断日志）。</summary>
    string Name { get; }

    /// <summary>引用表名或列名。</summary>
    /// <param name="identifier">数据库标识符。</param>
    /// <returns>带方言引号的标识符。</returns>
    string Quote(string identifier);

    /// <summary>生成自增主键回读语句。</summary>
    /// <param name="tableName">已引用或不引用的表名。</param>
    /// <returns>SQL 文本。</returns>
    string BuildLastInsertId(string tableName);

    /// <summary>生成主键存在性查询语句。</summary>
    /// <param name="tableName">表名。</param>
    /// <param name="keyColumn">主键列名。</param>
    /// <returns>SQL 文本，使用 <c>@Key</c> 参数。</returns>
    string BuildExists(string tableName, string keyColumn);

    /// <summary>给查询语句追加行数限制。</summary>
    /// <param name="sql">原始查询。</param>
    /// <param name="take">最大行数；小于 0 时抛出。</param>
    /// <returns>带行数限制的 SQL。</returns>
    string BuildLimit(string sql, int take);

    /// <summary>
    /// 生成偏移分页后缀（MySQL / SQLite / PostgreSQL 通用）。
    /// </summary>
    /// <param name="offset">跳过行数。</param>
    /// <param name="take">取行数。</param>
    /// <returns>分页 SQL 后缀。</returns>
    string BuildOffsetLimit(int offset, int take) =>
        $"LIMIT {Math.Max(1, take)} OFFSET {Math.Max(0, offset)}";

    /// <summary>
    /// 生成键集分页的 ORDER BY + LIMIT 后缀（游标条件由调用方并入 WHERE）。
    /// </summary>
    /// <param name="quotedColumn">已引用的排序列。</param>
    /// <param name="descending">是否降序。</param>
    /// <param name="take">取行数。</param>
    /// <returns>排序与行数限制后缀。</returns>
    string BuildKeysetOrderLimit(string quotedColumn, bool descending, int take) =>
        $"ORDER BY {quotedColumn} {(descending ? "DESC" : "ASC")} LIMIT {Math.Max(1, take)}";

    /// <summary>生成「从来源结果集写入并冲突更新」语句。</summary>
    /// <param name="table">目标表。</param>
    /// <param name="columns">写入列。</param>
    /// <param name="conflictColumns">冲突判定列（主键或唯一键）。</param>
    /// <param name="updateColumns">冲突时更新的列。</param>
    /// <param name="sourceSelect">来源 SELECT 子句。</param>
    /// <returns>SQL 文本。</returns>
    string BuildUpsert(
        string table,
        IReadOnlyList<string> columns,
        IReadOnlyList<string> conflictColumns,
        IReadOnlyList<string> updateColumns,
        string sourceSelect);

    /// <summary>单条语句允许的最大绑定参数数。</summary>
    int MaxBindParameters { get; }

    /// <summary>把参数上限换算为单批最大行数（至少 1）。</summary>
    /// <param name="columnCount">单行绑定列数。</param>
    /// <returns>单批最大行数。</returns>
    int MaxRowsPerBatch(int columnCount) => Math.Max(1, MaxBindParameters / Math.Max(1, columnCount));

    /// <summary>是否支持 LOAD DATA 式高速导入。</summary>
    bool SupportsLoadData { get; }

    /// <summary>是否支持 <c>CREATE TEMPORARY TABLE ... LIKE</c>。</summary>
    bool SupportsTemporaryTableLike { get; }
}
