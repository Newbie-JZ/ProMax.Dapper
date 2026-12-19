using Dapper.ProMax.Abstractions;

namespace Dapper.ProMax.Transactions;

/// <summary>传播行为解析后的动作。</summary>
public enum PropagationAction
{
    /// <summary>新建根事务（可能挂起外层）。</summary>
    StartNew,

    /// <summary>加入外层事务，用保存点隔离内层。</summary>
    Join,

    /// <summary>强制建立保存点（必须在事务内）。</summary>
    Nested,

    /// <summary>挂起外层事务并无事务执行。</summary>
    Suspend,

    /// <summary>以非事务方式执行。</summary>
    Skip,

    /// <summary>拒绝执行（传播约束不满足）。</summary>
    Reject
}

/// <summary>
/// 把 <see cref="Propagation"/> 与环境事务状态翻译为具体动作。
/// </summary>
public static class PropagationResolver
{
    /// <summary>解析传播动作。</summary>
    /// <param name="propagation">声明的传播行为。</param>
    /// <param name="hasAmbient">是否存在环境事务。</param>
    /// <returns>具体动作。</returns>
    public static PropagationAction Resolve(Propagation propagation, bool hasAmbient) => propagation switch
    {
        Propagation.Required => hasAmbient ? PropagationAction.Join : PropagationAction.StartNew,
        Propagation.RequiresNew => PropagationAction.StartNew,
        Propagation.Supports => hasAmbient ? PropagationAction.Join : PropagationAction.Skip,
        Propagation.NotSupported => hasAmbient ? PropagationAction.Suspend : PropagationAction.Skip,
        Propagation.Mandatory => hasAmbient ? PropagationAction.Join : PropagationAction.Reject,
        Propagation.Never => hasAmbient ? PropagationAction.Reject : PropagationAction.Skip,
        Propagation.Nested => hasAmbient ? PropagationAction.Nested : PropagationAction.Reject,
        _ => throw new ArgumentOutOfRangeException(nameof(propagation), propagation, "未知传播行为")
    };
}
