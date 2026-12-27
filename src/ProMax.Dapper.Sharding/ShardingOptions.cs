namespace ProMax.Dapper.Sharding;

/// <summary>分库分表全局配置：按逻辑表名索引的分片规则。</summary>
public sealed class ShardingOptions
{
    private readonly Dictionary<string, ShardingRule> _rules = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>注册或替换分片规则。</summary>
    /// <param name="rule">分片规则。</param>
    public void AddRule(ShardingRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentException.ThrowIfNullOrWhiteSpace(rule.LogicalTable);
        _rules[rule.LogicalTable] = rule;
    }

    /// <summary>按逻辑表名取规则；未配置返回 null。</summary>
    /// <param name="logicalTable">逻辑表名。</param>
    /// <returns>规则或 null。</returns>
    public ShardingRule? Find(string logicalTable) =>
        _rules.TryGetValue(logicalTable, out var rule) ? rule : null;

    /// <summary>是否已配置任何规则。</summary>
    public bool HasRules => _rules.Count > 0;
}
