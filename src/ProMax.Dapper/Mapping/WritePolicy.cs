namespace ProMax.Dapper.Mapping;

/// <summary>写入字段策略：控制 null / 默认值是否参与 INSERT/UPDATE。</summary>
public enum WritePolicy
{
    /// <summary>总是写入（默认）。</summary>
    Always,

    /// <summary>值为 null 时忽略该列。</summary>
    IgnoreNull,

    /// <summary>值为 null 或 CLR 默认值（0/false）时忽略该列。</summary>
    IgnoreDefault
}
