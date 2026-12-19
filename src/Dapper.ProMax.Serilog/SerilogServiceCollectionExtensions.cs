using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Observability;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dapper.ProMax.Serilog;

/// <summary>
/// Serilog 观测 Provider：把主库默认的 Trace 慢查询输出替换为 Serilog 结构化日志。
/// </summary>
public static class SerilogServiceCollectionExtensions
{
    /// <summary>启用 Serilog 慢查询输出。</summary>
    /// <param name="services">服务集合。</param>
    /// <param name="configure">主库配置委托。</param>
    /// <returns>服务集合，便于链式调用。</returns>
    public static IServiceCollection AddDapperProMaxSerilog(
        this IServiceCollection services,
        Action<DapperExtensionsOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddDapperProMax(configure);
        services.Replace(ServiceDescriptor.Singleton<ISlowQuerySink, SerilogSlowQuerySink>());
        return services;
    }
}
