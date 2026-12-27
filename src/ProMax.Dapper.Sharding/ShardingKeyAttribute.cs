namespace ProMax.Dapper.Sharding;

/// <summary>标记实体的分片键属性。</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class ShardingKeyAttribute : Attribute
{
}
