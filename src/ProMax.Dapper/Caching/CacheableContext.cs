namespace ProMax.Dapper.Caching;

/// <summary>
/// 声明式缓存上下文：由 <see cref="CacheableAttribute"/> 拦截器在方法执行期间注入缓存规格，
/// <see cref="Session.DbSession"/> 查询时自动读取。显式传入的 <see cref="CacheSpec"/> 优先。
/// <para>内部以 AsyncLocal 持有 <see cref="CacheableScopeHolder"/> 引用，规格值存在共享对象中，
/// 确保异步 continuation 里清空时调用方上下文也能观察到（引用不变、字段可变）。</para>
/// </summary>
public static class CacheableContext
{
    private static readonly AsyncLocal<CacheableScopeHolder?> Ambient = new();

    /// <summary>当前异步流生效的缓存规格；未标注 <see cref="CacheableAttribute"/> 时为 null。</summary>
    public static CacheSpec? Current => Ambient.Value?.Current;

    /// <summary>进入缓存作用域。</summary>
    /// <param name="spec">缓存规格。</param>
    /// <returns>需在方法完成时释放的句柄。</returns>
    internal static CacheScope Enter(CacheSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        var holder = Ambient.Value ?? new CacheableScopeHolder();
        var previous = holder.Current;
        holder.Current = spec;
        Ambient.Value = holder;
        return new CacheScope(holder, previous);
    }

    /// <summary>清空当前持有的缓存规格（由 <see cref="CacheScope"/> 调用）。</summary>
    /// <param name="holder">持有者。</param>
    internal static void Clear(CacheableScopeHolder holder) => holder.Current = null;
}
