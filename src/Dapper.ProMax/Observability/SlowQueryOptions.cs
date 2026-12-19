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

/// <summary>Serilog 慢查询输出实现。</summary>
public sealed class SerilogSlowQuerySink : ISlowQuerySink
{
    /// <inheritdoc />
    public void Record(string sql, TimeSpan elapsed, Exception? error, SlowQueryOptions options)
    {
        Log.Logger.Warning(
            "{EventName} Sql={Sql} ElapsedMs={ElapsedMs} Error={Error}",
            options.EventName,
            sql,
            Math.Round(elapsed.TotalMilliseconds, 2),
            error?.Message);
    }
}

/// <summary>
/// 慢查询运行时选项（阈值默认 200ms，D11）。
/// </summary>
public sealed class SlowQueryOptions
{
    /// <summary>是否启用，默认开启。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>阈值（毫秒），默认 200。</summary>
    public int ThresholdMs { get; set; } = 200;

    /// <summary>结构化日志事件名。</summary>
    public string EventName { get; set; } = "SlowQueryDetected";

    /// <summary>输出口；由 DI 覆盖为自定义实现。</summary>
    internal ISlowQuerySink Sink { get; set; } = new SerilogSlowQuerySink();

    internal void Log(string sql, TimeSpan elapsed, Exception? error) => Sink.Record(sql, elapsed, error, this);
}
