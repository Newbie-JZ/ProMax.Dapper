namespace Dapper.ProMax.Bulk;

/// <summary>
/// 批量选项：每次调用可覆盖注册默认值。
/// </summary>
/// <param name="BatchSize">单批行数，默认 500。</param>
/// <param name="Strategy">批量路径。</param>
/// <param name="Conflict">冲突策略。</param>
/// <param name="TimeoutSeconds">超时（秒）。</param>
/// <param name="UseStagingTable">是否强制走暂存表（Upsert/Update 自动开启）。</param>
public sealed record BulkOptions(
    int BatchSize = 500,
    BulkStrategy Strategy = BulkStrategy.MultiValueInsert,
    BulkConflictOption Conflict = BulkConflictOption.None,
    int TimeoutSeconds = 30,
    bool UseStagingTable = false);
