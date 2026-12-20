using System.Diagnostics;
using Dapper.ProMax.Observability;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.UnitTests;

/// <summary>连接泄漏检测测试（注入假时钟，无需真实等待）。</summary>
public class ConnectionLeaseTests
{
    [Fact]
    public void 借出超时未归还时告警()
    {
        var sink = new CollectingSink();
        var clock = new FakeClock();
        var tracker = MakeTracker(sink, clock, captureStack: false);
        var session = new object();

        tracker.Track(session);
        clock.AdvanceSeconds(120);
        tracker.Track(new object()); // 触发惰性扫描

        sink.Leaks.Count.ShouldBeGreaterThanOrEqualTo(1);
        sink.Leaks[0].HeldSeconds.ShouldBeGreaterThanOrEqualTo(120);
    }

    [Fact]
    public void 归还后不告警()
    {
        var sink = new CollectingSink();
        var clock = new FakeClock();
        var tracker = MakeTracker(sink, clock, captureStack: false);
        var session = new object();

        tracker.Track(session);
        tracker.Untrack(session);
        clock.AdvanceSeconds(120);
        tracker.Track(new object());

        sink.Leaks.ShouldBeEmpty();
    }

    [Fact]
    public void 未到期不告警()
    {
        var sink = new CollectingSink();
        var clock = new FakeClock();
        var tracker = MakeTracker(sink, clock, captureStack: false);

        tracker.Track(new object());
        clock.AdvanceSeconds(30);
        tracker.Track(new object());

        sink.Leaks.ShouldBeEmpty("未到 60 秒阈值不应告警");
    }

    [Fact]
    public void 未启用时不告警()
    {
        var sink = new CollectingSink();
        var clock = new FakeClock();
        var tracker = new ConnectionLeaseTracker(
            new LeakDetectionOptions { Enabled = false }, sink, () => clock.Ticks);

        tracker.Track(new object());
        clock.AdvanceSeconds(120);
        tracker.Track(new object());

        sink.Leaks.ShouldBeEmpty();
    }

    [Fact]
    public void 采集堆栈时告警携带借出堆栈()
    {
        var sink = new CollectingSink();
        var clock = new FakeClock();
        var tracker = MakeTracker(sink, clock, captureStack: true);

        tracker.Track(new object());
        clock.AdvanceSeconds(120);
        tracker.Track(new object());

        sink.Leaks.ShouldNotBeEmpty();
        sink.Leaks[0].StackTrace!.ShouldContain("Track");
    }

    private static ConnectionLeaseTracker MakeTracker(CollectingSink sink, FakeClock clock, bool captureStack) =>
        new(new LeakDetectionOptions
        {
            Enabled = true, LeaseTimeoutSeconds = 60, CaptureStackTrace = captureStack
        }, sink, () => clock.Ticks);

    private sealed class FakeClock
    {
        public long Ticks { get; private set; }
        public void AdvanceSeconds(int seconds) => Ticks += (long)(seconds * (double)Stopwatch.Frequency);
    }

    private sealed class CollectingSink : IConnectionLeaseSink
    {
        public List<(double HeldSeconds, string? StackTrace)> Leaks { get; } = new();
        public void RecordLeak(double heldSeconds, string? leaseStackTrace) =>
            Leaks.Add((heldSeconds, leaseStackTrace));
    }
}
