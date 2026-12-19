using System.Reflection;
using Dapper.ProMax.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Dapper.ProMax.Transactions;

/// <summary>
/// 自调用失效的显式逃生口：注入本接口取到代理实例，再调用带事务的方法。
/// <para>方案不承诺自动解决接口自调用绕过代理的问题；优先拆服务，其次显式使用工作单元。</para>
/// </summary>
/// <typeparam name="TService">服务接口。</typeparam>
public interface ISelfProxy<TService> where TService : class
{
    /// <summary>带事务拦截的代理实例。</summary>
    TService Instance { get; }
}

/// <summary>默认自代理实现：从容器取已注册的代理实例。</summary>
/// <typeparam name="TService">服务接口。</typeparam>
public sealed class SelfProxy<TService> : ISelfProxy<TService> where TService : class
{
    /// <summary>创建自代理。</summary>
    /// <param name="instance">容器解析出的代理实例。</param>
    public SelfProxy(TService instance) => Instance = instance;

    /// <inheritdoc />
    public TService Instance { get; }
}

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
