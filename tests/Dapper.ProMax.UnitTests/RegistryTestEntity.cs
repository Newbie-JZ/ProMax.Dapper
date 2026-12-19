using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.UnitTests;

/// <summary>映射注册中心测试用实体。</summary>
[Table("registry_test_entity")]
internal sealed class RegistryTestEntity
{
    [Key]
    public long Id { get; set; }
}
