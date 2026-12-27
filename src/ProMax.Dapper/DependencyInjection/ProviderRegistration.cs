using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Dialects;
using ProMax.Dapper.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ProMax.Dapper.DependencyInjection;

/// <summary>
/// Provider 装配助手：统一方言、连接工厂、批量执行器、缓存的注册语义。
/// 各 Provider 入口只需声明差异组件，不再手写 Replace / TryAdd 样板。
/// </summary>
public sealed class ProviderRegistration
{
    private readonly IServiceCollection _services;

    private ProviderRegistration(IServiceCollection services) => _services = services;

    /// <summary>开始装配。</summary>
    /// <param name="services">服务集合。</param>
    /// <returns>装配助手。</returns>
    public static ProviderRegistration For(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return new ProviderRegistration(services);
    }

    /// <summary>替换方言（单例）。</summary>
    /// <param name="dialect">方言实例。</param>
    /// <returns>装配助手，便于链式调用。</returns>
    public ProviderRegistration WithDialect(IDbDialect dialect)
    {
        ArgumentNullException.ThrowIfNull(dialect);
        _services.Replace(ServiceDescriptor.Singleton<IDbDialect>(dialect));
        return this;
    }

    /// <summary>注册连接工厂（单例；主库不提供默认工厂，故用 TryAdd）。</summary>
    /// <typeparam name="TFactory">连接工厂类型。</typeparam>
    /// <returns>装配助手，便于链式调用。</returns>
    public ProviderRegistration WithConnectionFactory<TFactory>() where TFactory : class, IConnectionFactory
    {
        _services.TryAddSingleton<IConnectionFactory, TFactory>();
        return this;
    }

    /// <summary>替换批量执行器（作用域）。</summary>
    /// <typeparam name="TBulk">批量执行器类型。</typeparam>
    /// <returns>装配助手，便于链式调用。</returns>
    public ProviderRegistration WithBulkExecutor<TBulk>() where TBulk : class, IBulkExecutor
    {
        _services.Replace(ServiceDescriptor.Scoped<IBulkExecutor, TBulk>());
        return this;
    }

    /// <summary>替换查询缓存（单例，工厂委托）。</summary>
    /// <param name="factory">缓存实例工厂。</param>
    /// <returns>装配助手，便于链式调用。</returns>
    public ProviderRegistration WithQueryCache(Func<IServiceProvider, IQueryCache> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _services.Replace(ServiceDescriptor.Singleton<IQueryCache>(factory));
        return this;
    }

    /// <summary>注册单例服务（未注册时生效）。</summary>
    /// <typeparam name="TService">服务契约。</typeparam>
    /// <typeparam name="TImplementation">实现类型。</typeparam>
    /// <returns>装配助手，便于链式调用。</returns>
    public ProviderRegistration WithSingleton<TService, TImplementation>()
        where TService : class
        where TImplementation : class, TService
    {
        _services.TryAddSingleton<TService, TImplementation>();
        return this;
    }

    /// <summary>替换单例服务（工厂委托）。</summary>
    /// <typeparam name="TService">服务契约。</typeparam>
    /// <param name="factory">实例工厂。</param>
    /// <returns>装配助手，便于链式调用。</returns>
    public ProviderRegistration ReplaceSingleton<TService>(Func<IServiceProvider, TService> factory)
        where TService : class
    {
        ArgumentNullException.ThrowIfNull(factory);
        _services.Replace(ServiceDescriptor.Singleton(factory));
        return this;
    }

    /// <summary>完成装配，返回服务集合。</summary>
    /// <returns>服务集合，便于链式调用。</returns>
    public IServiceCollection Done() => _services;
}
