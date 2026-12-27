using System.Data;
using System.Data.Common;
using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Caching;
using ProMax.Dapper.Guard;
using ProMax.Dapper.Observability;
using ProMax.Dapper.Session;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.UnitTests;

/// <summary>会话层空闲连接探活测试。</summary>
public class IdleProbeTests
{
    [Fact]
    public async Task 空闲超阈值时执行探针且成功则正常返回()
    {
        var connection = new ProbeConnection { ProbeSucceeds = true };
        var session = MakeSession(connection, new IdleProbeOptions
        {
            Enabled = true, IdleSeconds = 0, ProbeSql = "SELECT 1"
        });

        await session.ExecuteAsync(new CommandSpec("DELETE FROM t WHERE id = 1"));

        connection.ProbeExecuted.ShouldBeTrue("空闲阈值 0 应每次探活");
        connection.Statements.ShouldContain("SELECT 1");
    }

    [Fact]
    public async Task 探活失败抛中立并发异常以便整单元重试()
    {
        var connection = new ProbeConnection { ProbeSucceeds = false };
        var session = MakeSession(connection, new IdleProbeOptions
        {
            Enabled = true, IdleSeconds = 0, ProbeSql = "SELECT 1"
        });

        var ex = await Should.ThrowAsync<StorageConcurrencyException>(
            () => session.ExecuteAsync(new CommandSpec("DELETE FROM t WHERE id = 1")));
        ex.Message.ShouldContain("探活失败");
        ex.InnerException.ShouldNotBeNull();
    }

    [Fact]
    public async Task 未启用探活时不执行探针()
    {
        var connection = new ProbeConnection { ProbeSucceeds = true };
        var session = MakeSession(connection, new IdleProbeOptions { Enabled = false });

        await session.ExecuteAsync(new CommandSpec("DELETE FROM t WHERE id = 1"));

        connection.ProbeExecuted.ShouldBeFalse();
    }

    [Fact]
    public async Task 事务内连接不执行探活()
    {
        var connection = new ProbeConnection { ProbeSucceeds = true };
        var transaction = connection.BeginTransaction();
        var session = new DbSession(
            connection, transaction, new StubFactory(), new StubRouter(), null, [],
            new SlowQueryOptions(), ownsConnection: false, ownsTransaction: false,
            idleProbe: new IdleProbeOptions { Enabled = true, IdleSeconds = 0 });

        await session.ExecuteAsync(new CommandSpec("DELETE FROM t WHERE id = 1"));

        connection.ProbeExecuted.ShouldBeFalse("事务内由整单元重试兜底，不探活");
    }

    private static DbSession MakeSession(IDbConnection connection, IdleProbeOptions probe) => new(
        connection, null, new StubFactory(), new StubRouter(), new MemoryQueryCache(), [],
        new SlowQueryOptions(), ownsConnection: false, ownsTransaction: false, idleProbe: probe);

    private sealed class StubFactory : IConnectionFactory
    {
        public bool HasReplica => false;
        public IDbConnection Create(ConnectionRole role = ConnectionRole.Primary) => new ProbeConnection();
    }

    private sealed class StubRouter : IConnectionRouter
    {
        public ConnectionRole Resolve(CommandSpec cmd) => ConnectionRole.Primary;
    }

    private sealed class ProbeConnection : DbConnection
    {
        public List<string> Statements { get; } = new();
        public bool ProbeSucceeds { get; set; }
        public bool ProbeExecuted { get; private set; }
        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string ConnectionString { get; set; } = "probe";
        public override string Database => "probe";
        public override string DataSource => "probe";
        public override string ServerVersion => "1.0";
        public override ConnectionState State { get; } = ConnectionState.Open;
        public override void ChangeDatabase(string databaseName) { }
        public override void Close() { }
        public override void Open() { }
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) =>
            new ProbeTransaction(this, isolationLevel);
        protected override DbCommand CreateDbCommand() => new ProbeCommand(this);

        private sealed class ProbeTransaction(ProbeConnection connection, IsolationLevel isolationLevel)
            : DbTransaction
        {
            public override IsolationLevel IsolationLevel => isolationLevel;
            protected override DbConnection DbConnection => connection;
            public override void Commit() { }
            public override void Rollback() { }
        }

        private sealed class ProbeCommand(ProbeConnection owner) : DbCommand
        {
            [System.Diagnostics.CodeAnalysis.AllowNull]
            public override string CommandText { get; set; } = string.Empty;
            public override int CommandTimeout { get; set; }
            public override CommandType CommandType { get; set; } = CommandType.Text;
            public override bool DesignTimeVisible { get; set; }
            public override UpdateRowSource UpdatedRowSource { get; set; }
            protected override DbConnection? DbConnection { get; set; }
            protected override DbParameterCollection DbParameterCollection { get; } = new ProbeParameterCollection();
            protected override DbTransaction? DbTransaction { get; set; }
            public override void Cancel() { }
            public override int ExecuteNonQuery() { owner.Statements.Add(CommandText!); return 1; }
            public override object? ExecuteScalar()
            {
                owner.Statements.Add(CommandText!);
                if (CommandText == "SELECT 1")
                {
                    owner.ProbeExecuted = true;
                    if (!owner.ProbeSucceeds) throw new InvalidOperationException("connection dead");
                }
                return 1;
            }
            public override void Prepare() { }
            protected override DbParameter CreateDbParameter() => throw new NotSupportedException();
            protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) =>
                throw new NotSupportedException();
        }

        private sealed class ProbeParameterCollection : DbParameterCollection
        {
            public override int Count => 0;
            public override object SyncRoot => this;
            public override int Add(object value) => throw new NotSupportedException();
            public override void AddRange(Array values) => throw new NotSupportedException();
            public override void Clear() { }
            public override bool Contains(object value) => false;
            public override bool Contains(string value) => false;
            public override void CopyTo(Array array, int index) { }
            public override System.Collections.IEnumerator GetEnumerator() => Array.Empty<object>().GetEnumerator();
            public override int IndexOf(object value) => -1;
            public override int IndexOf(string parameterName) => -1;
            public override void Insert(int index, object value) => throw new NotSupportedException();
            public override void Remove(object value) { }
            public override void RemoveAt(int index) { }
            public override void RemoveAt(string parameterName) { }
            protected override DbParameter GetParameter(int index) => throw new NotSupportedException();
            protected override DbParameter GetParameter(string parameterName) => throw new NotSupportedException();
            protected override void SetParameter(int index, DbParameter value) => throw new NotSupportedException();
            protected override void SetParameter(string parameterName, DbParameter value) => throw new NotSupportedException();
        }
    }
}
