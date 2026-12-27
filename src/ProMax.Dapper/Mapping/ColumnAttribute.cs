namespace ProMax.Dapper.Mapping;

/// <summary>指定属性对应的列名。</summary>
/// <param name="name">列名。</param>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class ColumnAttribute(string name) : Attribute
{
    /// <summary>列名。</summary>
    public string Name { get; } = name;
}
