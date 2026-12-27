namespace ProMax.Dapper.Sharding;

/// <summary>分片路由：由分片键值解析出数据源与物理表。</summary>
public interface IShardingRouter
{
    /// <summary>按分片键路由。</summary>
    /// <param name="logicalTable">逻辑表名。</param>
    /// <param name="shardingValue">分片键值。</param>
    /// <returns>分片位置；未配置规则返回 null。</returns>
    ShardLocation? Route(string logicalTable, object? shardingValue);

    /// <summary>按实体路由（从 [ShardingKey] 提取值）。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <param name="entity">实体实例。</param>
    /// <returns>分片位置；未配置规则返回 null。</returns>
    ShardLocation? Route<T>(T entity) where T : class;
}
