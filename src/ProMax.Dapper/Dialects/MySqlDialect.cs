namespace ProMax.Dapper.Dialects;

/// <summary>
/// MySQL 方言（主库默认）：反引号标识符、<c>LAST_INSERT_ID()</c>、<c>ON DUPLICATE KEY UPDATE</c>。
/// 保持与主库历史行为完全一致，确保既有用户零回归。
/// </summary>
public sealed class MySqlDialect : DialectBase
{
    /// <summary>默认单例。</summary>
    public static MySqlDialect Instance { get; } = new();

    /// <summary>创建 MySQL 方言。</summary>
    public MySqlDialect()
        : base(nameof(MySqlDialect), '`', '`', 65_535, supportsLoadData: true, supportsTemporaryTableLike: true)
    {
    }

    /// <inheritdoc />
    public override string BuildLastInsertId(string tableName) =>
        $"SELECT LAST_INSERT_ID() FROM {Quote(tableName)} LIMIT 1";

    /// <inheritdoc />
    public override string BuildUpsert(
        string table,
        IReadOnlyList<string> columns,
        IReadOnlyList<string> conflictColumns,
        IReadOnlyList<string> updateColumns,
        string sourceSelect)
    {
        var names = string.Join(", ", columns.Select(Quote));
        var updates = string.Join(", ", updateColumns.Select(c => $"{Quote(c)} = VALUES({Quote(c)})"));
        return $"INSERT INTO {Quote(table)} ({names}) {sourceSelect} ON DUPLICATE KEY UPDATE {updates}";
    }
}
