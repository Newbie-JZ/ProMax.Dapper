namespace Dapper.ProMax.Mapping;

/// <summary>指定实体对应的表名。</summary>
/// <param name="name">表名。</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class TableAttribute(string name) : Attribute
{
    /// <summary>表名。</summary>
    public string Name { get; } = name;
}
