using ProMax.Dapper.Mapping;

namespace ProMax.Dapper.UnitTests;

/// <summary>映射注册中心测试用实体。</summary>
[Table("registry_test_entity")]
internal sealed class RegistryTestEntity
{
    [Key]
    public long Id { get; set; }
}
