using Dapper;
using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Dialects;
using ProMax.Dapper.Mapping;

namespace ProMax.Dapper.Crud;

/// <summary>
/// object 主键便捷仓储。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
public sealed class Repository<T> : Repository<T, object>, IRepository<T> where T : class
{
    /// <summary>创建仓储。</summary>
    /// <param name="session">当前会话。</param>
    /// <param name="metadataProvider">元数据提供者。</param>
    /// <param name="dialect">数据库方言；为空用默认方言。</param>
    /// <param name="policy">查询策略；为空不过滤。</param>
    /// <param name="registry">映射注册中心；为空用进程内共享实例。</param>
    public Repository(
        IDbSession session,
        IEntityMetadataProvider metadataProvider,
        IDbDialect? dialect = null,
        EntityQueryPolicy? policy = null,
        IMappingRegistry? registry = null)
        : base(session, metadataProvider, dialect, policy, registry)
    {
    }
}
