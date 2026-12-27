using System.Reflection;

namespace ProMax.Dapper.Mapping;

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
    /// <param name="isVersion">是否乐观锁版本列。</param>
    /// <param name="isTenantId">是否租户标识列。</param>
    /// <param name="isSoftDelete">是否逻辑删除标记列。</param>
    /// <param name="writePolicy">写入策略。</param>
    public ColumnMetadata(
        PropertyInfo property,
        string columnName,
        bool isKey,
        bool isIdentity,
        bool isComputed,
        bool isVersion = false,
        bool isTenantId = false,
        bool isSoftDelete = false,
        WritePolicy writePolicy = WritePolicy.Always)
    {
        Property = property;
        ColumnName = columnName;
        IsKey = isKey;
        IsIdentity = isIdentity;
        IsComputed = isComputed;
        IsVersion = isVersion;
        IsTenantId = isTenantId;
        IsSoftDelete = isSoftDelete;
        WritePolicy = writePolicy;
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

    /// <summary>是否乐观锁版本列。</summary>
    public bool IsVersion { get; }

    /// <summary>是否租户标识列。</summary>
    public bool IsTenantId { get; }

    /// <summary>是否逻辑删除标记列。</summary>
    public bool IsSoftDelete { get; }

    /// <summary>写入策略。</summary>
    public WritePolicy WritePolicy { get; }
}
