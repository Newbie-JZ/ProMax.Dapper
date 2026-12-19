using System.Diagnostics;

namespace Dapper.ProMax.Observability;

/// <summary>
/// 无依赖的默认慢查询输出：写入 <see cref="Trace"/>（调试监听器可捕获）。
/// 需要结构化日志时由 Dapper.ProMax.Serilog Provider 覆盖为 Serilog 实现。
/// </summary>
public sealed class TraceSlowQuerySink : ISlowQuerySink
{
    /// <inheritdoc />
    public void Record(string sql, TimeSpan elapsed, Exception? error, SlowQueryOptions options) =>
        Trace.TraceWarning(
            $"{options.EventName} Sql={sql} ElapsedMs={Math.Round(elapsed.TotalMilliseconds, 2)} Error={error?.Message}");
}
