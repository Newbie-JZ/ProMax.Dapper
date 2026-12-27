using ProMax.Dapper.DependencyInjection;
using ProMax.Dapper.Dialects;
using ProMax.Dapper.Guard;
using ProMax.Dapper.Sqlite;
using ProMax.Dapper.Transactions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace ProMax.Dapper.Sqlite;

/// <summary>
/// SQLite 专项注册入口：在主库能力之上，替换方言、连接工厂、批量执行器，
/// 并在未显式配置重试时提供针对 SQLITE_BUSY / SQLITE_LOCKED 的整单元重试。
/// </summary>
public static class SqliteServiceCollectionExtensions
{
    /// <summary>注册 SQLite 专项 ProMax.Dapper 能力。</summary>
    /// <param name="services">服务集合。</param>
    /// <param name="configure">主库配置委托。</param>
    /// <param name="configureSqlite">SQLite 调优委托；可为空。</param>
    /// <returns>服务集合，便于链式调用。</returns>
    public static IServiceCollection AddDapperProMaxSqlite(
        this IServiceCollection services,
        Action<DapperExtensionsOptions> configure,
        Action<SqliteProviderOptions>? configureSqlite = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddDapperProMax(configure);
        services.AddOptions<SqliteProviderOptions>();
        if (configureSqlite is not null) services.Configure(configureSqlite);

        // SQLite 异常映射：UNIQUE 约束 → UniqueViolationException；BUSY/LOCKED → StorageConcurrencyException。
        services.Configure<FaultGuardOptions>(o =>
        {
            o.MapUniqueViolation("sqlite-unique", ex =>
                ex is SqliteException sqlite &&
                sqlite.SqliteErrorCode == 19 && sqlite.SqliteExtendedErrorCode is 2067 or 1555);
            o.MapConcurrency("sqlite-busy-locked", ex =>
                ex is SqliteException sqlite && sqlite.SqliteErrorCode is 5 or 6);
        });

        // 用户未显式配置重试时，提供 SQLite 忙冲突专用的整单元重试；
        // 若已配置 Exponential，则尊重用户参数（保持主库语义）。
        return ProviderRegistration.For(services)
            .WithDialect(SqliteDialect.Instance)
            .WithConnectionFactory<SqliteConnectionFactory>()
            .WithBulkExecutor<SqliteOptimizedBulkExecutor>()
            .ReplaceSingleton<IRetryPolicy>(sp =>
            {
                var mainOptions = sp.GetRequiredService<IOptions<DapperExtensionsOptions>>().Value;
                if (mainOptions.Retry.Kind == RetryKind.Exponential)
                {
                    return new ExponentialRetryPolicy(
                        Math.Max(1, mainOptions.Retry.MaxAttempts),
                        TimeSpan.FromMilliseconds(Math.Max(1, mainOptions.Retry.BaseDelayMs)));
                }
                var tuning = sp.GetRequiredService<IOptions<SqliteProviderOptions>>().Value.BusyRetry;
                if (!tuning.Enabled) return new NoRetryPolicy();
                return new ExponentialRetryPolicy(
                    maxAttempts: Math.Max(1, tuning.MaxAttempts),
                    baseDelay: TimeSpan.FromMilliseconds(Math.Max(1, tuning.BaseDelayMs)),
                    isTransient: IsSqliteBusy);
            })
            .Done();
    }

    private static bool IsSqliteBusy(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqliteException sqlite)
            {
                // SQLITE_BUSY(5) / SQLITE_LOCKED(6) 均为主写者竞争，可安全整单元重试。
                if (sqlite.SqliteErrorCode is 5 or 6) return true;
            }
        }
        return false;
    }
}
