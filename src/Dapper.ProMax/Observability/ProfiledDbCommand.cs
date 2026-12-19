using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics;

namespace Dapper.ProMax.Observability;

/// <summary>
/// 命令装饰器：拦截 Execute* 与异步方法，超过阈值 Serilog 结构化输出。
/// </summary>
public sealed class ProfiledDbCommand : DbCommand
{
    private readonly DbCommand _inner;
    private readonly SlowQueryOptions _options;
    private readonly ISlowQuerySink _sink;

    /// <summary>创建命令装饰器。</summary>
    /// <param name="inner">物理命令。</param>
    /// <param name="owner">所属装饰连接。</param>
    /// <param name="options">慢查询选项。</param>
    /// <param name="sink">观测输出口。</param>
    public ProfiledDbCommand(
        DbCommand inner,
        ProfiledDbConnection? owner,
        SlowQueryOptions options,
        ISlowQuerySink sink)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        Owner = owner;
        _options = options;
        _sink = sink;
    }

    /// <summary>所属装饰连接。</summary>
    public ProfiledDbConnection? Owner { get; }

    /// <inheritdoc />
    [AllowNull]
    public override string CommandText
    {
        get => _inner.CommandText;
        set => _inner.CommandText = value;
    }

    /// <inheritdoc />
    public override int CommandTimeout
    {
        get => _inner.CommandTimeout;
        set => _inner.CommandTimeout = value;
    }

    /// <inheritdoc />
    public override CommandType CommandType
    {
        get => _inner.CommandType;
        set => _inner.CommandType = value;
    }

    /// <inheritdoc />
    public override UpdateRowSource UpdatedRowSource
    {
        get => _inner.UpdatedRowSource;
        set => _inner.UpdatedRowSource = value;
    }

    /// <inheritdoc />
    public override bool DesignTimeVisible
    {
        get => _inner.DesignTimeVisible;
        set => _inner.DesignTimeVisible = value;
    }

    /// <inheritdoc />
    protected override DbConnection? DbConnection
    {
        get => _inner.Connection;
        set => _inner.Connection = value is ProfiledDbConnection profiled ? profiled.Inner as DbConnection : value;
    }

    /// <inheritdoc />
    protected override DbParameterCollection DbParameterCollection => _inner.Parameters;

    /// <inheritdoc />
    protected override DbTransaction? DbTransaction
    {
        get => _inner.Transaction;
        set => _inner.Transaction = value;
    }

    /// <inheritdoc />
    public override void Cancel() => _inner.Cancel();

    /// <inheritdoc />
    public override void Prepare() => _inner.Prepare();

    /// <inheritdoc />
    protected override DbParameter CreateDbParameter() => _inner.CreateParameter();

    /// <inheritdoc />
    public override int ExecuteNonQuery()
    {
        var watch = Stopwatch.StartNew();
        Exception? error = null;
        try
        {
            return _inner.ExecuteNonQuery();
        }
        catch (Exception ex)
        {
            error = ex;
            throw;
        }
        finally
        {
            Observe(watch, error);
        }
    }

    /// <inheritdoc />
    public override object? ExecuteScalar()
    {
        var watch = Stopwatch.StartNew();
        Exception? error = null;
        try
        {
            return _inner.ExecuteScalar();
        }
        catch (Exception ex)
        {
            error = ex;
            throw;
        }
        finally
        {
            Observe(watch, error);
        }
    }

    /// <inheritdoc />
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
    {
        var watch = Stopwatch.StartNew();
        Exception? error = null;
        try
        {
            return _inner.ExecuteReader(behavior);
        }
        catch (Exception ex)
        {
            error = ex;
            throw;
        }
        finally
        {
            Observe(watch, error);
        }
    }

    /// <inheritdoc />
    public override async Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        Exception? error = null;
        try
        {
            return await _inner.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            error = ex;
            throw;
        }
        finally
        {
            Observe(watch, error);
        }
    }

    /// <inheritdoc />
    public override async Task<object?> ExecuteScalarAsync(CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        Exception? error = null;
        try
        {
            return await _inner.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            error = ex;
            throw;
        }
        finally
        {
            Observe(watch, error);
        }
    }

    /// <inheritdoc />
    protected override async Task<DbDataReader> ExecuteDbDataReaderAsync(
        CommandBehavior behavior, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        Exception? error = null;
        try
        {
            return await _inner.ExecuteReaderAsync(behavior, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            error = ex;
            throw;
        }
        finally
        {
            Observe(watch, error);
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing) _inner.Dispose();
        base.Dispose(disposing);
    }

    /// <inheritdoc />
    public override async ValueTask DisposeAsync()
    {
        await _inner.DisposeAsync().ConfigureAwait(false);
        await base.DisposeAsync().ConfigureAwait(false);
    }

    private void Observe(Stopwatch watch, Exception? error)
    {
        watch.Stop();
        if (_options.Enabled && watch.Elapsed.TotalMilliseconds >= _options.ThresholdMs)
        {
            _sink.Record(CommandText, watch.Elapsed, error, _options);
        }
    }
}
