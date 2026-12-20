using System.Data;
using System.Data.Common;
using System.Diagnostics;
using Dapper;
using Dapper.ProMax.Abstractions;
using Dapper.ProMax.Caching;
using Dapper.ProMax.Guard;
using Dapper.ProMax.Observability;

namespace Dapper.ProMax.Session;

/// <summary>
/// 会话实现：连接 + 事务 + 保存点栈 + 拦截器 + 查询缓存。
/// </summary>
public sealed class DbSession : IDbSession, ISessionConnectionAccessor
{
    private readonly IDbConnection _connection;
    private readonly IDbTransaction? _transaction;
    private readonly SavepointStack _savepoints;
    private readonly IConnectionFactory _factory;
    private readonly IConnectionRouter _router;
    private readonly IQueryCache? _cache;
    private readonly IReadOnlyList<ISqlInterceptor> _interceptors;
    private readonly SlowQueryOptions _slowOptions;
    private readonly ISqlGuard? _guard;
    private readonly bool _ownsConnection;
    private readonly bool _ownsTransaction;
    private readonly IdleProbeOptions? _idleProbe;
    private readonly Observability.IConnectionLeaseTracker? _leaseTracker;
    private long _lastUseTicks = Stopwatch.GetTimestamp();
    private bool _forcePrimaryOnce;
    private bool _disposed;

    /// <summary>创建会话。</summary>
    /// <param name="connection">物理连接。</param>
    /// <param name="transaction">当前事务；可为空。</param>
    /// <param name="factory">连接工厂。</param>
    /// <param name="router">连接路由器。</param>
    /// <param name="cache">查询缓存；可为空（单元测试可省略）。</param>
    /// <param name="interceptors">SQL 拦截器。</param>
    /// <param name="slowOptions">慢查询选项。</param>
    /// <param name="ownsConnection">是否由本会话释放连接。</param>
    /// <param name="ownsTransaction">是否由本会话释放事务。</param>
    /// <param name="guard">SQL 安全门禁；可为空。</param>
    /// <param name="idleProbe">空闲探活配置；为空表示不探活。</param>
    /// <param name="leaseTracker">连接借出跟踪器；为空表示不跟踪。</param>
    public DbSession(
        IDbConnection connection,
        IDbTransaction? transaction,
        IConnectionFactory factory,
        IConnectionRouter router,
        IQueryCache? cache,
        IReadOnlyList<ISqlInterceptor> interceptors,
        SlowQueryOptions slowOptions,
        bool ownsConnection = true,
        bool ownsTransaction = false,
        ISqlGuard? guard = null,
        IdleProbeOptions? idleProbe = null,
        Observability.IConnectionLeaseTracker? leaseTracker = null)
    {
        _connection = connection;
        _transaction = transaction;
        _savepoints = new SavepointStack(connection, transaction);
        _factory = factory;
        _router = router;
        _cache = cache;
        _interceptors = interceptors;
        _slowOptions = slowOptions;
        _guard = guard;
        _ownsConnection = ownsConnection;
        _ownsTransaction = ownsTransaction;
        _idleProbe = idleProbe is { Enabled: true } ? idleProbe : null;
        _leaseTracker = leaseTracker;
        _leaseTracker?.Track(this);
    }

    /// <inheritdoc />
    public bool HasAmbientTransaction => _transaction is not null;

    /// <summary>当前保存点栈（供作用域使用）。</summary>
    internal SavepointStack Savepoints => _savepoints;

    /// <inheritdoc />
    public IDbConnection Connection => _connection;

    /// <inheritdoc />
    public IDbTransaction? Transaction => _transaction;

    /// <inheritdoc />
    public void ForcePrimaryOnce() => _forcePrimaryOnce = true;

    /// <inheritdoc />
    public async Task<IReadOnlyList<T>> QueryAsync<T>(CommandSpec cmd, CancellationToken ct = default)
    {
        ThrowIfDisposed();
        // 显式 CacheSpec 优先；否则读取 [Cacheable] 声明式上下文（方法级标注自动生效）。
        var spec = cmd.Cache ?? CacheableContext.Current;
        if (spec is { Bypass: false } && _cache is not null)
        {
            var key = CacheKeyBuilder.Build(cmd);
            // 用具体 List<T> 作为缓存值类型：System.Text.Json 反序列化接口类型容易踩兼容性坑。
            var cached = await _cache.GetOrCreateAsync<List<T>>(
                key, async token => (await QueryCoreAsync<T>(cmd, token).ConfigureAwait(false)).ToList(), spec, ct)
                .ConfigureAwait(false);
            return (IReadOnlyList<T>?)cached ?? Array.Empty<T>();
        }
        return await QueryCoreAsync<T>(cmd, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<T?> QueryFirstOrDefaultAsync<T>(CommandSpec cmd, CancellationToken ct = default)
    {
        ThrowIfDisposed();
        // 显式 CacheSpec 优先；否则读取 [Cacheable] 声明式上下文（方法级标注自动生效）。
        var spec = cmd.Cache ?? CacheableContext.Current;
        if (spec is { Bypass: false } && _cache is not null)
        {
            var key = CacheKeyBuilder.Build(cmd);
            return await _cache.GetOrCreateAsync<T?>(
                key, token => QueryFirstCoreAsync<T>(cmd, token), spec, ct).ConfigureAwait(false);
        }
        return await QueryFirstCoreAsync<T>(cmd, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<int> ExecuteAsync(CommandSpec cmd, CancellationToken ct = default)
    {
        ThrowIfDisposed();
        _guard?.Validate(cmd);
        return await InterceptAsync(cmd, async () =>
        {
            var (connection, temporary, transaction) = await AcquireAsync(cmd, ct).ConfigureAwait(false);
            try
            {
                var definition = BuildDefinition(cmd, transaction, ct);
                return await connection.ExecuteAsync(definition).ConfigureAwait(false);
            }
            finally
            {
                temporary?.Dispose();
            }
        }, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<TResult> ExecuteScalarAsync<TResult>(CommandSpec cmd, CancellationToken ct = default)
    {
        ThrowIfDisposed();
        _guard?.Validate(cmd);
        return await InterceptAsync<TResult>(cmd, async () =>
        {
            var (connection, temporary, transaction) = await AcquireAsync(cmd, ct).ConfigureAwait(false);
            try
            {
                var definition = BuildDefinition(cmd, transaction, ct);
                var scalar = await connection.ExecuteScalarAsync<TResult>(definition).ConfigureAwait(false);
                return scalar!;
            }
            finally
            {
                temporary?.Dispose();
            }
        }, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        _leaseTracker?.Untrack(this);
        if (_ownsTransaction && _transaction is not null)
        {
            if (_transaction is DbTransaction dbTransaction)
            {
                await dbTransaction.DisposeAsync().ConfigureAwait(false);
            }
            else
            {
                _transaction.Dispose();
            }
        }
        if (_ownsConnection)
        {
            if (_connection is DbConnection dbConnection)
            {
                await dbConnection.DisposeAsync().ConfigureAwait(false);
            }
            else
            {
                _connection.Dispose();
            }
        }
    }

    private async Task<IReadOnlyList<T>> QueryCoreAsync<T>(CommandSpec cmd, CancellationToken ct)
    {
        return await InterceptAsync(cmd, async () =>
        {
            var (connection, temporary, transaction) = await AcquireAsync(cmd, ct).ConfigureAwait(false);
            try
            {
                var definition = BuildDefinition(cmd, transaction, ct);
                var rows = await connection.QueryAsync<T>(definition).ConfigureAwait(false);
                return (IReadOnlyList<T>)rows.ToList();
            }
            finally
            {
                temporary?.Dispose();
            }
        }, ct).ConfigureAwait(false);
    }

    private async Task<T?> QueryFirstCoreAsync<T>(CommandSpec cmd, CancellationToken ct)
    {
        return await InterceptAsync(cmd, async () =>
        {
            var (connection, temporary, transaction) = await AcquireAsync(cmd, ct).ConfigureAwait(false);
            try
            {
                var definition = BuildDefinition(cmd, transaction, ct);
                return await connection.QueryFirstOrDefaultAsync<T>(definition).ConfigureAwait(false);
            }
            finally
            {
                temporary?.Dispose();
            }
        }, ct).ConfigureAwait(false);
    }

    private async Task<(IDbConnection Connection, IDbConnection? Temporary, IDbTransaction? Transaction)> AcquireAsync(
        CommandSpec cmd, CancellationToken ct)
    {
        if (_forcePrimaryOnce)
        {
            _forcePrimaryOnce = false;
        }
        else if (_transaction is null && _factory.HasReplica &&
                 _router.Resolve(cmd) == ConnectionRole.Replica)
        {
            var replica = _factory.Create(ConnectionRole.Replica);
            await EnsureOpenAsync(replica, ct).ConfigureAwait(false);
            return (replica, replica, null);
        }
        await EnsureOpenAsync(_connection, ct).ConfigureAwait(false);
        if (_transaction is null && _idleProbe is not null)
        {
            await ProbeIfIdleAsync(_connection, ct).ConfigureAwait(false);
        }
        _lastUseTicks = Stopwatch.GetTimestamp();
        return (_connection, null, _transaction);
    }

    private async Task ProbeIfIdleAsync(IDbConnection connection, CancellationToken ct)
    {
        var idleSeconds = (Stopwatch.GetTimestamp() - _lastUseTicks) / (double)Stopwatch.Frequency;
        if (idleSeconds < _idleProbe!.IdleSeconds) return;
        try
        {
            if (connection is DbConnection dbConnection)
            {
                await using var command = dbConnection.CreateCommand();
                command.CommandText = _idleProbe.ProbeSql;
                command.Transaction = null;
                await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
            }
            else
            {
                using var command = connection.CreateCommand();
                command.CommandText = _idleProbe.ProbeSql;
                command.ExecuteScalar();
            }
        }
        catch (Exception ex)
        {
            // 中立并发异常：整单元重试可识别并重开新连接；非事务读则直接冒泡给调用方。
            throw new Guard.StorageConcurrencyException(
                "空闲连接探活失败，连接可能已被服务端断开；请重试或重建会话。", ex);
        }
    }

    private static async Task EnsureOpenAsync(IDbConnection connection, CancellationToken ct)
    {
        if (connection.State == ConnectionState.Open) return;
        if (connection is DbConnection dbConnection)
        {
            await dbConnection.OpenAsync(ct).ConfigureAwait(false);
        }
        else
        {
            ct.ThrowIfCancellationRequested();
            connection.Open();
        }
    }

    private CommandDefinition BuildDefinition(CommandSpec cmd, IDbTransaction? transaction, CancellationToken ct)
    {
        var timeout = cmd.Timeout is { } value ? (int)Math.Ceiling(value.TotalSeconds) : (int?)null;
        ct.ThrowIfCancellationRequested();
        return new CommandDefinition(
            commandText: cmd.Sql,
            parameters: cmd.Parameters,
            transaction: transaction,
            commandTimeout: timeout,
            commandType: CommandType.Text,
            cancellationToken: ct);
    }

    private async Task<TResult> InterceptAsync<TResult>(CommandSpec cmd, Func<Task<TResult>> core, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        Exception? error = null;
        foreach (var interceptor in _interceptors)
        {
            await interceptor.BeforeExecuteAsync(cmd, ct).ConfigureAwait(false);
        }
        try
        {
            return await core().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            error = ex;
            throw;
        }
        finally
        {
            watch.Stop();
            foreach (var interceptor in _interceptors)
            {
                try
                {
                    await interceptor.AfterExecuteAsync(cmd, watch.Elapsed, error, CancellationToken.None)
                        .ConfigureAwait(false);
                }
                catch
                {
                    // 拦截器是观测面：自身异常不得改变业务结果。
                }
            }
            // 慢查询日志由 ProfiledDbCommand 装饰器统一输出，避免同一条 SQL 记两遍。
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(DbSession));
    }
}
