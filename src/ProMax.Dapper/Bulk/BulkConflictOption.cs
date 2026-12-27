namespace ProMax.Dapper.Bulk;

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
