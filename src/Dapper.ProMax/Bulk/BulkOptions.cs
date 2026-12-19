namespace Dapper.ProMax.Bulk;

/// <summary>批量写入路径。</summary>
public enum BulkStrategy
{
    /// <summary>参数化多值 INSERT（中小批量，可回读自增 ID）。</summary>
    MultiValueInsert,

    /// <summary>MySqlBulkLoader / LOAD DATA LOCAL INFILE（大批量纯插入）。</summary>
    LoadData
}

/// <summary>批量冲突处理策略。</summary>
public enum BulkConflictOption
{
    /// <summary>不处理冲突（重复键报错）。</summary>
    None,

    /// <summary>ON DUPLICATE KEY UPDATE（幂等 Upsert）。</summary>
    Upsert,

    /// <summary>按主键更新指定列。</summary>
    Update,

    /// <summary>按主键删除。</summary>
    Delete
}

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
