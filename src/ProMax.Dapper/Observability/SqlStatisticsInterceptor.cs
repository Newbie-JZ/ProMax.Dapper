using ProMax.Dapper.Abstractions;

namespace ProMax.Dapper.Observability;

/// <summary>
/// SQL 统计拦截器：把执行的 SQL 模板、耗时与失败情况写入 <see cref="ISqlStatistics"/>。
/// <para>通过 <c>services.AddSingleton&lt;ISqlInterceptor, SqlStatisticsInterceptor&gt;()</c> 注册即可生效。</para>
/// </summary>
public sealed class SqlStatisticsInterceptor : ISqlInterceptor
{
    private readonly ISqlStatistics _statistics;

    /// <summary>创建拦截器。</summary>
    /// <param name="statistics">统计聚合器。</param>
    public SqlStatisticsInterceptor(ISqlStatistics statistics) =>
        _statistics = statistics ?? throw new ArgumentNullException(nameof(statistics));

    /// <inheritdoc />
    public ValueTask BeforeExecuteAsync(CommandSpec command, CancellationToken ct = default) =>
        ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask AfterExecuteAsync(
        CommandSpec command, TimeSpan elapsed, Exception? error, CancellationToken ct = default)
    {
        _statistics.Record(command.Sql, elapsed, error is not null);
        return ValueTask.CompletedTask;
    }
}
