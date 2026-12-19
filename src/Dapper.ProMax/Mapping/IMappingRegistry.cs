namespace Dapper.ProMax.Mapping;

/// <summary>
/// 实体类型映射注册中心契约。进程内唯一实例，静态门面与 DI 容器共享同一对象，避免双轨状态。
/// </summary>
public interface IMappingRegistry
{
    /// <summary>已注册类型集合。</summary>
    IReadOnlyCollection<Type> RegisteredTypes { get; }

    /// <summary>注册实体类型映射（重复注册幂等）。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <param name="provider">元数据提供者。</param>
    void Register<T>(IEntityMetadataProvider provider);

    /// <summary>清空注册记录并移除 Dapper 全局类型映射（仅测试用）。</summary>
    void Reset();
}
