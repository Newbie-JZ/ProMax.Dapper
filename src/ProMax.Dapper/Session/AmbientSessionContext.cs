namespace ProMax.Dapper.Session;

/// <summary>
/// AsyncLocal 环境上下文：每个请求一个帧，避免并行共享事务串扰。
/// <para>支持按数据库标识隔离事务帧：多库并存时每库持有独立槽，避免跨库事务相互覆盖。</para>
/// </summary>
public static class AmbientSessionContext
{
    /// <summary>默认数据库标识（单库场景使用，等价于旧版全局槽）。</summary>
    public const string DefaultDatabase = "__default__";

    private static readonly AsyncLocal<Dictionary<string, SessionFrame?>> Slot = new();

    /// <summary>默认库当前帧；可在异步流中向下传递。</summary>
    public static SessionFrame? Current
    {
        get => Get(DefaultDatabase);
        set => Set(DefaultDatabase, value);
    }

    /// <summary>按数据库标识读取当前帧。</summary>
    /// <param name="database">数据库标识。</param>
    /// <returns>该库当前帧；无则返回 <see langword="null"/>。</returns>
    public static SessionFrame? Get(string database)
    {
        var key = string.IsNullOrEmpty(database) ? DefaultDatabase : database;
        return Slot.Value is { } frames && frames.TryGetValue(key, out var frame) ? frame : null;
    }

    /// <summary>按数据库标识写入当前帧；传 <see langword="null"/> 移除该库槽。</summary>
    /// <param name="database">数据库标识。</param>
    /// <param name="frame">要写入的帧。</param>
    public static void Set(string database, SessionFrame? frame)
    {
        var key = string.IsNullOrEmpty(database) ? DefaultDatabase : database;
        var frames = Slot.Value ??= new Dictionary<string, SessionFrame?>(StringComparer.Ordinal);
        if (frame is null) frames.Remove(key);
        else frames[key] = frame;
    }
}
