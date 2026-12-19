using System.Collections.Concurrent;
using Dapper;

namespace Dapper.ProMax.Mapping;

/// <summary>
/// 映射注册中心的唯一实现：静态门面 <see cref="MappingRegistry"/> 与 DI 容器共享本实例。
/// </summary>
internal sealed class EntityMappingRegistry : IMappingRegistry
{
    private readonly ConcurrentDictionary<Type, bool> _registered = new();

    /// <inheritdoc />
    public IReadOnlyCollection<Type> RegisteredTypes => _registered.Keys.ToList();

    /// <inheritdoc />
    public void Register<T>(IEntityMetadataProvider provider)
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
        if (_registered.ContainsKey(type)) return;
        SqlMapper.SetTypeMap(type, new ConventionTypeMap(provider.Get<T>(), type));
        _registered[type] = true;
    }

    /// <inheritdoc />
    public void Reset()
    {
        // Dapper 的 SetTypeMap 是进程级全局状态，必须一并清理，否则跨测试类互相污染。
        foreach (var type in _registered.Keys)
        {
            SqlMapper.RemoveTypeMap(type);
        }
        _registered.Clear();
    }
}
