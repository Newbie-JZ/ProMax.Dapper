namespace ProMax.Dapper.Abstractions;

/// <summary>
/// SQL 执行前后拦截器；用于审计、指标或慢查询采样，实现必须快速且不吞异常。
/// </summary>
public interface ISqlInterceptor
{
    /// <summary>执行前回调。</summary>
    /// <param name="command">即将执行的命令。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>异步完成。</returns>
    ValueTask BeforeExecuteAsync(CommandSpec command, CancellationToken ct = default);

    /// <summary>执行后回调（失败也会调用，<paramref name="error"/> 携带异常）。</summary>
    /// <param name="command">已执行的命令。</param>
    /// <param name="elapsed">执行耗时。</param>
    /// <param name="error">异常；成功时为 <see langword="null"/>。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>异步完成。</returns>
    ValueTask AfterExecuteAsync(CommandSpec command, TimeSpan elapsed, Exception? error, CancellationToken ct = default);
}
