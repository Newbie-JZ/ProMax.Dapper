namespace ProMax.Dapper.Mapping;

/// <summary>
/// 启动时集中注册 Dapper 类型映射并校验元数据（避免全局映射冲突）。
/// 静态门面：内部委托给与 DI 容器共享的唯一实例 <see cref="Ambient"/>，兼容旧 API 且不产生双轨状态。
/// </summary>
public static class MappingRegistry
{
    /// <summary>DI 容器与静态门面共享的唯一注册中心实例。</summary>
    internal static EntityMappingRegistry Ambient { get; } = new();

    /// <summary>已注册类型集合。</summary>
    public static IReadOnlyCollection<Type> RegisteredTypes => Ambient.RegisteredTypes;

    /// <summary>
    /// 注册实体类型映射（重复注册幂等）。
    /// </summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <param name="provider">元数据提供者。</param>
    public static void Register<T>(IEntityMetadataProvider provider) => Ambient.Register<T>(provider);

    /// <summary>
    /// 清空注册记录并移除 Dapper 全局类型映射（仅测试用）。
    /// 注意：Dapper 的 SetTypeMap 为进程级全局状态，必须一并清理，否则跨测试类互相污染。
    /// </summary>
    internal static void Reset() => Ambient.Reset();
}
