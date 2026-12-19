using System.Data;
using System.Diagnostics.CodeAnalysis;
using Dapper.ProMax.Abstractions;

namespace Dapper.ProMax.UnitTests;

/// <summary>记录 SQL 语句的轻量 ADO.NET 替身。</summary>
internal sealed class RecordingConnection : IDbConnection
{
    public List<string> Statements { get; } = new();
    [AllowNull]
    public string ConnectionString { get; set; } = "fake";
    public int ConnectionTimeout => 30;
    public string Database => "fake";
    public ConnectionState State { get; private set; } = ConnectionState.Closed;
    public IDbTransaction? CurrentTransaction { get; private set; }
    public void Open() => State = ConnectionState.Open;
    public void Close() => State = ConnectionState.Closed;
    public void Dispose() => State = ConnectionState.Closed;
    public void ChangeDatabase(string databaseName) { }
    public IDbTransaction BeginTransaction() => BeginTransaction(IsolationLevel.ReadCommitted);
    public IDbTransaction BeginTransaction(IsolationLevel isolationLevel)
    {
        CurrentTransaction = new RecordingTransaction(this, isolationLevel);
        return CurrentTransaction;
    }
    public IDbCommand CreateCommand() => new RecordingCommand(this);
}

internal sealed class RecordingTransaction : IDbTransaction
{
    public RecordingTransaction(IDbConnection connection, IsolationLevel isolationLevel)
    {
        Connection = connection;
        IsolationLevel = isolationLevel;
    }
    public IDbConnection Connection { get; }
    public IsolationLevel IsolationLevel { get; }
    public void Commit() { }
    public void Rollback() { }
    public void Dispose() { }
}

internal sealed class RecordingCommand : IDbCommand
{
    private readonly RecordingConnection _connection;
    public RecordingCommand(RecordingConnection connection) => _connection = connection;
    public List<(string Sql, IDbTransaction? Tx)> Executed => _connection.Statements.Count == 0
        ? new List<(string, IDbTransaction?)>()
        : _connection.Statements.Select(s => (s, (IDbTransaction?)null)).ToList();
    [AllowNull]
    public string CommandText { get; set; } = string.Empty;
    public int CommandTimeout { get; set; }
    public CommandType CommandType { get; set; } = CommandType.Text;
    public IDbConnection? Connection { get; set; }
    public IDataParameterCollection Parameters { get; } = new FakeParameterCollection();
    public IDbTransaction? Transaction { get; set; }
    public UpdateRowSource UpdatedRowSource { get; set; }
    public void Cancel() { }
    public IDbDataParameter CreateParameter() => throw new NotSupportedException();
    public int ExecuteNonQuery() { _connection.Statements.Add(CommandText); return 1; }
    public IDataReader ExecuteReader() => throw new NotSupportedException();
    public IDataReader ExecuteReader(CommandBehavior behavior) => throw new NotSupportedException();
    public object? ExecuteScalar() => throw new NotSupportedException();
    public void Prepare() { }
    public void Dispose() { }
    IDbDataParameter IDbCommand.CreateParameter() => throw new NotSupportedException();
}

internal sealed class FakeParameterCollection : List<object>, IDataParameterCollection
{
    public bool IsFixedSize => false;
    public bool IsSynchronized => false;
    public object SyncRoot => this;
    public bool Contains(string parameterName) => false;
    public int IndexOf(string parameterName) => -1;
    public void RemoveAt(string parameterName) { }
    public object this[string parameterName] { get => null!; set { } }
}

/// <summary>捕获 CommandSpec 的会话替身。</summary>
internal sealed class FakeSession : IDbSession, ISessionConnectionAccessor
{
    public List<CommandSpec> Commands { get; } = new();
    /// <summary>ExecuteAsync 调用序号（从 0 起）等于该值时抛异常，用于验证 finally 清理。</summary>
    public int ThrowOnExecuteIndex { get; set; } = -1;
    public IDbConnection Connection { get; } = new RecordingConnection();
    public IDbTransaction? Transaction => null;
    public void ForcePrimaryOnce() { }
    public int ExecuteResult { get; set; } = 1;
    public bool HasAmbientTransaction => false;
    public Task<IReadOnlyList<T>> QueryAsync<T>(CommandSpec cmd, CancellationToken ct = default)
    {
        Commands.Add(cmd);
        return Task.FromResult<IReadOnlyList<T>>(Array.Empty<T>());
    }
    public Task<T?> QueryFirstOrDefaultAsync<T>(CommandSpec cmd, CancellationToken ct = default)
    {
        Commands.Add(cmd);
        return Task.FromResult<T?>(default);
    }
    public Task<int> ExecuteAsync(CommandSpec cmd, CancellationToken ct = default)
    {
        var index = Commands.Count;
        Commands.Add(cmd);
        if (index == ThrowOnExecuteIndex)
        {
            throw new InvalidOperationException("injected failure");
        }
        return Task.FromResult(ExecuteResult);
    }
    public Task<TResult> ExecuteScalarAsync<TResult>(CommandSpec cmd, CancellationToken ct = default)
    {
        Commands.Add(cmd);
        return Task.FromResult((TResult)Convert.ChangeType(ExecuteResult, typeof(TResult)));
    }
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

/// <summary>可观测的事务作用域替身。</summary>
internal sealed class FakeScope : IUnitOfWorkScope
{
    public int Commits { get; private set; }
    public int Rollbacks { get; private set; }
    public bool Disposed { get; private set; }
    public Task CommitAsync(CancellationToken ct = default) { Commits++; return Task.CompletedTask; }
    public Task RollbackAsync(CancellationToken ct = default) { Rollbacks++; return Task.CompletedTask; }
    public ValueTask DisposeAsync() { Disposed = true; return ValueTask.CompletedTask; }
}

/// <summary>工作单元替身，按调用顺序返回作用域。</summary>
internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public List<FakeScope> Scopes { get; } = new();
    public List<Func<CancellationToken, Task>> Callbacks { get; } = new();
    public IDbSession Current => new FakeSession();
    public IUnitOfWorkScope Begin(TransactionOptions? options = null)
    {
        var scope = new FakeScope();
        Scopes.Add(scope);
        return scope;
    }
    public async Task<TResult> InTransactionAsync<TResult>(
        Func<Task<TResult>> work, TransactionOptions? options = null, CancellationToken ct = default) => await work();
    public async Task AfterCommitAsync(Func<CancellationToken, Task> callback, CancellationToken ct = default)
    {
        Callbacks.Add(callback);
        await Task.CompletedTask;
    }
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
