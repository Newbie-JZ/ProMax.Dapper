namespace ProMax.Dapper.Observability;

/// <summary>
/// 连接泄漏检测配置：跟踪"借出未归还"的会话，超时记录告警（含借出堆栈）。
/// <para>默认关闭；告警只记录不强制回收，避免破坏进行中的事务。</para>
/// </summary>
public sealed class LeakDetectionOptions
{
    /// <summary>是否启用，默认关闭（零开销）。</summary>
    public bool Enabled { get; set; }

    /// <summary>借出超过该秒数未归还即视为疑似泄漏，默认 60。</summary>
    public int LeaseTimeoutSeconds { get; set; } = 60;

    /// <summary>是否记录借出时的调用堆栈，默认 true（定位泄漏点）。</summary>
    public bool CaptureStackTrace { get; set; } = true;
}
