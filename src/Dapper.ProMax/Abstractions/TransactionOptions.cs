using System.Data;

namespace Dapper.ProMax.Abstractions;

/// <summary>
/// 事务传播行为，语义对齐 Spring/R7 规范，由 <see cref="Transactions.PropagationResolver"/> 解释。
/// </summary>
public enum Propagation
{
    /// <summary>有事务则加入（内层用保存点），无事务则新建。</summary>
    Required,

    /// <summary>挂起外层事务，强制新建独立连接与事务。</summary>
    RequiresNew,

    /// <summary>有事务则加入，无事务则以非事务方式执行。</summary>
    Supports,

    /// <summary>挂起外层事务，以非事务方式执行。</summary>
    NotSupported,

    /// <summary>必须在已有事务中调用，否则抛异常。</summary>
    Mandatory,

    /// <summary>必须在无事务时调用，否则抛异常。</summary>
    Never,

    /// <summary>强制使用保存点；无外层事务时抛异常。</summary>
    Nested
}

/// <summary>
/// 事务选项；<see cref="Transactions.TransactionalAttribute"/> 与 <see cref="IUnitOfWork.Begin"/> 共用。
/// </summary>
/// <param name="IsolationLevel">隔离级别，默认 <see cref="IsolationLevel.ReadCommitted"/>。</param>
/// <param name="Timeout">整个工作单元的超时；命令超时取本值与注册默认值中的较小者。</param>
/// <param name="Propagation">传播行为，默认 <see cref="Propagation.Required"/>。</param>
/// <param name="ReadOnly">只读标记；供拦截器/路由做提示，不改变 MySQL 事务语义。</param>
public sealed record TransactionOptions(
    IsolationLevel IsolationLevel = IsolationLevel.ReadCommitted,
    TimeSpan? Timeout = null,
    Propagation Propagation = Propagation.Required,
    bool ReadOnly = false);
