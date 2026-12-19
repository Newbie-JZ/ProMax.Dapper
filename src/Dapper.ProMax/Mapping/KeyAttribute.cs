namespace Dapper.ProMax.Mapping;

/// <summary>主键标记；默认同时是自增列。</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class KeyAttribute : Attribute
{
    /// <summary>是否为自增主键，默认 true。</summary>
    public bool IsIdentity { get; init; } = true;
}
