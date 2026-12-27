using System.Diagnostics;

namespace ProMax.Dapper.Observability;

/// <summary>默认连接泄漏告警输出：写入 Trace 警告。</summary>
public sealed class TraceConnectionLeaseSink : IConnectionLeaseSink
{
    /// <inheritdoc />
    public void RecordLeak(double heldSeconds, string? leaseStackTrace) =>
        Trace.TraceWarning(
            "ProMax.Dapper 疑似连接泄漏：已持有 {0:F0} 秒未归还。借出堆栈：{1}",
            heldSeconds, leaseStackTrace ?? "(未采集)");
}
