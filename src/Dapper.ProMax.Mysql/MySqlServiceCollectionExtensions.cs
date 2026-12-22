using Dapper.ProMax.Bulk;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Guard;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MySqlConnector;

namespace Dapper.ProMax.Mysql;

/// <summary>
/// MySQL 专项注册入口：在主库能力之上，替换连接工厂与批量执行器为 MySQL 优化实现。
/// </summary>
public static class MySqlServiceCollectionExtensions
{
    /// <summary>注册 MySQL 专项 Dapper.ProMax 能力。</summary>
    /// <param name="services">服务集合。</param>
    /// <param name="configure">主库配置委托。</param>
    /// <param name="configureMySql">MySQL 调优委托；可为空。</param>
    /// <returns>服务集合，便于链式调用。</returns>
    public static IServiceCollection AddDapperProMaxMySql(
        this IServiceCollection services,
        Action<DapperExtensionsOptions> configure,
        Action<MySqlProviderOptions>? configureMySql = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddDapperProMax(configure);
        services.AddOptions<MySqlProviderOptions>();
        if (configureMySql is not null) services.Configure(configureMySql);

        services.AddScoped<StagingTableManager>();
        // MySQL 异常映射规则：唯一键 1062 → UniqueViolationException（幂等 catch 依赖），
        // 锁等待超时/死锁 1205/1213 → StorageConcurrencyException，其余连接类故障走兜底。
        services.Configure<FaultGuardOptions>(o =>
        {
            // 唯一键判定 Number 优先：能识别为 MySqlException 时只信 Number，
            // 不再让消息文本把其它错误码误判为重复键；文本兜底仅用于驱动类型丢失的包装异常，
            // 且要求 MySQL 规范文案 "Duplicate entry ... for key ..."，不接受裸 "1062" 数字。
            o.MapUniqueViolation("mysql-unique-1062", ex =>
                ex is MySqlException mySql
                    ? mySql.Number == 1062
                    : ex.Message.Contains("Duplicate entry", StringComparison.OrdinalIgnoreCase) &&
                      ex.Message.Contains("for key", StringComparison.OrdinalIgnoreCase));
            o.MapConcurrency("mysql-lock-conflict", ex =>
                ex is MySqlException { Number: 1205 or 1213 });
        });
        return ProviderRegistration.For(services)
            .WithDialect(MySqlDialect.Instance)
            .WithConnectionFactory<MySqlConnectionFactory>()
            .WithBulkExecutor<MySqlOptimizedBulkExecutor>()
            .Done();
    }
}
