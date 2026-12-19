using System.Collections.Concurrent;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Dapper.ProMax.Mapping;

/// <summary>
/// 反射 + ConcurrentDictionary 缓存的元数据提供者（Source Generator 延期 P2）。
/// </summary>
public sealed partial class ReflectionMetadataProvider : IEntityMetadataProvider
{
    private static readonly Regex CamelBoundary = new(
        "(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])",
        RegexOptions.Compiled);

    private readonly ConcurrentDictionary<Type, EntityMetadata> _cache = new();

    /// <inheritdoc />
    public EntityMetadata Get<T>() => Get(typeof(T));

    /// <summary>按类型获取元数据（缓存命中后零反射）。</summary>
    /// <param name="type">实体类型。</param>
    /// <returns>元数据。</returns>
    public EntityMetadata Get(Type type) => _cache.GetOrAdd(type, Build);

    /// <summary>启动时校验实体必须有主键（无主键在注册阶段报错而非运行期）。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    public void Validate<T>()
    {
        var metadata = Get<T>();
        if (metadata.PrimaryKey is null)
        {
            throw new InvalidOperationException($"实体 {typeof(T).Name} 缺少主键：请标记 [Key] 或 [ExplicitKey]。");
        }
    }

    /// <summary>把 PascalCase 属性名转为 snake_case 列名。</summary>
    /// <param name="name">原始名称。</param>
    /// <returns>snake_case 名称。</returns>
    public static string ToSnakeCase(string name) => CamelBoundary.Replace(name, "_").ToLowerInvariant();

    private static EntityMetadata Build(Type type)
    {
        var table = type.GetCustomAttribute<TableAttribute>(inherit: true)?.Name
                    ?? ToSnakeCase(type.Name);

        var columns = new List<ColumnMetadata>();
        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (!property.CanRead || property.GetIndexParameters().Length > 0) continue;
            var columnName = property.GetCustomAttribute<ColumnAttribute>(inherit: true)?.Name
                             ?? ToSnakeCase(property.Name);
            var key = property.GetCustomAttribute<KeyAttribute>(inherit: true);
            var explicitKey = property.GetCustomAttribute<ExplicitKeyAttribute>(inherit: true);
            var autoIncrement = property.GetCustomAttribute<AutoIncrementAttribute>(inherit: true);
            var isKey = key is not null || explicitKey is not null || autoIncrement is not null;
            // [AutoIncrement] 显式标记自增；否则沿用 [Key(IsIdentity=true)] 语义；[ExplicitKey] 永非自增。
            var isIdentity = autoIncrement is not null || (key?.IsIdentity ?? false);
            columns.Add(new ColumnMetadata(
                property,
                columnName,
                isKey,
                isIdentity,
                property.GetCustomAttribute<ComputedAttribute>(inherit: true) is not null,
                property.GetCustomAttribute<VersionAttribute>(inherit: true) is not null,
                property.GetCustomAttribute<TenantIdAttribute>(inherit: true) is not null,
                property.GetCustomAttribute<SoftDeleteAttribute>(inherit: true) is not null,
                property.GetCustomAttribute<WritePolicyAttribute>(inherit: true)?.Policy ?? WritePolicy.Always));
        }
        return new EntityMetadata(table, columns);
    }
}
