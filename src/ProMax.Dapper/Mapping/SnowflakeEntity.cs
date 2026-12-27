namespace ProMax.Dapper.Mapping;

/// <summary>
/// 雪花主键实体基类：long 主键由应用侧 <see cref="Ids.ISnowflakeIdGenerator"/> 赋值（非自增），
/// 含审计字段与软删除。与 <see cref="AutoIncrementEntity"/> 并列，避免主键注解冲突。
/// </summary>
public abstract class SnowflakeEntity : IAuditableEntity
{
    /// <summary>雪花主键（业务赋值）。</summary>
    [ExplicitKey]
    public long Id { get; set; }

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
