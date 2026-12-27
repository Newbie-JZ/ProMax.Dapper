namespace ProMax.Dapper.Mapping;

/// <summary>
/// 显式自增主键注解：标记该属性由数据库自动生成（自增列）。
/// <para>与 <see cref="KeyAttribute"/> 配合时语义更明确；单独标记也可让元数据识别为自增主键。
/// 优先级高于 <see cref="KeyAttribute.IsIdentity"/>。</para>
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class AutoIncrementAttribute : Attribute
{
}
