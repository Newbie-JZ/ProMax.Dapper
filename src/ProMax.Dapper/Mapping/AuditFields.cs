namespace ProMax.Dapper.Mapping;

/// <summary>
/// 审计字段自动填充：插入填 CreatedAt/UpdatedAt，更新只填 UpdatedAt。
/// </summary>
public static class AuditFields
{
    /// <summary>插入前填充创建与修改时间。</summary>
    /// <param name="entity">实体。</param>
    /// <param name="now">当前时间；为空取 UTC now。</param>
    public static void OnInsert(object entity, DateTimeOffset? now = null)
    {
        if (entity is not IAuditableEntity auditable) return;
        var timestamp = now ?? DateTimeOffset.UtcNow;
        if (auditable.CreatedAt == default) auditable.CreatedAt = timestamp;
        auditable.UpdatedAt = timestamp;
    }

    /// <summary>更新前填充修改时间。</summary>
    /// <param name="entity">实体。</param>
    /// <param name="now">当前时间；为空取 UTC now。</param>
    public static void OnUpdate(object entity, DateTimeOffset? now = null)
    {
        if (entity is not IAuditableEntity auditable) return;
        auditable.UpdatedAt = now ?? DateTimeOffset.UtcNow;
    }
}
