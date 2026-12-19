using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Bulk;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.PostgreSql;
using Dapper.ProMax.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dapper.ProMax.PostgreSql;

/// <summary>
/// PostgreSQL 专项注册入口：在主库能力之上，替换方言、连接工厂、批量执行器为 PostgreSQL 优化实现。
/// </summary>
public static class PostgreSqlServiceCollectionExtensions
{
    /// <summary>注册 PostgreSQL 专项 Dapper.ProMax 能力。</summary>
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

        services.Replace(ServiceDescriptor.Singleton<IDbDialect>(PostgreSqlDialect.Instance));
        services.Replace(ServiceDescriptor.Singleton<IConnectionFactory, PostgreSqlConnectionFactory>());
        services.Replace(ServiceDescriptor.Scoped<IBulkExecutor, PostgreSqlOptimizedBulkExecutor>());
        return services;
    }
}
