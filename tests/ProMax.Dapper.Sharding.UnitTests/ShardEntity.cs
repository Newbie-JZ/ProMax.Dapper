using ProMax.Dapper.Mapping;

namespace ProMax.Dapper.Sharding.UnitTests;

/// <summary>分片路由验证用实体。</summary>
[Table("t_order")]
internal sealed class ShardEntity
{
    [ProMax.Dapper.Mapping.Key]
    public long Id { get; set; }

    [ShardingKey]
    public long UserId { get; set; }
}
