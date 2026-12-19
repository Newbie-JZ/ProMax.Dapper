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
