using ProMax.Dapper.Abstractions;

namespace ProMax.Dapper.Transactions;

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
