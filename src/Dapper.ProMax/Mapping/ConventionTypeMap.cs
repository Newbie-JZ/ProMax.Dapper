using System.Reflection;
using Dapper;

namespace Dapper.ProMax.Mapping;

/// <summary>
/// Dapper ITypeMap：GetMember 走元数据反查，读写共用一份列名映射。
/// </summary>
public sealed class ConventionTypeMap : SqlMapper.ITypeMap
{
    private readonly EntityMetadata _metadata;

    /// <summary>创建类型映射。</summary>
    /// <param name="metadata">实体元数据。</param>
    public ConventionTypeMap(EntityMetadata metadata) => _metadata = metadata;

    /// <inheritdoc />
    public ConstructorInfo? FindConstructor(string[] names, Type[] types) => null;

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
