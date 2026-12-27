namespace ProMax.Dapper.Observability;

/// <summary>SQL 运行时统计聚合：按 SQL 模板累计次数、耗时与错误，供诊断高频/热点 SQL。</summary>
public interface ISqlStatistics
{
    /// <summary>记录一次执行。</summary>
    /// <param name="sql">参数化 SQL 文本（作为模板 key）。</param>
    /// <param name="elapsed">执行耗时。</param>
    /// <param name="failed">是否失败。</param>
    void Record(string sql, TimeSpan elapsed, bool failed);

    /// <summary>读取当前快照。</summary>
    /// <returns>按 SQL 模板索引的统计快照。</returns>
    IReadOnlyDictionary<string, SqlStatSnapshot> Snapshot();
}

/// <summary>单条 SQL 模板的统计快照。</summary>
/// <param name="Count">执行次数。</param>
/// <param name="TotalMs">累计耗时（毫秒）。</param>
/// <param name="MaxMs">单次最大耗时（毫秒）。</param>
/// <param name="Errors">失败次数。</param>
public sealed record SqlStatSnapshot(long Count, double TotalMs, double MaxMs, long Errors)
{
    /// <summary>平均耗时（毫秒）。</summary>
    public double AvgMs => Count == 0 ? 0 : TotalMs / Count;
}
