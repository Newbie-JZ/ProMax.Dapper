namespace Dapper.ProMax.Mapping;

/// <summary>指定实体对应的表名。</summary>
/// <param name="name">表名。</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class TableAttribute(string name) : Attribute
{
    /// <summary>表名。</summary>
    public string Name { get; } = name;
}

/// <summary>指定属性对应的列名。</summary>
/// <param name="name">列名。</param>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class ColumnAttribute(string name) : Attribute
{
    /// <summary>列名。</summary>
    public string Name { get; } = name;
}

/// <summary>主键标记；默认同时是自增列。</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class KeyAttribute : Attribute
{
    /// <summary>是否为自增主键，默认 true。</summary>
    public bool IsIdentity { get; init; } = true;
}

/// <summary>显式主键标记（非自增，值由业务赋值）。</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class ExplicitKeyAttribute : Attribute
{
}

/// <summary>计算列标记：读写共用元数据时自动排除出写列清单。</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class ComputedAttribute : Attribute
{
}
