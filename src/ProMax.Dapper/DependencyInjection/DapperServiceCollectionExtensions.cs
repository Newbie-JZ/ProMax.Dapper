using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Bulk;
using ProMax.Dapper.Caching;
using ProMax.Dapper.Crud;
using ProMax.Dapper.Dialects;
using ProMax.Dapper.Guard;
using ProMax.Dapper.Ids;
using ProMax.Dapper.Mapping;
using ProMax.Dapper.Observability;
using ProMax.Dapper.Query;
using ProMax.Dapper.Session;
using ProMax.Dapper.Transactions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace ProMax.Dapper.DependencyInjection;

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
                "ProMax.Dapper：ConnectionStrings.Primary 必填")
            .ValidateOnStart();

        services.TryAddSingleton<ISlowQuerySink, TraceSlowQuerySink>();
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
        services.TryAddSingleton<IDbDialect>(DialectResolver.Default);
        // 连接工厂由数据库专项 Provider 注册（主库不依赖任何具体驱动）。
        services.TryAddSingleton<IConnectionRouter, ConnectionRouter>();
        services.TryAddSingleton<IEntityMetadataProvider, ReflectionMetadataProvider>();
        // 映射注册中心：与静态门面共享同一实例，避免 DI 与静态门面形成双轨状态。
        services.TryAddSingleton<IMappingRegistry>(MappingRegistry.Ambient);
        services.TryAddSingleton<ISnowflakeIdGenerator>(_ => new SnowflakeIdGenerator(new SnowflakeOptions()));
        services.TryAddSingleton(sp => new EntityQueryPolicy(sp.GetService<ITenantProvider>()));
        services.AddOptions<SqlGuardOptions>();
        services.TryAddSingleton<ISqlGuard, SqlGuard>();
        // 连接泄漏检测：默认关闭的零开销诊断，宿主可配置阈值并替换告警输出口。
        services.AddOptions<LeakDetectionOptions>();
        services.TryAddSingleton<IConnectionLeaseSink, TraceConnectionLeaseSink>();
        services.TryAddSingleton<IConnectionLeaseTracker>(sp => new ConnectionLeaseTracker(
            sp.GetRequiredService<IOptions<LeakDetectionOptions>>().Value,
            sp.GetRequiredService<IConnectionLeaseSink>()));
        // 可配置异常适配：默认只翻译驱动无关故障；数据库 Provider 追加厂商规则。
        services.AddOptions<FaultGuardOptions>();
        services.TryAddSingleton<IFaultGuard, ConfigurableFaultGuard>();
        services.TryAddSingleton<IRetryPolicy>(sp =>
        {
            var retry = sp.GetRequiredService<IOptions<DapperExtensionsOptions>>().Value.Retry;
            return retry.Kind == RetryKind.Exponential
                ? new ExponentialRetryPolicy(retry.MaxAttempts, TimeSpan.FromMilliseconds(retry.BaseDelayMs))
                : new NoRetryPolicy();
        });

        // 主库默认零依赖内存缓存；Redis 等共享缓存由对应 Provider 通过 Replace 覆盖。
        services.TryAddSingleton<IQueryCache, MemoryQueryCache>();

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
            var guard = sp.GetRequiredService<ISqlGuard>();
            var idleProbe = sp.GetRequiredService<IOptions<DapperExtensionsOptions>>().Value.IdleProbe;
            var leaseTracker = sp.GetRequiredService<IConnectionLeaseTracker>();
            return new DbSession(factory.Create(), null, factory, router, cache, interceptors, slow,
                guard: guard, idleProbe: idleProbe, leaseTracker: leaseTracker);
        });

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.TryAddTransient(typeof(ISelfProxy<>), typeof(SelfProxy<>));
        // 主库默认方言无关的通用批量执行器；数据库专项优化由 Provider 覆盖注册。
        services.AddScoped<IBulkExecutor, GenericBulkExecutor>();
        services.AddScoped<ICacheInvalidator, CacheInvalidator>();
        services.AddScoped(typeof(IRepository<,>), typeof(Repository<,>));
        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddScoped(typeof(IQueryRepository<>), typeof(QueryRepository<>));
        services.AddScoped(typeof(IExtendedRepository<>), typeof(ExtendedRepository<>));
        services.AddScoped<IQueryFactory, QueryFactory>();
        services.AddScoped<IWriteFactory>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<DapperExtensionsOptions>>().Value;
            return new WriteFactory(
                sp.GetRequiredService<IDbSession>(),
                sp.GetRequiredService<IEntityMetadataProvider>(),
                sp.GetRequiredService<IMappingRegistry>(),
                sp.GetRequiredService<IDbDialect>(),
                sp.GetRequiredService<EntityQueryPolicy>(),
                sp.GetRequiredService<IFaultGuard>(),
                options.VersionAlreadyBumped);
        });
        return services;
    }
}
