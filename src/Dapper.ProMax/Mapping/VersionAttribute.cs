namespace Dapper.ProMax.Mapping;

/// <summary>
/// 乐观锁版本列：更新时以旧版本作为 WHERE 条件并自增，受影响行数为 0 表示并发冲突。
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class VersionAttribute : Attribute
{
}
