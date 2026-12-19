using Dapper;

namespace Dapper.ProMax.Mapping;

/// <summary>
/// 类型处理器注册中心：封装 Dapper.SqlMapper 的全局类型处理器注册。
/// </summary>
public static class TypeHandlerRegistry
{
    /// <summary>为类型注册 JSON 列处理器。</summary>
    /// <typeparam name="T">CLR 类型。</typeparam>
    public static void RegisterJson<T>() => SqlMapper.AddTypeHandler(new JsonTypeHandler<T>());

    /// <summary>按实体的 [JsonColumn] 注解自动注册所需类型处理器。</summary>
    /// <typeparam name="TEntity">实体类型。</typeparam>
    public static void RegisterFor<TEntity>()
    {
        foreach (var property in typeof(TEntity).GetProperties())
        {
            if (property.GetCustomAttributes(typeof(JsonColumnAttribute), inherit: true).Any())
            {
                RegisterJson(property.PropertyType);
            }
        }
    }

    private static void RegisterJson(Type type)
    {
        var handlerType = typeof(JsonTypeHandler<>).MakeGenericType(type);
        var handler = (SqlMapper.ITypeHandler)Activator.CreateInstance(handlerType)!;
        SqlMapper.AddTypeHandler(type, handler);
    }
}
