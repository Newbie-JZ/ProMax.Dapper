namespace ProMax.Dapper.Mapping;

/// <summary>
/// 通用实体基类：主键 + 创建时间 + 修改时间 + 软删除。
/// 子类按需标注主键生成策略（自增 / 雪花 / 业务赋值）。
/// </summary>
/// <typeparam name="TKey">主键类型。</typeparam>
public abstract class EntityBase<TKey> : IAuditableEntity
{
    /// <summary>自增主键。</summary>
    [Key]
    [AutoIncrement]
    public virtual TKey Id { get; set; } = default!;

    /// <summary>创建时间（UTC）。</summary>
    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>最后修改时间（UTC）。</summary>
    [Column("updated_at")]
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>是否已软删除。</summary>
    [Column("is_deleted")]
    public bool IsDeleted { get; set; }
}
