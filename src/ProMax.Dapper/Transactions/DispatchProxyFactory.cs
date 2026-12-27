using System.Reflection;
using ProMax.Dapper.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace ProMax.Dapper.Transactions;

/// <summary>
/// 零依赖声明式事务代理工厂：.NET 内置 DispatchProxy，仅代理接口。
/// </summary>
public static class DispatchProxyFactory
{
    /// <summary>用容器里已注册的 TService 实例作为目标创建代理。</summary>
    /// <typeparam name="TService">服务接口（必须是接口类型）。</typeparam>
    /// <param name="provider">服务提供者；TService 须已注册为实现类型，避免递归解析代理。</param>
    /// <returns>带事务拦截的服务代理。</returns>
    public static TService Create<TService>(IServiceProvider provider) where TService : class
    {
        ArgumentNullException.ThrowIfNull(provider);
        var target = provider.GetRequiredService<TService>();
        return CreateWithTarget<TService>(provider, target);
    }

    /// <summary>显式指定实现类型创建代理（推荐，避免 DI 递归解析）。</summary>
    /// <typeparam name="TService">服务接口。</typeparam>
    /// <typeparam name="TImplementation">实现类型。</typeparam>
    /// <param name="provider">服务提供者。</param>
    /// <returns>带事务拦截的服务代理。</returns>
    public static TService Create<TService, TImplementation>(IServiceProvider provider)
        where TService : class
        where TImplementation : class, TService
    {
        ArgumentNullException.ThrowIfNull(provider);
        var target = ActivatorUtilities.GetServiceOrCreateInstance<TImplementation>(provider);
        return CreateWithTarget<TService>(provider, target);
    }

    private static TService CreateWithTarget<TService>(IServiceProvider provider, object target)
        where TService : class
    {
        var proxy = DispatchProxy.Create<TService, TransactionInterceptor>();
        ((TransactionInterceptor)(object)proxy).Configure(target, provider.GetRequiredService<IUnitOfWork>());
        return proxy;
    }
}
