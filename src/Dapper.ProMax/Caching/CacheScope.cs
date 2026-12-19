namespace Dapper.ProMax.Caching;

/// <summary>
/// 声明式缓存作用域：释放时清空共享持有者中的缓存规格。
/// 由 <see cref="CacheableContext.Enter"/> 创建，不可由外部构造。
/// </summary>
public sealed class CacheScope : IDisposable
{
    private readonly CacheableScopeHolder _holder;
    private readonly CacheSpec? _previous;
    private bool _disposed;

    internal CacheScope(CacheableScopeHolder holder, CacheSpec? previous)
    {
        _holder = holder;
        _previous = previous;
    }

    /// <summary>清空缓存规格（幂等）。</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        // 嵌套场景恢复进入前的值；通常进入前为 null，等价于清空。
        _holder.Current = _previous;
    }
}
