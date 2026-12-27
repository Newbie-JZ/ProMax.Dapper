namespace ProMax.Dapper.Mapping;

/// <summary>
/// 逻辑删除标记列：查询自动过滤已删除行，Delete 转为 UPDATE 标记删除。
/// 与通用实体基类中的 IsDeleted 字段配合。
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class SoftDeleteAttribute : Attribute
{
    /// <summary>未删除时的列值，默认 false（bool 列）。</summary>
    public object? NotDeletedValue { get; init; } = false;

    /// <summary>已删除时的列值，默认 true。</summary>
    public object? DeletedValue { get; init; } = true;
}
