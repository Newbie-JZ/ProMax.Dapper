using Dapper.ProMax.Guard;
using Microsoft.Data.Sqlite;

namespace Dapper.ProMax.Sqlite;

/// <summary>
/// SQLite 厂商异常翻译：捕获 SqliteException 及驱动无关的 BCL 故障，
/// 统一翻译为 <see cref="TruthSourceUnavailableException"/>；业务异常原样穿透。
/// </summary>
internal sealed class SqliteFaultGuard : IFaultGuard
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
            if (current is SqliteException) return true;
        }
        return false;
    }
}
