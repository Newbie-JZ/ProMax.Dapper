using Dapper.ProMax.Guard;
using MySqlConnector;

namespace Dapper.ProMax.Mysql;

/// <summary>
/// MySQL 厂商异常翻译：捕获 MySqlException / TimeoutException / OperationCanceledException，
/// 统一翻译为 <see cref="TruthSourceUnavailableException"/>；业务异常原样穿透。
/// 归类与现状 PermissionSnapshotLoader 的 catch 保持一致。
/// </summary>
internal sealed class MySqlFaultGuard : IFaultGuard
{
    /// <inheritdoc />
    public async Task<TResult> ExecuteAsync<TResult>(Func<Task<TResult>> work, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        try
        {
            return await work().ConfigureAwait(false);
        }
        catch (Exception ex) when (IsStorageFault(ex))
        {
            throw new TruthSourceUnavailableException($"存储故障：{ex.Message}", ex);
        }
    }

    private static bool IsStorageFault(Exception exception)
    {
        if (FaultGuard.IsTransient(exception)) return true;
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is MySqlException) return true;
        }
        return false;
    }
}
