using Dapper;
using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.Crud;

/// <summary>
/// object 主键便捷仓储。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
public sealed class Repository<T> : Repository<T, object>, IRepository<T> where T : class
{
    /// <summary>创建仓储。</summary>
    /// <param name="session">当前会话。</param>
    /// <param name="metadataProvider">元数据提供者。</param>
    /// <param name="dialect">数据库方言；为空用 MySQL。</param>
    /// <param name="policy">查询策略；为空不过滤。</param>
    public Repository(
        IDbSession session,
        IEntityMetadataProvider metadataProvider,
        IDbDialect? dialect = null,
        EntityQueryPolicy? policy = null)
        : base(session, metadataProvider, dialect, policy)
    {
    }
}
