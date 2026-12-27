using System.Diagnostics;

namespace ProMax.Dapper.Observability;

/// <summary>
/// 无依赖的默认慢查询输出：写入 <see cref="Trace"/>（调试监听器可捕获）。
/// 需要结构化日志时由宿主注入自定义 ISlowQuerySink 实现。
/// </summary>
public sealed class TraceSlowQuerySink : ISlowQuerySink
{
    /// <inheritdoc />
    public void Record(string sql, TimeSpan elapsed, Exception? error, SlowQueryOptions options) =>
        Trace.TraceWarning(
            $"{options.EventName} Sql={sql} ElapsedMs={Math.Round(elapsed.TotalMilliseconds, 2)} Error={error?.Message}");
}
