namespace ProMax.Dapper.Query;

/// <summary>
/// 键集（游标）分页规格：基于索引列 seek，深分页保持 O(log N)，避免 OFFSET 的 O(N) 退化。
/// </summary>
/// <param name="OrderByMember">排序实体属性名（通常为索引列）。</param>
/// <param name="AfterValue">上一页最后一行的排序值；首页为 null。</param>
/// <param name="Take">本页行数。</param>
/// <param name="Descending">是否降序。</param>
public sealed record CursorPageSpec(
    string OrderByMember,
    object? AfterValue = null,
    int Take = 20,
    bool Descending = false)
{
    /// <summary>本页行数（至少 1）。</summary>
    public int EffectiveTake => Math.Max(1, Take);
}
