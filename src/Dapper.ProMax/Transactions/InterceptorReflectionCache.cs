using System.Collections.Concurrent;
using System.Reflection;
using Dapper.ProMax.Caching;

namespace Dapper.ProMax.Transactions;

/// <summary>
/// 拦截器反射缓存：按接口方法 + 目标类型缓存特性查找结果，避免每次代理调用重复反射。
/// </summary>
internal static class InterceptorReflectionCache
{
    private static readonly ConcurrentDictionary<(MethodInfo, Type), TransactionalAttribute?> Transactions = new();
    private static readonly ConcurrentDictionary<(MethodInfo, Type), CacheableAttribute?> Cacheables = new();

    /// <summary>查找事务特性（接口方法优先，再查目标实现）。</summary>
    /// <param name="method">接口方法。</param>
    /// <param name="targetType">目标类型。</param>
    /// <returns>特性或 null。</returns>
    public static TransactionalAttribute? Transaction(MethodInfo method, Type targetType) =>
        Transactions.GetOrAdd((method, targetType),
            static key => FindAttribute<TransactionalAttribute>(key.Item1, key.Item2));

    /// <summary>查找缓存特性（接口方法优先，再查目标实现）。</summary>
    /// <param name="method">接口方法。</param>
    /// <param name="targetType">目标类型。</param>
    /// <returns>特性或 null。</returns>
    public static CacheableAttribute? Cacheable(MethodInfo method, Type targetType) =>
        Cacheables.GetOrAdd((method, targetType),
            static key => FindAttribute<CacheableAttribute>(key.Item1, key.Item2));

    private static TAttribute? FindAttribute<TAttribute>(MethodInfo method, Type targetType)
        where TAttribute : Attribute
    {
        var attribute = method.GetCustomAttribute<TAttribute>(inherit: true);
        if (attribute is not null) return attribute;
        foreach (var candidate in targetType.GetMethods(BindingFlags.Instance | BindingFlags.Public))
        {
            if (candidate.Name != method.Name) continue;
            attribute = candidate.GetCustomAttribute<TAttribute>(inherit: true);
            if (attribute is not null) return attribute;
        }
        return null;
    }
}
