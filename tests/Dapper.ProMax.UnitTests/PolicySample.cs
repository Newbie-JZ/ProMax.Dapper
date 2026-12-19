using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.UnitTests;

/// <summary>字段策略测试样本。</summary>
[Table("policy_sample")]
internal sealed class PolicySample
{
    [Key]
    public long Id { get; set; }

    public string Name { get; set; } = string.Empty;

    [WritePolicy(WritePolicy.IgnoreNull)]
    public string? Optional { get; set; }

    [WritePolicy(WritePolicy.IgnoreDefault)]
    public int Count { get; set; }
}
