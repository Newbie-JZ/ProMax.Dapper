namespace ProMax.Dapper.Mapping;

/// <summary>标注属性以 JSON 文本存入单列（配合 <see cref="TypeHandlerRegistry"/> 注册）。</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class JsonColumnAttribute : Attribute
{
}
