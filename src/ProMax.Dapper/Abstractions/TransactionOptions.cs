using System.Data;

namespace ProMax.Dapper.Abstractions;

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
