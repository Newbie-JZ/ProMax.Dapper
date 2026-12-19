namespace Dapper.ProMax.Mapping;

/// <summary>标注列的写入策略（INSERT/UPDATE 时是否忽略 null/默认值）。</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class WritePolicyAttribute : Attribute
{
    /// <summary>创建写入策略注解。</summary>
    /// <param name="policy">写入策略。</param>
    public WritePolicyAttribute(WritePolicy policy) => Policy = policy;

    /// <summary>写入策略。</summary>
    public WritePolicy Policy { get; }
}
