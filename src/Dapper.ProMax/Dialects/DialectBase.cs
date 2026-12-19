namespace Dapper.ProMax.Dialects;

/// <summary>
/// 方言基类：统一标识符校验与通用片段，数据库差异由派生类覆写。
/// </summary>
public abstract class DialectBase : IDbDialect
{
    private readonly char _open;
    private readonly char _close;

    /// <summary>创建方言。</summary>
    /// <param name="name">方言名称。</param>
    /// <param name="open">标识符起始引号。</param>
    /// <param name="close">标识符结束引号。</param>
    /// <param name="maxBindParameters">单语句绑定参数上限。</param>
    /// <param name="supportsLoadData">是否支持 LOAD DATA。</param>
    /// <param name="supportsTemporaryTableLike">是否支持 CREATE TEMPORARY TABLE ... LIKE。</param>
    protected DialectBase(
        string name,
        char open,
        char close,
        int maxBindParameters,
        bool supportsLoadData,
        bool supportsTemporaryTableLike)
    {
        if (maxBindParameters <= 0) throw new ArgumentOutOfRangeException(nameof(maxBindParameters));
        Name = name;
        _open = open;
        _close = close;
        MaxBindParameters = maxBindParameters;
        SupportsLoadData = supportsLoadData;
        SupportsTemporaryTableLike = supportsTemporaryTableLike;
    }

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    public int MaxBindParameters { get; }

    /// <inheritdoc />
    public bool SupportsLoadData { get; }

    /// <inheritdoc />
    public bool SupportsTemporaryTableLike { get; }

    /// <inheritdoc />
    public virtual string Quote(string identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier) ||
            identifier.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
        {
            throw new ArgumentException($"非法 SQL 标识符：{identifier}", nameof(identifier));
        }
        return $"{_open}{identifier}{_close}";
    }

    /// <inheritdoc />
    public abstract string BuildLastInsertId(string tableName);

    /// <inheritdoc />
    public virtual string BuildExists(string tableName, string keyColumn) =>
        $"SELECT COUNT(1) FROM {Quote(tableName)} WHERE {Quote(keyColumn)} = @Key";

    /// <inheritdoc />
    public virtual string BuildLimit(string sql, int take)
    {
        if (take < 0) throw new ArgumentOutOfRangeException(nameof(take));
        return $"{sql} LIMIT {take}";
    }

    /// <inheritdoc />
    public abstract string BuildUpsert(
        string table,
        IReadOnlyList<string> columns,
        IReadOnlyList<string> conflictColumns,
        IReadOnlyList<string> updateColumns,
        string sourceSelect);
}
