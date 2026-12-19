using Serilog;

namespace Dapper.ProMax.Observability;

/// <summary>
/// 慢查询观测输出口（默认 Serilog 结构化日志）。
/// </summary>
public interface ISlowQuerySink
{
    /// <summary>记录一次慢查询。</summary>
    /// <param name="sql">SQL 文本。</param>
    /// <param name="elapsed">耗时。</param>
    /// <param name="error">异常；成功时为空。</param>
    /// <param name="options">慢查询选项。</param>
    void Record(string sql, TimeSpan elapsed, Exception? error, SlowQueryOptions options);
}
