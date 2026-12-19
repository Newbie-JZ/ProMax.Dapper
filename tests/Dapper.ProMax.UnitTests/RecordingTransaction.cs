using System.Data;
using System.Diagnostics.CodeAnalysis;
using Dapper.ProMax.Abstractions;

namespace Dapper.ProMax.UnitTests;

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
