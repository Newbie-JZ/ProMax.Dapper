using System.Reflection;

namespace Dapper.ProMax.Mapping;

/// <summary>
/// 实体元数据：表名、列清单、主键、自增键与写列投影。
/// </summary>
public sealed class EntityMetadata
{
    /// <summary>创建实体元数据。</summary>
    /// <param name="tableName">表名。</param>
    /// <param name="columns">列清单。</param>
    /// <exception cref="InvalidOperationException">列名重复时抛出。</exception>
    public EntityMetadata(string tableName, IReadOnlyList<ColumnMetadata> columns)
    {
        TableName = tableName;
        Columns = columns;
        PrimaryKey = columns.FirstOrDefault(c => c.IsKey);
        IdentityKey = columns.FirstOrDefault(c => c.IsKey && c.IsIdentity);
        var duplicates = columns.GroupBy(c => c.ColumnName, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        if (duplicates.Count > 0)
        {
            throw new InvalidOperationException(
                $"实体 {tableName} 存在重复列名：{string.Join(", ", duplicates)}");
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
    public ColumnMetadata? VersionKey => Columns.FirstOrDefault(c => c.IsVersion);

    /// <summary>租户标识列。</summary>
    public ColumnMetadata? TenantKey => Columns.FirstOrDefault(c => c.IsTenantId);

    /// <summary>逻辑删除标记列。</summary>
    public ColumnMetadata? SoftDeleteKey => Columns.FirstOrDefault(c => c.IsSoftDelete);

    /// <summary>可写列：排除计算列与自增主键。</summary>
    public IReadOnlyList<ColumnMetadata> WritableColumns => Columns
        .Where(c => !c.IsComputed && !(c.IsKey && c.IsIdentity))
        .ToList();

    /// <summary>计算列。</summary>
    public IReadOnlyList<ColumnMetadata> ComputedColumns => Columns.Where(c => c.IsComputed).ToList();

    /// <summary>按列名查找（大小写不敏感）。</summary>
    /// <param name="columnName">列名。</param>
    /// <returns>列元数据；不存在返回 <see langword="null"/>。</returns>
    public ColumnMetadata? FindByColumnName(string columnName) => Columns
        .FirstOrDefault(c => string.Equals(c.ColumnName, columnName, StringComparison.OrdinalIgnoreCase));

    /// <summary>按成员名查找。</summary>
    /// <param name="memberName">属性名。</param>
    /// <returns>列元数据；不存在返回 <see langword="null"/>。</returns>
    public ColumnMetadata? FindByMemberName(string memberName) => Columns
        .FirstOrDefault(c => string.Equals(c.MemberName, memberName, StringComparison.Ordinal));
}
