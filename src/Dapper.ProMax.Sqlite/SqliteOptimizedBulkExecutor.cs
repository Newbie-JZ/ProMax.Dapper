using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Bulk;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.Sqlite;

/// <summary>
/// SQLite 批量执行器：通用逻辑由 <see cref="BulkExecutorBase"/> 提供。
/// SQLite 无 COPY/LOAD DATA 快速路径；Upsert 走方言的 ON CONFLICT DO UPDATE，分批受 999 参数上限约束。
/// </summary>
public sealed class SqliteOptimizedBulkExecutor : BulkExecutorBase
{
    /// <summary>创建 SQLite 批量执行器。</summary>
    /// <param name="session">当前会话。</param>
    /// <param name="metadataProvider">元数据提供者。</param>
    /// <param name="dialect">方言。</param>
    /// <param name="defaults">批量默认参数。</param>
    public SqliteOptimizedBulkExecutor(
        IDbSession session,
        IEntityMetadataProvider metadataProvider,
        IDbDialect dialect,
        BulkDefaultsOptions defaults)
        : base(session, metadataProvider, dialect, defaults)
    {
    }
}
