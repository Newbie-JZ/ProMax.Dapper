namespace Dapper.ProMax.Query;

/// <summary>
/// 分页结果：数据 + 总数（偏移分页）或游标信息（键集分页）。
/// </summary>
/// <typeparam name="T">元素类型。</typeparam>
/// <param name="Items">当前页数据。</param>
/// <param name="Total">总行数；键集分页可为 null。</param>
/// <param name="Page">页码；键集分页为 0。</param>
/// <param name="PageSize">每页行数。</param>
public sealed record PageResult<T>(
    IReadOnlyList<T> Items,
    long? Total,
    int Page,
    int PageSize);
