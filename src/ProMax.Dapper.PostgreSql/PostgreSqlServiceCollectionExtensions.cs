using ProMax.Dapper.DependencyInjection;
using ProMax.Dapper.Dialects;
using ProMax.Dapper.Guard;
using ProMax.Dapper.PostgreSql;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace ProMax.Dapper.PostgreSql;

/// <summary>
/// PostgreSQL 专项注册入口：在主库能力之上，替换方言、连接工厂、批量执行器为 PostgreSQL 优化实现。
/// </summary>
public static class PostgreSqlServiceCollectionExtensions
{
    /// <summary>注册 PostgreSQL 专项 ProMax.Dapper 能力。</summary>
    /// <param name="services">服务集合。</param>
    /// <param name="configure">主库配置委托。</param>
    /// <param name="configurePostgreSql">PostgreSQL 调优委托；可为空。</param>
    /// <returns>服务集合，便于链式调用。</returns>
    public static IServiceCollection AddDapperProMaxPostgreSql(
        this IServiceCollection services,
        Action<DapperExtensionsOptions> configure,
        Action<PostgreSqlProviderOptions>? configurePostgreSql = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddDapperProMax(configure);
        services.AddOptions<PostgreSqlProviderOptions>();
        if (configurePostgreSql is not null) services.Configure(configurePostgreSql);

        // PG 异常映射：23505 唯一键 → UniqueViolationException；40001/40P01 序列化/死锁 → StorageConcurrencyException。
        services.Configure<FaultGuardOptions>(o =>
        {
            o.MapUniqueViolation("pg-unique-23505", ex =>
                ex is PostgresException { SqlState: "23505" });
            o.MapConcurrency("pg-serialization-deadlock", ex =>
                ex is PostgresException { SqlState: "40001" or "40P01" });
        });
        return ProviderRegistration.For(services)
            .WithDialect(PostgreSqlDialect.Instance)
            .WithConnectionFactory<PostgreSqlConnectionFactory>()
            .WithBulkExecutor<PostgreSqlOptimizedBulkExecutor>()
            .Done();
    }
}
