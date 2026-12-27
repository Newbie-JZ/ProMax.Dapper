using System.Reflection;
using Dapper;

namespace ProMax.Dapper.Mapping;

/// <summary>
/// Dapper ITypeMap：GetMember 走元数据反查，读写共用一份列名映射。
/// </summary>
public sealed class ConventionTypeMap : SqlMapper.ITypeMap
{
    private readonly EntityMetadata _metadata;
    private readonly Type _clrType;

    /// <summary>创建类型映射。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="clrType">实体 CLR 类型。</param>
    public ConventionTypeMap(EntityMetadata metadata, Type clrType)
    {
        _metadata = metadata;
        _clrType = clrType;
    }

    /// <inheritdoc />
    /// <remarks>返回无参构造，避免 Dapper 要求列名签名匹配的构造器。</remarks>
    public ConstructorInfo? FindConstructor(string[] names, Type[] types) =>
        _clrType.GetConstructor(Type.EmptyTypes);

    /// <inheritdoc />
    public ConstructorInfo? FindExplicitConstructor() => null;

    /// <inheritdoc />
    public SqlMapper.IMemberMap? GetConstructorParameter(ConstructorInfo constructor, string columnName) => null;

    /// <inheritdoc />
    public SqlMapper.IMemberMap? GetMember(string columnName)
    {
        var column = _metadata.FindByColumnName(columnName);
        return column is null ? null : new MemberMap(column);
    }

    private sealed class MemberMap : SqlMapper.IMemberMap
    {
        private readonly ColumnMetadata _column;

        public MemberMap(ColumnMetadata column) => _column = column;

        public string ColumnName => _column.ColumnName;

        public Type MemberType => _column.ClrType;

        public PropertyInfo? Property => _column.Property;

        public FieldInfo? Field => null;

        public ParameterInfo? Parameter => null;
    }
}
