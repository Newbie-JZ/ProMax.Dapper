using System.Reflection;
using ProMax.Dapper.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace ProMax.Dapper.Transactions;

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
