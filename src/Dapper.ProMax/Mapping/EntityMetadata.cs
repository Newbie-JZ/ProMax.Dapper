using System.Reflection;

namespace Dapper.ProMax.Mapping;

/// <summary>
/// 单一元数据列描述：读写双向共用，避免两套配置漂移。
/// </summary>
public sealed class ColumnMetadata
{
    /// <summary>创建列元数据。</summary>
    /// <param name="property">CLR 属性。</param>
    /// <param name="columnName">列名。</param>
    /// <param name="isKey">是否主键。</param>
    /// <param name="isIdentity">是否自增。</param>
    /// <param name="isComputed">是否计算列。</param>
    public ColumnMetadata(PropertyInfo property, string columnName, bool isKey, bool isIdentity, bool isComputed)
    {
        Property = property;
        ColumnName = columnName;
        IsKey = isKey;
        IsIdentity = isIdentity;
        IsComputed = isComputed;
    }

    /// <summary>CLR 属性名。</summary>
    public string MemberName => Property.Name;

    /// <summary>数据库列名。</summary>
    public string ColumnName { get; }

    /// <summary>对应属性。</summary>
    public PropertyInfo Property { get; }

    /// <summary>属性 CLR 类型。</summary>
    public Type ClrType => Property.PropertyType;

    /// <summary>是否主键。</summary>
    public bool IsKey { get; }

    /// <summary>是否自增列。</summary>
    public bool IsIdentity { get; }

    /// <summary>是否计算列（不进写列清单）。</summary>
    public bool IsComputed { get; }
}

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
