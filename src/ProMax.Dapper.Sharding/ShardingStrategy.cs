namespace ProMax.Dapper.Sharding;

/// <summary>分片路由策略。</summary>
public enum ShardingStrategy
{
    /// <summary>取模：shard = hash(key) % 分片数，分布均匀。</summary>
    Modulo,

    /// <summary>范围：按分片键落在配置的区间确定分片，便于按时间/区间归档。</summary>
    Range
}
