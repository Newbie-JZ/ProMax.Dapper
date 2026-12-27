namespace ProMax.Dapper.Session;

/// <summary>
/// 一次逻辑事务帧：会话 + 保存点栈 + 提交后回调队列。
/// </summary>
public sealed class SessionFrame
{
    /// <summary>本帧的会话。</summary>
    public DbSession Session { get; }

    /// <summary>本帧的保存点栈。</summary>
    public SavepointStack Savepoints { get; }

    /// <summary>提交后回调队列（按登记顺序串行执行）。</summary>
    public List<Func<CancellationToken, Task>> AfterCommit { get; } = new();

    /// <summary>外层帧；为空表示独立根事务。</summary>
    public SessionFrame? Parent { get; }

    /// <summary>是否为根帧。</summary>
    public bool IsRoot => Parent is null;

    /// <summary>本帧是否拥有 <see cref="Session"/> 的生命周期，释放时负责销毁会话。</summary>
    public bool OwnsSession { get; }

    /// <summary>创建事务帧。</summary>
    /// <param name="session">本帧使用的会话。</param>
    /// <param name="savepoints">本帧的保存点栈。</param>
    /// <param name="parent">外层帧；为空表示独立根帧。</param>
    /// <param name="ownsSession">是否拥有会话生命周期；借用外层共享会话时为 false。</param>
    internal SessionFrame(DbSession session, SavepointStack savepoints, SessionFrame? parent, bool ownsSession = true)
    {
        Session = session;
        Savepoints = savepoints;
        Parent = parent;
        OwnsSession = ownsSession;
    }
}
