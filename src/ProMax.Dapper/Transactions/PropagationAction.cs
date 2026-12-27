using ProMax.Dapper.Abstractions;

namespace ProMax.Dapper.Transactions;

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
