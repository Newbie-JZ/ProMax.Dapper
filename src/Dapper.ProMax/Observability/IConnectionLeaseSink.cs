namespace Dapper.ProMax.Observability;

/// <summary>连接泄漏告警输出口；宿主可替换为结构化日志/APM。</summary>
public interface IConnectionLeaseSink
{
    /// <summary>记录一条疑似泄漏告警。</summary>
    /// <param name="heldSeconds">已持有秒数。</param>
    /// <param name="leaseStackTrace">借出时堆栈；未采集时为空。</param>
    void RecordLeak(double heldSeconds, string? leaseStackTrace);
}
