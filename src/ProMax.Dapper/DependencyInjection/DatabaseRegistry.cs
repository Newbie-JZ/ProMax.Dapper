using ProMax.Dapper.Abstractions;

namespace ProMax.Dapper.DependencyInjection;

/// <summary>
/// 多库注册表实现：持有每个具名库的独立根服务提供者，随宿主容器一同释放。
/// </summary>
internal sealed class DatabaseRegistry : IDatabaseRegistry, IDisposable
{
    private readonly Dictionary<string, IDatabase> _databases;
    private readonly IReadOnlyCollection<IServiceProvider> _roots;
    private bool _disposed;

    public DatabaseRegistry(IReadOnlyDictionary<string, IServiceProvider> roots)
    {
        _databases = new Dictionary<string, IDatabase>(StringComparer.Ordinal);
        foreach (var (name, root) in roots)
        {
            _databases.Add(name, new Database(name, root));
        }
        _roots = roots.Values.ToArray();
    }

    /// <inheritdoc />
    public IReadOnlyCollection<string> Names => _databases.Keys;

    /// <inheritdoc />
    public IDatabase Get(string name)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (name is null) throw new ArgumentNullException(nameof(name));
        if (!_databases.TryGetValue(name, out var database))
            throw new KeyNotFoundException($"数据库「{name}」未注册。已注册：{string.Join(", ", Names)}");
        return database;
    }

    /// <inheritdoc />
    public bool TryGet(string name, out IDatabase? database)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (name is not null && _databases.TryGetValue(name, out var found))
        {
            database = found;
            return true;
        }
        database = null;
        return false;
    }

    /// <summary>释放所有子容器的根服务提供者。</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var root in _roots)
        {
            (root as IDisposable)?.Dispose();
        }
    }
}
