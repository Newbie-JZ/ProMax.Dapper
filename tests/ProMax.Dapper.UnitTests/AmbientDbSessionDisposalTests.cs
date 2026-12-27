using System.Data;
using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Session;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.UnitTests;

/// <summary>
/// 缺陷 A 机制对拍：AmbientDbSession 释放转发 fallback、幂等、不触碰环境事务帧、释放后复用抛 ObjectDisposedException。
/// 用中性替身 CountingSession 验证，不依赖真实数据库连接。
/// </summary>
public sealed class AmbientDbSessionDisposalTests
{
    /// <summary>带释放计数的中立会话替身：释放后调用抛 ObjectDisposedException。</summary>
    private sealed class CountingSession : IDbSession
    {
        public int DisposeCount { get; private set; }
        public int DisposeAsyncCount { get; private set; }
        public int TotalDisposals => DisposeCount + DisposeAsyncCount;
        public bool HasAmbientTransaction => false;

        private void ThrowIfDisposed()
        {
            if (TotalDisposals > 0) throw new ObjectDisposedException(nameof(CountingSession));
        }

        public Task<IReadOnlyList<T>> QueryAsync<T>(CommandSpec cmd, CancellationToken ct = default)
        {
            ThrowIfDisposed();
            return Task.FromResult<IReadOnlyList<T>>(Array.Empty<T>());
        }

        public Task<T?> QueryFirstOrDefaultAsync<T>(CommandSpec cmd, CancellationToken ct = default)
        {
            ThrowIfDisposed();
            return Task.FromResult<T?>(default);
        }

        public Task<int> ExecuteAsync(CommandSpec cmd, CancellationToken ct = default)
        {
            ThrowIfDisposed();
            return Task.FromResult(0);
        }

        public Task<TResult> ExecuteScalarAsync<TResult>(CommandSpec cmd, CancellationToken ct = default)
        {
            ThrowIfDisposed();
            return Task.FromResult((TResult)Convert.ChangeType(0, typeof(TResult)));
        }

        public void Dispose() => DisposeCount++;
        public ValueTask DisposeAsync()
        {
            DisposeAsyncCount++;
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>同步 Dispose 调用 fallback 释放一次。</summary>
    [Fact]
    public void Test_DisposeForwardsFallbackDisposeOnce()
    {
        var fallback = new CountingSession();
        var proxy = new AmbientDbSession(fallback);

        proxy.Dispose();

        fallback.DisposeCount.ShouldBe(1);
        fallback.DisposeAsyncCount.ShouldBe(0);
    }

    /// <summary>异步 DisposeAsync 调用 fallback 异步释放一次。</summary>
    [Fact]
    public async Task Test_DisposeAsyncForwardsFallbackDisposeAsyncOnce()
    {
        var fallback = new CountingSession();
        var proxy = new AmbientDbSession(fallback);

        await proxy.DisposeAsync();

        fallback.DisposeAsyncCount.ShouldBe(1);
        fallback.DisposeCount.ShouldBe(0);
    }

    /// <summary>二次调用及 Dispose/DisposeAsync 交替调用时 fallback 释放计数仍为 1。</summary>
    [Fact]
    public async Task Test_RepeatedAndMixedDisposeCallsRemainIdempotent()
    {
        var fallback = new CountingSession();
        var proxy = new AmbientDbSession(fallback);

        proxy.Dispose();
        proxy.Dispose();
        await proxy.DisposeAsync();
        await proxy.DisposeAsync();
        proxy.Dispose();

        fallback.TotalDisposals.ShouldBe(1, "重复与混合释放必须幂等");
    }

    /// <summary>存在环境事务帧时 Dispose 不触碰/不释放 Current 帧会话。</summary>
    [Fact]
    public void Test_DisposeDoesNotTouchAmbientTransactionFrame()
    {
        var fallback = new CountingSession();
        var ambientConnection = new RecordingConnection();
        ambientConnection.Open();
        var ambientSession = new DbSession(ambientConnection, null, null!, null!, null, [],
            new Observability.SlowQueryOptions(), ownsConnection: true, ownsTransaction: false);
        var frame = new SessionFrame(ambientSession, new SavepointStack(ambientConnection, null), null);
        AmbientSessionContext.Current = null;
        AmbientSessionContext.Current = frame;
        try
        {
            var proxy = new AmbientDbSession(fallback);
            proxy.Dispose();

            fallback.TotalDisposals.ShouldBe(1, "fallback 应随代理释放");
            ambientConnection.State.ShouldBe(ConnectionState.Open, "环境事务帧会话不得由代理释放");
            AmbientSessionContext.Current.ShouldBeSameAs(frame, "环境帧仍由 UnitOfWorkScope 清理");
        }
        finally
        {
            AmbientSessionContext.Current = null;
            ambientSession.Dispose();
        }
    }

    /// <summary>作用域结束后复用已释放代理抛 ObjectDisposedException。</summary>
    [Fact]
    public async Task Test_UseAfterDisposeThrowsObjectDisposedException()
    {
        var fallback = new CountingSession();
        var proxy = new AmbientDbSession(fallback);
        proxy.Dispose();

        Should.Throw<ObjectDisposedException>(() =>
            proxy.ExecuteAsync(new CommandSpec("SELECT 1")).GetAwaiter().GetResult());
        await Should.ThrowAsync<ObjectDisposedException>(() =>
            proxy.QueryAsync<int>(new CommandSpec("SELECT 1")));
        Should.Throw<ObjectDisposedException>(() =>
            proxy.ExecuteScalarAsync<int>(new CommandSpec("SELECT 1")).GetAwaiter().GetResult());
    }
}
