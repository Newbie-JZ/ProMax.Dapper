using System.Reflection;
using Dapper.ProMax.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Dapper.ProMax.Transactions;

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
