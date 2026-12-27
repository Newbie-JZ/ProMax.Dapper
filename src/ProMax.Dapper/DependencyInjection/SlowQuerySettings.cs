namespace ProMax.Dapper.DependencyInjection;

/// <summary>慢查询日志配置（DI 配置面；与 Observability 的运行时对象分离）。</summary>
public sealed class SlowQuerySettings
{
    /// <summary>是否启用慢查询日志，默认开启。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>阈值（毫秒），默认 200。</summary>
    public int ThresholdMs { get; set; } = 200;

    /// <summary>慢查询事件名（供自定义 Sink 使用）。</summary>
    public string EventName { get; set; } = "SlowQueryDetected";
}
