using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Bulk;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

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

        services.Replace(ServiceDescriptor.Singleton<IDbDialect>(MySqlDialect.Instance));
        services.Replace(ServiceDescriptor.Singleton<IConnectionFactory, MySqlConnectionFactory>());
        services.AddScoped<StagingTableManager>();
        services.Replace(ServiceDescriptor.Scoped<IBulkExecutor, MySqlOptimizedBulkExecutor>());
        return services;
    }
}
