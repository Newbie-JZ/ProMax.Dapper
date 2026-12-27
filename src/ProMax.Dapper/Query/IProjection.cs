namespace ProMax.Dapper.Query;

/// <summary>
/// 链式查询契约 · 投影段：去重与终止方法。投影后不得再接过滤与排序。
/// </summary>
/// <typeparam name="TResult">投影结果类型。</typeparam>
public interface IProjection<TResult>
{
    /// <summary>去重。</summary>
    /// <returns>投影构造器。</returns>
    IProjection<TResult> Distinct();

    /// <summary>物化全部投影结果。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>结果列表。</returns>
    Task<List<TResult>> ToListAsync(CancellationToken ct = default);

    /// <summary>取首行投影结果或默认值。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>投影结果或默认值。</returns>
    Task<TResult?> FirstAsync(CancellationToken ct = default);
}
