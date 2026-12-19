using Dapper.ProMax.Abstractions;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Redis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Dapper.ProMax.Redis;

/// <summary>
/// Redis 缓存 Provider 注册入口：在主库能力之上，把默认内存缓存替换为 Redis 共享缓存。
/// </summary>
public static class RedisServiceCollectionExtensions
{
    /// <summary>注册 Redis 共享缓存。</summary>
    /// <param name="services">服务集合。</param>
    /// <param name="configure">主库配置委托。</param>
    /// <param name="configureRedis">Redis 配置委托；可为空。</param>
    /// <returns>服务集合，便于链式调用。</returns>
    public static IServiceCollection AddDapperProMaxRedis(
        this IServiceCollection services,
        Action<DapperExtensionsOptions> configure,
        Action<RedisProviderOptions>? configureRedis = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddDapperProMax(configure);
        services.AddOptions<RedisProviderOptions>();
        if (configureRedis is not null) services.Configure(configureRedis);

        // 宿主可预注册 IConnectionMultiplexer 复用已有连接；未注册时按连接串创建。
        services.TryAddSingleton<IConnectionMultiplexer>(sp =>
        {
            var value = sp.GetRequiredService<IOptions<RedisProviderOptions>>().Value.ConnectionString;
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException(
                    "Dapper.ProMax.Redis：需配置 RedisProviderOptions.ConnectionString 或宿主预注册 IConnectionMultiplexer。");
            }
            return ConnectionMultiplexer.Connect(value);
        });

        services.Replace(ServiceDescriptor.Singleton<IQueryCache>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<RedisProviderOptions>>().Value;
            var multiplexer = sp.GetRequiredService<IConnectionMultiplexer>();
            return new RedisQueryCache(multiplexer, options.KeyPrefix);
        }));
        return services;
    }
}
