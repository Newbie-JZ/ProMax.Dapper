namespace ProMax.Dapper.Query;

/// <summary>
/// 偏移分页规格：从 1 起的页码与每页行数。
/// </summary>
/// <param name="Page">页码，从 1 起。</param>
/// <param name="PageSize">每页行数。</param>
public sealed record PageSpec(int Page = 1, int PageSize = 20)
{
    /// <summary>跳过的行数。</summary>
    public int Offset => (Math.Max(1, Page) - 1) * Math.Max(1, PageSize);

    /// <summary>每页行数（至少 1）。</summary>
    public int Take => Math.Max(1, PageSize);
}
