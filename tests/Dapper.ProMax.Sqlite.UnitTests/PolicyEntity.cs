using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.Sqlite.UnitTests;

/// <summary>横切能力验证实体：逻辑删除 + 乐观锁 + 租户 + 字段策略。</summary>
[Table("policy_item")]
internal sealed class PolicyEntity
{
    public PolicyEntity()
    {
    }

    [Dapper.ProMax.Mapping.Key]
    public long Id { get; set; }

    public string Name { get; set; } = string.Empty;

    [SoftDelete]
    public bool IsDeleted { get; set; }

    [Version]
    public long Version { get; set; }

    [TenantId]
    public long TenantId { get; set; }

    [WritePolicy(WritePolicy.IgnoreNull)]
    public string? Nickname { get; set; }
}
