namespace ProMax.Dapper.Mapping;

/// <summary>计算列标记：读写共用元数据时自动排除出写列清单。</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class ComputedAttribute : Attribute
{
}
