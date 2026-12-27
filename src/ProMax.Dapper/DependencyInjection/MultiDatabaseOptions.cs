using ProMax.Dapper.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace ProMax.Dapper.DependencyInjection;

/// <summary>
/// 多库注册配置：每个具名库独立装配（方言、连接工厂、批量执行器等），互不影响。
/// </summary>
public sealed class MultiDatabaseOptions
{
    private readonly Dictionary<string, Action<IServiceCollection>> _registrations =
        new(StringComparer.Ordinal);

    /// <summary>已注册数据库名称。</summary>
    public IReadOnlyCollection<string> Names => _registrations.Keys;

    /// <summary>注册一个具名数据库。</summary>
    /// <param name="name">数据库唯一标识（大小写敏感）。</param>
    /// <param name="configure">该库的服务装配委托，例如 <c>s =&gt; s.AddDapperProMaxSqlite(...)</c>。</param>
    /// <returns>配置对象，便于链式调用。</returns>
    /// <exception cref="ArgumentException">名称为空或重复注册时抛出。</exception>
    public MultiDatabaseOptions Add(string name, Action<IServiceCollection> configure)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("数据库名称不能为空。", nameof(name));
        ArgumentNullException.ThrowIfNull(configure);
        if (!_registrations.TryAdd(name, configure))
            throw new ArgumentException($"数据库「{name}」已注册，不能重复。", nameof(name));
        return this;
    }

    internal IReadOnlyDictionary<string, Action<IServiceCollection>> Registrations => _registrations;
}
