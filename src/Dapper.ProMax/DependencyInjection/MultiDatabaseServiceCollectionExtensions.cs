using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Guard;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Dapper.ProMax.DependencyInjection;

/// <summary>
/// 多库注册入口：在同一进程内装配多个互相隔离的数据库。
/// </summary>
public static class MultiDatabaseServiceCollectionExtensions
{
    /// <summary>
    /// 注册多库注册表。每个库拥有独立的服务容器与事务上下文，按名称经 <see cref="IDatabaseRegistry"/> 解析。
    /// </summary>
    /// <param name="services">宿主服务集合。</param>
    /// <param name="configure">多库配置委托；每个库通过 <c>Add(name, s =&gt; s.AddDapperProMaxXxx(...))</c> 装配。</param>
    /// <returns>服务集合，便于链式调用。</returns>
    public static IServiceCollection AddMultiDatabase(
        this IServiceCollection services,
        Action<MultiDatabaseOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new MultiDatabaseOptions();
        configure(options);
        if (options.Names.Count == 0)
            throw new ArgumentException("多库注册至少需要一个数据库。", nameof(configure));

        // 宿主在父容器注册的 FaultGuardOptions 配置（含 edu-* 前置规则）自动转发到每个子容器，
        // 使多库子容器的 IFaultGuard 与单库行为一致；子容器自身的 Provider 规则随后追加作兜底。
        var hostGuardConfigurations = services
            .Where(d => d.ServiceType == typeof(IConfigureOptions<FaultGuardOptions>) ||
                        d.ServiceType == typeof(IPostConfigureOptions<FaultGuardOptions>))
            .ToList();

        var roots = new Dictionary<string, IServiceProvider>(StringComparer.Ordinal);
        foreach (var (name, registration) in options.Registrations)
        {
            IServiceCollection child = new ServiceCollection();
            foreach (var descriptor in hostGuardConfigurations)
                child.Add(descriptor);
            registration(child);
            // 库内 UnitOfWork / AmbientDbSession 通过 DatabaseIdentity 感知所属库，隔离事务帧。
            child.AddSingleton(new DatabaseIdentity(name));
            roots[name] = child.BuildServiceProvider();
        }

        services.AddSingleton<IDatabaseRegistry>(_ => new DatabaseRegistry(roots));
        return services;
    }
}
