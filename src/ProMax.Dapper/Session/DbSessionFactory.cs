using System.Data;
using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Guard;
using ProMax.Dapper.Observability;
using ProMax.Dapper.Transactions;

namespace ProMax.Dapper.Session;

/// <summary>
/// 会话工厂（供下游测试/轻量宿主直接构造 <see cref="IDbSession"/>，无需完整 DI）。
/// 主库零依赖：连接由调用方以委托提供（如 <c>() =&gt; new MySqlConnection(cs)</c>）。
/// </summary>
public static class DbSessionFactory
{
    /// <summary>创建非事务会话（拥有连接生命周期）。</summary>
    /// <param name="connectionFactory">连接工厂委托。</param>
    /// <param name="guard">SQL 安全门禁；为空则用空实现。</param>
    /// <returns>可直接用于查询/执行的会话。</returns>
    public static IDbSession Create(Func<IDbConnection> connectionFactory, ISqlGuard? guard = null)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        var factory = new DelegateConnectionFactory(connectionFactory);
        return new DbSession(
            connectionFactory(),
            null,
            factory,
            new SimpleRouter(),
            cache: null,
            interceptors: [],
            new SlowQueryOptions { Enabled = false },
            ownsConnection: true,
            ownsTransaction: false,
            guard: guard ?? new NoopGuard());
    }

    /// <summary>创建工作单元（供下游测试/轻量宿主，含事务与提交后回调语义）。</summary>
    /// <param name="connectionFactory">连接工厂委托。</param>
    /// <param name="guard">SQL 安全门禁；为空则用空实现。</param>
    /// <returns>可开启事务、登记提交后回调的工作单元。</returns>
    public static IUnitOfWork CreateUnitOfWork(Func<IDbConnection> connectionFactory, ISqlGuard? guard = null)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        var factory = new DelegateConnectionFactory(connectionFactory);
        var router = new SimpleRouter();
        var slow = new SlowQueryOptions { Enabled = false };
        var fallback = new DbSession(
            connectionFactory(), null, factory, router, null, [], slow,
            ownsConnection: true, ownsTransaction: false, guard: guard ?? new NoopGuard());
        return new UnitOfWork(factory, router, new NoRetryPolicy(), null, [], slow, fallback);
    }

    private sealed class DelegateConnectionFactory(Func<IDbConnection> factory) : IConnectionFactory
    {
        public bool HasReplica => false;
        public IDbConnection Create(ConnectionRole role = ConnectionRole.Primary) => factory();
    }

    private sealed class SimpleRouter : IConnectionRouter
    {
        public ConnectionRole Resolve(CommandSpec cmd) => ConnectionRole.Primary;
    }

    private sealed class NoopGuard : ISqlGuard
    {
        public void Validate(CommandSpec command) { }
    }
}
