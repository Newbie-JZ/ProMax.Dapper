using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Caching;
using ProMax.Dapper.Observability;
using ProMax.Dapper.Transactions;

namespace ProMax.Dapper.Session;

/// <summary>
/// 工作单元实现：AsyncLocal 环境上下文 + 保存点 + 整单元重试 + 提交后回调。
/// </summary>
public sealed class UnitOfWork : IUnitOfWork
{
    private readonly IConnectionFactory _factory;
    private readonly IConnectionRouter _router;
    private readonly IRetryPolicy _retry;
    private readonly IQueryCache? _cache;
    private readonly IReadOnlyList<ISqlInterceptor> _interceptors;
    private readonly SlowQueryOptions _slowOptions;
    private readonly IDbSession _fallbackSession;
    private readonly string _database;

    /// <summary>创建工作单元。</summary>
    /// <param name="factory">连接工厂。</param>
    /// <param name="router">连接路由器。</param>
    /// <param name="retry">整单元重试策略。</param>
    /// <param name="cache">查询缓存。</param>
    /// <param name="interceptors">SQL 拦截器。</param>
    /// <param name="slowOptions">慢查询选项。</param>
    /// <param name="fallbackSession">无环境事务时使用的非事务会话。</param>
    /// <param name="database">数据库标识；为空表示默认库（保持单库兼容）。</param>
    public UnitOfWork(
        IConnectionFactory factory,
        IConnectionRouter router,
        IRetryPolicy retry,
        IQueryCache? cache,
        IReadOnlyList<ISqlInterceptor> interceptors,
        SlowQueryOptions slowOptions,
        IDbSession fallbackSession,
        DatabaseIdentity? database = null)
    {
        _factory = factory;
        _router = router;
        _retry = retry;
        _cache = cache;
        _interceptors = interceptors;
        _slowOptions = slowOptions;
        _fallbackSession = fallbackSession;
        _database = database?.Name ?? AmbientSessionContext.DefaultDatabase;
    }

    /// <inheritdoc />
    public IDbSession Current => AmbientSessionContext.Get(_database)?.Session ?? _fallbackSession;

    /// <inheritdoc />
    public IUnitOfWorkScope Begin(TransactionOptions? options = null)
    {
        var option = options ?? new TransactionOptions();
        var ambient = AmbientSessionContext.Get(_database);
        var action = PropagationResolver.Resolve(option.Propagation, ambient is not null);

        switch (action)
        {
            case PropagationAction.Reject:
                throw new InvalidOperationException(
                    $"传播行为 {option.Propagation} 与当前事务状态不兼容（hasAmbient={ambient is not null}）。");

            case PropagationAction.StartNew:
                return StartNewScope(option.IsolationLevel, ambient);

            case PropagationAction.Join when ambient is not null && ambient.Session.HasAmbientTransaction:
            case PropagationAction.Nested:
                {
                    if (ambient is null) throw new InvalidOperationException("Nested 传播要求存在环境事务。");
                    var name = ambient.Savepoints.Push();
                    var frame = new SessionFrame(ambient.Session, ambient.Savepoints, ambient, ownsSession: false);
                    AmbientSessionContext.Set(_database, frame);
                    return new UnitOfWorkScope(frame, isRoot: false, savepointName: name, restoreFrame: ambient, _database);
                }

            case PropagationAction.Join when ambient is not null:
                {
                    // 外层帧无事务：共享会话，不建保存点；回调交回外层。
                    var frame = new SessionFrame(ambient.Session, ambient.Savepoints, ambient, ownsSession: false);
                    AmbientSessionContext.Set(_database, frame);
                    return new UnitOfWorkScope(frame, isRoot: false, savepointName: null, restoreFrame: ambient, _database);
                }

            case PropagationAction.Suspend:
            case PropagationAction.Skip:
                {
                    var connection = _factory.Create();
                    var session = new DbSession(
                        connection, null, _factory, _router, _cache, _interceptors, _slowOptions,
                        ownsConnection: true, ownsTransaction: false);
                    var frame = new SessionFrame(session, new SavepointStack(connection, null), null, ownsSession: true);
                    AmbientSessionContext.Set(_database, frame);
                    return new UnitOfWorkScope(
                        frame, isRoot: true, savepointName: null,
                        restoreFrame: action == PropagationAction.Suspend ? ambient : null, database: _database);
                }

            default:
                throw new InvalidOperationException($"无法处理传播动作 {action}。");
        }
    }

    /// <inheritdoc />
    public async Task<TResult> InTransactionAsync<TResult>(
        Func<Task<TResult>> work, TransactionOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        var option = options ?? new TransactionOptions();
        using var timeoutSource = option.Timeout is { } timeout && timeout > TimeSpan.Zero
            ? CancellationTokenSource.CreateLinkedTokenSource(ct)
            : null;
        if (timeoutSource is not null && option.Timeout is { } configured)
        {
            timeoutSource.CancelAfter(configured);
        }
        var effectiveToken = timeoutSource?.Token ?? ct;

        return await _retry.ExecuteAsync(async () =>
        {
            var scope = Begin(option);
            try
            {
                var result = await work().ConfigureAwait(false);
                await scope.CommitAsync(effectiveToken).ConfigureAwait(false);
                return result;
            }
            catch
            {
                await scope.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                throw;
            }
            finally
            {
                await scope.DisposeAsync().ConfigureAwait(false);
            }
        }, effectiveToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task AfterCommitAsync(Func<CancellationToken, Task> callback, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var frame = AmbientSessionContext.Get(_database);
        if (frame is null)
        {
            await callback(ct).ConfigureAwait(false);
            return;
        }
        frame.AfterCommit.Add(callback);
    }

    /// <inheritdoc />
    /// <summary>同步释放兜底会话（兼容 DI 容器同步 Dispose）。</summary>
    public void Dispose() => _fallbackSession.DisposeAsync().AsTask().GetAwaiter().GetResult();

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _fallbackSession.DisposeAsync();

    private IUnitOfWorkScope StartNewScope(System.Data.IsolationLevel isolationLevel, SessionFrame? suspended)
    {
        var connection = _factory.Create();
        connection.Open();
        System.Data.IDbTransaction transaction;
        try
        {
            transaction = connection.BeginTransaction(isolationLevel);
        }
        catch
        {
            connection.Dispose();
            throw;
        }
        var session = new DbSession(
            connection, transaction, _factory, _router, _cache, _interceptors, _slowOptions,
            ownsConnection: true, ownsTransaction: true);
        var frame = new SessionFrame(session, new SavepointStack(connection, transaction), null, ownsSession: true);
        AmbientSessionContext.Set(_database, frame);
        return new UnitOfWorkScope(frame, isRoot: true, savepointName: null, restoreFrame: suspended, _database);
    }
}
