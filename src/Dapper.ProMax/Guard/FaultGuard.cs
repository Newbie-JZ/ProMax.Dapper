namespace Dapper.ProMax.Guard;

/// <summary>
/// 默认故障守卫：只翻译与驱动无关的 BCL 故障（Timeout / OperationCanceled）。
/// 数据库 Provider 通过 <c>Replace</c> 覆盖为含厂商异常的专属实现。
/// </summary>
public sealed class FaultGuard : IFaultGuard
{
    /// <inheritdoc />
    public async Task<TResult> ExecuteAsync<TResult>(Func<Task<TResult>> work, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        try
        {
            return await work().ConfigureAwait(false);
        }
        catch (Exception ex) when (IsTransient(ex))
        {
            throw new TruthSourceUnavailableException($"存储故障：{ex.Message}", ex);
        }
    }

    /// <summary>判断是否为与驱动无关的瞬时故障（供 Provider 复用）。</summary>
    /// <param name="exception">异常。</param>
    /// <returns>是瞬时故障返回 true。</returns>
    public static bool IsTransient(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is TimeoutException or OperationCanceledException) return true;
        }
        return false;
    }
}
