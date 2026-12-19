namespace Dapper.ProMax.Mapping;

/// <summary>
/// 可审计实体：由框架在插入/更新时自动填充时间戳与软删除标记。
/// </summary>
public interface IAuditableEntity
{
    /// <summary>创建时间（UTC）。</summary>
    DateTimeOffset CreatedAt { get; set; }

    /// <summary>最后修改时间（UTC）。</summary>
    DateTimeOffset UpdatedAt { get; set; }

    /// <summary>是否已软删除。</summary>
    bool IsDeleted { get; set; }
}
