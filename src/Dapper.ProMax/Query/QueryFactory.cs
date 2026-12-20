using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.Query;

/// <summary>
/// 链式查询工厂实现：按实体类型创建查询构造器，元数据由 <see cref="IEntityMetadataProvider"/> 统一提供。
/// </summary>
internal sealed class QueryFactory : IQueryFactory
{
    private readonly IDbSession _session;
    private readonly IEntityMetadataProvider _metadataProvider;
    private readonly IMappingRegistry _registry;
    private readonly IDbDialect _dialect;

    /// <summary>创建工厂。</summary>
    /// <param name="session">数据会话。</param>
    /// <param name="metadataProvider">元数据提供者。</param>
    /// <param name="registry">映射注册中心。</param>
    /// <param name="dialect">方言。</param>
    public QueryFactory(
        IDbSession session,
        IEntityMetadataProvider metadataProvider,
        IMappingRegistry registry,
        IDbDialect dialect)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _metadataProvider = metadataProvider ?? throw new ArgumentNullException(nameof(metadataProvider));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _dialect = dialect ?? throw new ArgumentNullException(nameof(dialect));
    }

    /// <inheritdoc />
    public IQuery<T> Query<T>() where T : class
        => new Query<T>(_session, _metadataProvider, _registry, _dialect, false);

    /// <inheritdoc />
    public IQuery<T> QueryIgnoringSoftDelete<T>() where T : class
        => new Query<T>(_session, _metadataProvider, _registry, _dialect, true);
}
