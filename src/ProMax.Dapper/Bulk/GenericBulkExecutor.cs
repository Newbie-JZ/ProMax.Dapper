using ProMax.Dapper.Abstractions;
using ProMax.Dapper.DependencyInjection;
using ProMax.Dapper.Dialects;
using ProMax.Dapper.Mapping;

namespace ProMax.Dapper.Bulk;

/// <summary>
/// 方言无关的通用批量执行器（主库默认）：全部通用逻辑由 <see cref="BulkExecutorBase"/> 提供。
/// 数据库专项优化（LOAD DATA / 暂存表合并）由对应 Provider 覆盖注册。
/// </summary>
public sealed class GenericBulkExecutor : BulkExecutorBase
{
    /// <summary>创建通用批量执行器。</summary>
    /// <param name="session">当前会话。</param>
    /// <param name="metadataProvider">元数据提供者。</param>
    /// <param name="dialect">方言。</param>
    /// <param name="defaults">批量默认参数。</param>
    public GenericBulkExecutor(
        IDbSession session,
        IEntityMetadataProvider metadataProvider,
        IDbDialect dialect,
        BulkDefaultsOptions defaults)
        : base(session, metadataProvider, dialect, defaults)
    {
    }
}
