using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Bulk;
using Dapper.ProMax.Caching;
using Dapper.ProMax.Crud;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Mapping;
using Dapper.ProMax.Observability;
using Dapper.ProMax.Session;
using Dapper.ProMax.Transactions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Dapper.ProMax.DependencyInjection;

/// <summary>
/// 一处注册：<c>services.AddDapperProMax(o =&gt; { o.ConnectionStrings.Primary = "..."; })</c>。
/// </summary>
public static class DapperServiceCollectionExtensions
{
    /// <summary>注册本库全部能力（幂等，重复调用不会重复注册单例）。</summary>
    /// <param name="services">服务集合。</param>
    /// <param name="configure">配置委托。</param>
    /// <returns>服务集合，便于链式调用。</returns>
    public static IServiceCollection AddDapperProMax(
        this IServiceCollection services,
        Action<DapperExtensionsOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddOptions<DapperExtensionsOptions>()
            .Configure(configure)
            .Validate(o => !string.IsNullOrWhiteSpace(o.ConnectionStrings.Primary),
                "Dapper.ProMax：ConnectionStrings.Primary 必填")
            .ValidateOnStart();

        services.AddMemoryCache();
        services.TryAddSingleton<ISlowQuerySink, SerilogSlowQuerySink>();
        services.AddSingleton(sp =>
        {
            var settings = sp.GetRequiredService<IOptions<DapperExtensionsOptions>>().Value.SlowQuery;
            return new SlowQueryOptions
            {
                Enabled = settings.Enabled,
                ThresholdMs = settings.ThresholdMs,
                EventName = settings.EventName,
                Sink = sp.GetRequiredService<ISlowQuerySink>()
            };
        });

        // 默认 MySQL 方言；专项 Provider 通过 Replace 覆盖为 SQLite 等实现。
        services.TryAddSingleton<IDbDialect>(MySqlDialect.Instance);
        services.TryAddSingleton<IConnectionFactory, ConnectionFactory>();
        services.TryAddSingleton<IConnectionRouter, ConnectionRouter>();
        services.TryAddSingleton<IEntityMetadataProvider, ReflectionMetadataProvider>();
        services.TryAddSingleton<IRetryPolicy>(sp =>
        {
            var retry = sp.GetRequiredService<IOptions<DapperExtensionsOptions>>().Value.Retry;
            return retry.Kind == RetryKind.Exponential
                ? new ExponentialRetryPolicy(retry.MaxAttempts, TimeSpan.FromMilliseconds(retry.BaseDelayMs))
                : new NoRetryPolicy();
        });

        // IConnectionMultiplexer 不无条件注册：宿主 ValidateOnBuild 会连惰性工厂一起校验，
        // 默认内存后端时不应因缺少 Redis 连接串而拒起。
        services.TryAddSingleton<IQueryCache>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<DapperExtensionsOptions>>().Value;
            if (options.Cache.Backend != CacheBackend.Redis)
            {
                return new MemoryQueryCache(sp.GetRequiredService<IMemoryCache>());
            }
            var multiplexer = sp.GetService<IConnectionMultiplexer>();
            if (multiplexer is null)
            {
                var value = options.Cache.RedisConnectionString;
                if (string.IsNullOrWhiteSpace(value))
                {
                    throw new InvalidOperationException(
                        "Dapper.ProMax：Redis 缓存需配置 Cache.RedisConnectionString 或宿主预注册 IConnectionMultiplexer。");
                }
                multiplexer = ConnectionMultiplexer.Connect(value);
            }
            return new RedisQueryCache(multiplexer);
        });

        // MS DI 只提供 IEnumerable<T>，不会自动提供 IReadOnlyList<T>；UnitOfWork 与 DbSession 共用同一份快照。
        services.TryAddScoped<IReadOnlyList<ISqlInterceptor>>(
            sp => sp.GetServices<ISqlInterceptor>().ToList());
        // BulkDefaultsOptions 是 DapperExtensionsOptions.Bulk 的投影，容器必须显式注册。
        services.TryAddSingleton(sp =>
            sp.GetRequiredService<IOptions<DapperExtensionsOptions>>().Value.Bulk);

        services.AddScoped<IDbSession>(sp =>
        {
            var factory = sp.GetRequiredService<IConnectionFactory>();
            var router = sp.GetRequiredService<IConnectionRouter>();
            var cache = sp.GetRequiredService<IQueryCache>();
            var interceptors = sp.GetRequiredService<IReadOnlyList<ISqlInterceptor>>();
            var slow = sp.GetRequiredService<SlowQueryOptions>();
            return new DbSession(factory.Create(), null, factory, router, cache, interceptors, slow);
        });

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.TryAddTransient(typeof(ISelfProxy<>), typeof(SelfProxy<>));
        // 主库默认方言无关的通用批量执行器；数据库专项优化由 Provider 覆盖注册。
        services.AddScoped<IBulkExecutor, GenericBulkExecutor>();
        services.AddScoped<ICacheInvalidator, CacheInvalidator>();
        services.AddScoped(typeof(IRepository<,>), typeof(Repository<,>));
        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        return services;
    }
}
