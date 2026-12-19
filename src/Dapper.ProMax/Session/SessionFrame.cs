namespace Dapper.ProMax.Session;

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

    internal SessionFrame(DbSession session, SavepointStack savepoints, SessionFrame? parent)
    {
        Session = session;
        Savepoints = savepoints;
        Parent = parent;
    }
}
