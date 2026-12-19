using System.Data;
using System.Diagnostics.CodeAnalysis;
using Dapper.ProMax.Abstractions;

namespace Dapper.ProMax.UnitTests;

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
