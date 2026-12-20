using Dapper.ProMax.Guard;
using Npgsql;

namespace Dapper.ProMax.PostgreSql;

/// <summary>
/// PostgreSQL 厂商异常翻译：捕获 PostgresException（连接/实例故障）及驱动无关的 BCL 故障，
/// 统一翻译为 <see cref="TruthSourceUnavailableException"/>；业务异常原样穿透。
/// 注意：SQL 语义错误（如约束冲突）属业务异常，不翻译为存储不可用。
/// </summary>
internal sealed class PostgreSqlFaultGuard : IFaultGuard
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
            // 08xxx=连接异常、53xxx=资源不足、57xxx=操作员干预，均属存储不可用；
            // 其余 PostgresException（如 23505 唯一键冲突）属业务异常，原样穿透。
            if (current is PostgresException pg && IsUnavailable(pg.SqlState)) return true;
        }
        return false;
    }

    private static bool IsUnavailable(string sqlState) =>
        sqlState.StartsWith("08", StringComparison.Ordinal) ||
        sqlState.StartsWith("53", StringComparison.Ordinal) ||
        sqlState.StartsWith("57", StringComparison.Ordinal);
}
