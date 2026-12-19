namespace Dapper.ProMax.Mapping;

/// <summary>显式主键标记（非自增，值由业务赋值）。</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class ExplicitKeyAttribute : Attribute
{
}
