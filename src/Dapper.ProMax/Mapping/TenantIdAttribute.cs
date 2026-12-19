namespace Dapper.ProMax.Mapping;

/// <summary>多租户标识列：查询与写入自动按当前租户过滤/填充。</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class TenantIdAttribute : Attribute
{
}
