namespace Dapper.ProMax.Session;

/// <summary>
/// AsyncLocal 环境上下文：每个请求一个帧，避免并行共享事务串扰。
/// </summary>
public static class AmbientSessionContext
{
    private static readonly AsyncLocal<SessionFrame?> Slot = new();

    /// <summary>当前帧；可在异步流中向下传递。</summary>
    public static SessionFrame? Current
    {
        get => Slot.Value;
        set => Slot.Value = value;
    }
}
