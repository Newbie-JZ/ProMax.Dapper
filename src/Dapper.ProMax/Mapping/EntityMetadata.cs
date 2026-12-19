using System.Reflection;

namespace Dapper.ProMax.Mapping;

/// <summary>
/// 实体元数据：表名、列清单、主键、自增键与写列投影。
/// 所有投影在构造时一次性计算，查询路径零 LINQ 分配。
/// </summary>
public sealed class EntityMetadata
{
    private readonly Dictionary<string, ColumnMetadata> _byColumnName;
    private readonly Dictionary<string, ColumnMetadata> _byMemberName;

    /// <summary>创建实体元数据。</summary>
    /// <param name="tableName">表名。</param>
    /// <param name="columns">列清单。</param>
    /// <exception cref="InvalidOperationException">列名重复时抛出。</exception>
    public EntityMetadata(string tableName, IReadOnlyList<ColumnMetadata> columns)
    {
        TableName = tableName;
        Columns = columns;

        var duplicates = columns.GroupBy(c => c.ColumnName, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        if (duplicates.Count > 0)
        {
            throw new InvalidOperationException(
                $"实体 {tableName} 存在重复列名：{string.Join(", ", duplicates)}");
        }

        PrimaryKey = columns.FirstOrDefault(c => c.IsKey);
        IdentityKey = columns.FirstOrDefault(c => c.IsKey && c.IsIdentity);
        VersionKey = columns.FirstOrDefault(c => c.IsVersion);
        TenantKey = columns.FirstOrDefault(c => c.IsTenantId);
        SoftDeleteKey = columns.FirstOrDefault(c => c.IsSoftDelete);
        WritableColumns = columns
            .Where(c => !c.IsComputed && !(c.IsKey && c.IsIdentity))
            .ToArray();
        ComputedColumns = columns.Where(c => c.IsComputed).ToArray();

        _byColumnName = new Dictionary<string, ColumnMetadata>(columns.Count, StringComparer.OrdinalIgnoreCase);
        _byMemberName = new Dictionary<string, ColumnMetadata>(columns.Count, StringComparer.Ordinal);
        foreach (var column in columns)
        {
            _byColumnName[column.ColumnName] = column;
            _byMemberName[column.MemberName] = column;
        }
    }

    /// <summary>表名。</summary>
    public string TableName { get; }

    /// <summary>全部列（含计算列）。</summary>
    public IReadOnlyList<ColumnMetadata> Columns { get; }

    /// <summary>主键列；未标记时为空。</summary>
    public ColumnMetadata? PrimaryKey { get; }

    /// <summary>自增主键列。</summary>
    public ColumnMetadata? IdentityKey { get; }

    /// <summary>乐观锁版本列。</summary>
    public ColumnMetadata? VersionKey { get; }

    /// <summary>租户标识列。</summary>
    public ColumnMetadata? TenantKey { get; }

    /// <summary>逻辑删除标记列。</summary>
    public ColumnMetadata? SoftDeleteKey { get; }

    /// <summary>可写列：排除计算列与自增主键（构造时预计算）。</summary>
    public IReadOnlyList<ColumnMetadata> WritableColumns { get; }

    /// <summary>计算列（构造时预计算）。</summary>
    public IReadOnlyList<ColumnMetadata> ComputedColumns { get; }

    /// <summary>按列名查找（大小写不敏感，字典索引）。</summary>
    /// <param name="columnName">列名。</param>
    /// <returns>列元数据；不存在返回 <see langword="null"/>。</returns>
    public ColumnMetadata? FindByColumnName(string columnName) =>
        columnName is not null && _byColumnName.TryGetValue(columnName, out var column) ? column : null;

    /// <summary>按成员名查找（字典索引）。</summary>
    /// <param name="memberName">属性名。</param>
    /// <returns>列元数据；不存在返回 <see langword="null"/>。</returns>
    public ColumnMetadata? FindByMemberName(string memberName) =>
        memberName is not null && _byMemberName.TryGetValue(memberName, out var column) ? column : null;
}
