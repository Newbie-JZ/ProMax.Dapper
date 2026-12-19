using Serilog;

namespace Dapper.ProMax.Observability;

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
