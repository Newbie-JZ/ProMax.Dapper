using System.Globalization;
using System.Reflection;
using Microsoft.Extensions.Options;

namespace Dapper.ProMax.Sharding;

/// <summary>
/// 分片路由实现：取模用稳定哈希，范围用「分片键值 / 每片容量」。
/// 物理表名 = 逻辑表名 + 后缀（默认 _N，可用 TableSuffixFormat 自定义）。
/// </summary>
public sealed class ShardingRouter : IShardingRouter
{
    private readonly IOptions<ShardingOptions> _options;

    /// <summary>创建路由器。</summary>
    /// <param name="options">分片配置。</param>
    public ShardingRouter(IOptions<ShardingOptions> options) => _options = options;

    /// <inheritdoc />
    public ShardLocation? Route(string logicalTable, object? shardingValue)
    {
        var rule = _options.Value.Find(logicalTable);
        if (rule is null) return null;

        var shardIndex = rule.Strategy == ShardingStrategy.Modulo
            ? ShardHash.ToShard(shardingValue, rule.EffectiveShardCount)
            : RangeShard(shardingValue, rule);

        var dataSourceIndex = shardIndex % rule.EffectiveDataSourceCount;
        var physicalTable = rule.LogicalTable + FormatSuffix(rule, shardIndex);
        return new ShardLocation(dataSourceIndex, physicalTable, shardIndex);
    }

    /// <inheritdoc />
    public ShardLocation? Route<T>(T entity) where T : class
    {
        ArgumentNullException.ThrowIfNull(entity);
        // 用逻辑表名查找规则（取实体 [Table] 或约定名），再由规则的分片键成员提取值。
        var tableName = Dapper.ProMax.Mapping.ReflectionMetadataProvider.ToSnakeCase(typeof(T).Name);
        var tableAttr = typeof(T).GetCustomAttribute<Dapper.ProMax.Mapping.TableAttribute>(inherit: true);
        if (tableAttr is not null) tableName = tableAttr.Name;

        var rule = _options.Value.Find(tableName);
        if (rule is null) return null;

        var property = typeof(T).GetProperty(rule.ShardingMember, BindingFlags.Instance | BindingFlags.Public)
            ?? throw new InvalidOperationException(
                $"实体 {typeof(T).Name} 无分片键属性：{rule.ShardingMember}");
        return Route(tableName, property.GetValue(entity));
    }

    private static int RangeShard(object? value, ShardingRule rule)
    {
        var size = Math.Max(1, rule.RangeSize);
        if (value is null) return 0;
        long numeric;
        try
        {
            numeric = Convert.ToInt64(value, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
        {
            // 非数值键在范围策略下退化为稳定哈希。
            return ShardHash.ToShard(value, rule.EffectiveShardCount);
        }
        var shard = numeric / size;
        return (int)Math.Clamp(shard, 0, rule.EffectiveShardCount - 1);
    }

    private static string FormatSuffix(ShardingRule rule, int shardIndex) =>
        string.IsNullOrWhiteSpace(rule.TableSuffixFormat)
            ? "_" + shardIndex.ToString(CultureInfo.InvariantCulture)
            : shardIndex.ToString(rule.TableSuffixFormat, CultureInfo.InvariantCulture);
}
