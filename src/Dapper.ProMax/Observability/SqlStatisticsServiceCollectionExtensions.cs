using Dapper.ProMax.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dapper.ProMax.Observability;

/// <summary>SQL 运行时统计的可选注册入口。</summary>
public static class SqlStatisticsServiceCollectionExtensions
{
    /// <summary>
    /// 启用 SQL 运行时统计：注册统计聚合器与拦截器，按 SQL 模板累计次数/耗时/错误。
    /// <para>需在 <c>AddDapperProMax</c> 之后调用；可重复调用（幂等）。</para>
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <returns>服务集合，便于链式调用。</returns>
    public static IServiceCollection AddSqlStatistics(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<ISqlStatistics, SqlStatistics>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ISqlInterceptor, SqlStatisticsInterceptor>());
        return services;
    }
}
