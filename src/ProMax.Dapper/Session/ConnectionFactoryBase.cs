using System.Data;
using ProMax.Dapper.Abstractions;
using ProMax.Dapper.DependencyInjection;
using ProMax.Dapper.Observability;
using Microsoft.Extensions.Options;

namespace ProMax.Dapper.Session;

/// <summary>
/// 连接工厂抽象基类：封装连接串选择（主/副本回落）与慢查询装饰。
/// Provider 只需实现 <see cref="CreateRaw"/>（创建具体驱动连接）与可选的 <see cref="TuneCore"/>（连接串调优）。
/// </summary>
public abstract class ConnectionFactoryBase : IConnectionFactory
{
    private readonly IOptions<DapperExtensionsOptions> _options;
    private readonly SlowQueryOptions _slowOptions;
    private readonly ISlowQuerySink _sink;
    private readonly string _providerName;

    /// <summary>创建连接工厂。</summary>
    /// <param name="options">注册选项。</param>
    /// <param name="slowOptions">慢查询运行时选项。</param>
    /// <param name="sink">慢查询输出。</param>
    /// <param name="providerName">Provider 名称（用于异常提示）。</param>
    protected ConnectionFactoryBase(
        IOptions<DapperExtensionsOptions> options,
        SlowQueryOptions slowOptions,
        ISlowQuerySink sink,
        string providerName)
    {
        _options = options;
        _slowOptions = slowOptions;
        _sink = sink;
        _providerName = providerName;
    }

    /// <inheritdoc />
    public virtual bool HasReplica => _options.Value.ConnectionStrings.HasReplica();

    /// <inheritdoc />
    public IDbConnection Create(ConnectionRole role = ConnectionRole.Primary)
    {
        var raw = CreateRaw(role, ResolveConnectionString(role));
        return _slowOptions.Enabled ? new ProfiledDbConnection(raw, _slowOptions, _sink) : raw;
    }

    /// <summary>按角色解析连接串（未配置副本时回落主库）。</summary>
    /// <param name="role">连接角色。</param>
    /// <returns>连接串。</returns>
    /// <exception cref="InvalidOperationException">连接串为空时抛出。</exception>
    protected string ResolveConnectionString(ConnectionRole role)
    {
        var strings = _options.Value.ConnectionStrings;
        var value = role == ConnectionRole.Replica && strings.HasReplica()
            ? strings.Replica
            : strings.Primary;
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"{_providerName} 未配置数据库连接串（ConnectionStrings.Primary 必填）。");
        }
        return TuneCore(value);
    }

    /// <summary>创建具体驱动的原始连接。</summary>
    /// <param name="role">连接角色。</param>
    /// <param name="connectionString">已调优的连接串。</param>
    /// <returns>未打开的连接。</returns>
    protected abstract IDbConnection CreateRaw(ConnectionRole role, string connectionString);

    /// <summary>连接串调优钩子；默认原样返回。</summary>
    /// <param name="connectionString">用户连接串。</param>
    /// <returns>调优后的连接串。</returns>
    protected virtual string TuneCore(string connectionString) => connectionString;
}
