using System.Collections.Concurrent;
using Dapper;

namespace Dapper.ProMax.Mapping;

/// <summary>
/// 启动时集中注册 Dapper 类型映射并校验元数据（避免全局映射冲突）。
/// </summary>
public static class MappingRegistry
{
    private static readonly ConcurrentDictionary<Type, bool> Registered = new();

    /// <summary>已注册类型集合。</summary>
    public static IReadOnlyCollection<Type> RegisteredTypes => Registered.Keys.ToList();

    /// <summary>
    /// 注册实体类型映射（重复注册幂等）。
    /// </summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <param name="provider">元数据提供者。</param>
    public static void Register<T>(IEntityMetadataProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        var type = typeof(T);
        if (provider is ReflectionMetadataProvider reflectionProvider)
        {
            reflectionProvider.Validate<T>();
        }
        else if (provider.Get<T>().PrimaryKey is null)
        {
            throw new InvalidOperationException($"实体 {typeof(T).Name} 缺少主键：请标记 [Key] 或 [ExplicitKey]。");
        }
        if (Registered.ContainsKey(type)) return;
        SqlMapper.SetTypeMap(type, new ConventionTypeMap(provider.Get<T>(), type));
        Registered[type] = true;
    }

    /// <summary>
    /// 清空注册记录并移除 Dapper 全局类型映射（仅测试用）。
    /// 注意：Dapper 的 SetTypeMap 为进程级全局状态，必须一并清理，否则跨测试类互相污染。
    /// </summary>
    internal static void Reset()
    {
        foreach (var type in Registered.Keys)
        {
            SqlMapper.RemoveTypeMap(type);
        }
        Registered.Clear();
    }
}
