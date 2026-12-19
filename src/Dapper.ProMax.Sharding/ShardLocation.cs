namespace Dapper.ProMax.Sharding;

/// <summary>
/// 分片路由结果：目标数据源与物理表。
/// </summary>
/// <param name="DataSourceIndex">数据源索引（0..N-1）。</param>
/// <param name="PhysicalTable">解析后的物理表名。</param>
/// <param name="ShardIndex">分片索引（0..M-1）。</param>
public sealed record ShardLocation(int DataSourceIndex, string PhysicalTable, int ShardIndex);
