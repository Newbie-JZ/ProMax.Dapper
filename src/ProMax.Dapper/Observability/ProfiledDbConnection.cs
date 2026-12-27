using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;

namespace ProMax.Dapper.Observability;

/// <summary>
/// 连接装饰器：创建带慢查询埋点的命令，其余成员委托给内层连接。
/// </summary>
public sealed class ProfiledDbConnection : DbConnection
{
    private readonly IDbConnection _inner;
    private readonly SlowQueryOptions _options;
    private readonly ISlowQuerySink _sink;

    /// <summary>创建连接装饰器。</summary>
    /// <param name="inner">物理连接。</param>
    /// <param name="options">慢查询选项。</param>
    /// <param name="sink">观测输出口。</param>
    public ProfiledDbConnection(IDbConnection inner, SlowQueryOptions options, ISlowQuerySink sink)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _options = options;
        _sink = sink;
    }

    /// <summary>内层物理连接（批量 LOAD DATA 需要具体类型时取用）。</summary>
    public IDbConnection Inner => _inner;

    /// <inheritdoc />
    [AllowNull]
    public override string ConnectionString
    {
        get => _inner.ConnectionString;
        set => _inner.ConnectionString = value;
    }

    /// <inheritdoc />
    public override string Database => _inner.Database;

    /// <inheritdoc />
    public override string DataSource => (_inner as DbConnection)?.DataSource ?? string.Empty;

    /// <inheritdoc />
    public override string ServerVersion => (_inner as DbConnection)?.ServerVersion ?? string.Empty;

    /// <inheritdoc />
    public override ConnectionState State => _inner.State;

    /// <inheritdoc />
    public override void ChangeDatabase(string databaseName) => _inner.ChangeDatabase(databaseName);

    /// <inheritdoc />
    public override void Open() => _inner.Open();

    /// <inheritdoc />
    public override async Task OpenAsync(CancellationToken cancellationToken)
    {
        if (_inner is DbConnection dbConnection)
        {
            await dbConnection.OpenAsync(cancellationToken).ConfigureAwait(false);
        }
        else
        {
            cancellationToken.ThrowIfCancellationRequested();
            _inner.Open();
        }
    }

    /// <inheritdoc />
    public override void Close() => _inner.Close();

    /// <inheritdoc />
    public override async Task CloseAsync()
    {
        if (_inner is DbConnection dbConnection)
        {
            await dbConnection.CloseAsync().ConfigureAwait(false);
        }
        else
        {
            _inner.Close();
        }
    }

    /// <inheritdoc />
    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) =>
        _inner.BeginTransaction(isolationLevel) as DbTransaction
        ?? throw new InvalidOperationException("内层连接未返回 DbTransaction。");

    /// <inheritdoc />
    protected override async ValueTask<DbTransaction> BeginDbTransactionAsync(
        IsolationLevel isolationLevel, CancellationToken cancellationToken)
    {
        if (_inner is DbConnection dbConnection)
        {
            return await dbConnection.BeginTransactionAsync(isolationLevel, cancellationToken).ConfigureAwait(false);
        }
        cancellationToken.ThrowIfCancellationRequested();
        return BeginDbTransaction(isolationLevel);
    }

    /// <inheritdoc />
    protected override DbCommand CreateDbCommand()
    {
        if (_inner.CreateCommand() is not DbCommand command)
        {
            throw new InvalidOperationException("内层连接未返回 DbCommand。");
        }
        return new ProfiledDbCommand(command, this, _options, _sink);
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
        if (_inner is DbConnection dbConnection)
        {
            await dbConnection.DisposeAsync().ConfigureAwait(false);
        }
        else
        {
            _inner.Dispose();
        }
        await base.DisposeAsync().ConfigureAwait(false);
    }
}
