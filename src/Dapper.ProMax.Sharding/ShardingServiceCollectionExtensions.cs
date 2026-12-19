using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Sharding;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dapper.ProMax.Sharding;

/// <summary>分库分表 Provider 注册入口。</summary>
public static class ShardingServiceCollectionExtensions
{
    /// <summary>注册分库分表能力。</summary>
    /// <param name="services">服务集合。</param>
    /// <param name="configure">主库配置委托。</param>
    /// <param name="configureSharding">分片规则配置委托。</param>
    /// <returns>服务集合，便于链式调用。</returns>
    public static IServiceCollection AddDapperProMaxSharding(
        this IServiceCollection services,
        Action<DapperExtensionsOptions> configure,
        Action<ShardingOptions> configureSharding)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        ArgumentNullException.ThrowIfNull(configureSharding);

        services.AddDapperProMax(configure);
        services.AddOptions<ShardingOptions>().Configure(configureSharding);
        services.TryAddSingleton<IShardingRouter, ShardingRouter>();
        return services;
    }
}
