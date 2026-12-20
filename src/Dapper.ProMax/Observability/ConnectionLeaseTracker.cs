using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Dapper.ProMax.Observability;

/// <summary>
/// 连接借出跟踪器：登记会话借出、归还注销，惰性扫描超时未归还者并告警。
/// <para>用 <see cref="ConditionalWeakTable{TKey,TValue}"/> 绑定会话生命周期，未归还会话被 GC 时自动清理，避免跟踪器自身泄漏。</para>
/// </summary>
public sealed class ConnectionLeaseTracker : IConnectionLeaseTracker
{
    private readonly LeakDetectionOptions _options;
    private readonly IConnectionLeaseSink _sink;
    private readonly Func<long> _timestamp;
    private readonly ConditionalWeakTable<object, LeaseEntry> _leases = new();
    private long _lastScanTicks;

    /// <summary>创建跟踪器。</summary>
    /// <param name="options">泄漏检测配置。</param>
    /// <param name="sink">告警输出口。</param>
    public ConnectionLeaseTracker(LeakDetectionOptions options, IConnectionLeaseSink? sink = null)
        : this(options, sink, Stopwatch.GetTimestamp) { }

    internal ConnectionLeaseTracker(LeakDetectionOptions options, IConnectionLeaseSink? sink, Func<long> timestamp)
    {
        _options = options;
        _sink = sink ?? new TraceConnectionLeaseSink();
        _timestamp = timestamp;
        _lastScanTicks = timestamp();
    }

    /// <summary>登记会话借出。</summary>
    /// <param name="session">会话实例。</param>
    public void Track(object session)
    {
        if (!_options.Enabled) return;
        var stack = _options.CaptureStackTrace ? Environment.StackTrace : null;
        _leases.Add(session, new LeaseEntry(_timestamp(), stack));
        ScanIfDue();
    }

    /// <summary>注销会话（归还连接）。</summary>
    /// <param name="session">会话实例。</param>
    public void Untrack(object session)
    {
        if (!_options.Enabled) return;
        _leases.Remove(session);
    }

    private void ScanIfDue()
    {
        var now = _timestamp();
        var sinceScan = (now - _lastScanTicks) / (double)Stopwatch.Frequency;
        if (sinceScan < _options.LeaseTimeoutSeconds) return;
        _lastScanTicks = now;

        foreach (var pair in _leases)
        {
            var held = (now - pair.Value.StartTicks) / (double)Stopwatch.Frequency;
            if (held < _options.LeaseTimeoutSeconds) continue;
            _sink.RecordLeak(held, pair.Value.StackTrace);
        }
    }

    private sealed record LeaseEntry(long StartTicks, string? StackTrace);
}
