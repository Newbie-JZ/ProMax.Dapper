using System.Data;
using Dapper.ProMax.Abstractions;

namespace Dapper.ProMax.Transactions;

/// <summary>
/// 声明式事务标记：仅对接口方法生效（DispatchProxy 只代理接口）。
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class TransactionalAttribute : Attribute
{
    /// <summary>隔离级别，默认 ReadCommitted。</summary>
    public IsolationLevel IsolationLevel { get; init; } = IsolationLevel.ReadCommitted;

    /// <summary>超时（秒），默认 30；同时参与 CancellationToken 超时控制。</summary>
    public int TimeoutSeconds { get; init; } = 30;

    /// <summary>传播行为，默认 Required。</summary>
    public Propagation Propagation { get; init; } = Propagation.Required;

    /// <summary>只读提示，默认 false。</summary>
    public bool ReadOnly { get; init; }
}
