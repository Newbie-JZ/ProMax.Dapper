using Dapper.ProMax.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Dapper.ProMax.DependencyInjection;

/// <summary>
/// 具名数据库实现：持有一个独立的根服务提供者，作用域由调用方创建与释放。
/// </summary>
internal sealed class Database : IDatabase
{
    private readonly IServiceProvider _root;

    public Database(string name, IServiceProvider root)
    {
        Name = name;
        _root = root;
    }

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    public IServiceScope CreateScope() => _root.CreateScope();

    /// <inheritdoc />
    public async Task<TResult> ExecuteAsync<TResult>(
        Func<IServiceProvider, CancellationToken, Task<TResult>> work, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        using var scope = CreateScope();
        return await work(scope.ServiceProvider, ct).ConfigureAwait(false);
    }
}
