namespace ProMax.Dapper.Sharding;

/// <summary>
/// 单个实体的分片规则：逻辑表、分片键、分片数、数据源数、策略。
/// </summary>
/// <param name="LogicalTable">逻辑表名（实体 [Table] 或约定名）。</param>
/// <param name="ShardingMember">分片键属性名。</param>
/// <param name="ShardCount">分片数（表数量），至少 1。</param>
/// <param name="DataSourceCount">数据源数量，至少 1；为 1 时只分表不分库。</param>
/// <param name="Strategy">路由策略。</param>
/// <param name="TableSuffixFormat">物理表后缀格式，默认 _0.._N-1；可设为 _yyyyMM 等自定义。</param>
/// <param name="RangeSize">范围策略下每片容量（分片键数值 / RangeSize 得分片号），默认 1。</param>
public sealed record ShardingRule(
    string LogicalTable,
    string ShardingMember,
    int ShardCount = 1,
    int DataSourceCount = 1,
    ShardingStrategy Strategy = ShardingStrategy.Modulo,
    string TableSuffixFormat = "",
    long RangeSize = 1)
{
    /// <summary>规范化后的分片数（至少 1）。</summary>
    public int EffectiveShardCount => Math.Max(1, ShardCount);

    /// <summary>规范化后的数据源数（至少 1）。</summary>
    public int EffectiveDataSourceCount => Math.Max(1, DataSourceCount);
}
