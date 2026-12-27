using System.Data;
using System.Data.Common;

namespace ProMax.Dapper.Session;

/// <summary>
/// MySQL 保存点栈：名字空间固定为 <c>dpm_sp_N</c>，与业务保存点隔离。
/// </summary>
public sealed class SavepointStack
{
    private readonly IDbConnection _connection;
    private readonly IDbTransaction? _transaction;
    private readonly Stack<string> _names = new();
    private int _counter;

    /// <summary>创建保存点栈。</summary>
    /// <param name="connection">已打开的连接。</param>
    /// <param name="transaction">所处事务；可为空（无事务时语句不执行）。</param>
    public SavepointStack(IDbConnection connection, IDbTransaction? transaction)
    {
        _connection = connection;
        _transaction = transaction;
    }

    /// <summary>当前存活的保存点名（栈顶优先）。</summary>
    public IReadOnlyCollection<string> Names => _names;

    /// <summary>当前存活保存点数量。</summary>
    public int Count => _names.Count;

    /// <summary>压入保存点（同步路径，供 Begin 使用）。</summary>
    /// <returns>保存点名。</returns>
    public string Push()
    {
        var name = $"dpm_sp_{++_counter}";
        Execute($"SAVEPOINT `{name}`");
        _names.Push(name);
        return name;
    }

    /// <summary>压入保存点（异步路径）。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>保存点名。</returns>
    public async Task<string> PushAsync(CancellationToken ct = default)
    {
        var name = $"dpm_sp_{++_counter}";
        await ExecuteAsync($"SAVEPOINT `{name}`", ct).ConfigureAwait(false);
        _names.Push(name);
        return name;
    }

    /// <summary>回滚到保存点并释放它（同步路径）。</summary>
    /// <param name="name">保存点名。</param>
    public void RollbackTo(string name)
    {
        EnsureActive(name);
        Execute($"ROLLBACK TO SAVEPOINT `{name}`");
        Execute($"RELEASE SAVEPOINT `{name}`");
        PopThrough(name);
    }

    /// <summary>回滚到保存点并释放它（异步路径）。</summary>
    /// <param name="name">保存点名。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>异步完成。</returns>
    public async Task RollbackToAsync(string name, CancellationToken ct = default)
    {
        EnsureActive(name);
        await ExecuteAsync($"ROLLBACK TO SAVEPOINT `{name}`", ct).ConfigureAwait(false);
        await ExecuteAsync($"RELEASE SAVEPOINT `{name}`", ct).ConfigureAwait(false);
        PopThrough(name);
    }

    /// <summary>释放保存点（保存其改动，同步路径）。</summary>
    /// <param name="name">保存点名。</param>
    public void Release(string name)
    {
        EnsureActive(name);
        Execute($"RELEASE SAVEPOINT `{name}`");
        PopThrough(name);
    }

    /// <summary>释放保存点（保存其改动，异步路径）。</summary>
    /// <param name="name">保存点名。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>异步完成。</returns>
    public async Task ReleaseAsync(string name, CancellationToken ct = default)
    {
        EnsureActive(name);
        await ExecuteAsync($"RELEASE SAVEPOINT `{name}`", ct).ConfigureAwait(false);
        PopThrough(name);
    }

    private void EnsureActive(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || !_names.Contains(name))
        {
            throw new InvalidOperationException($"保存点 {name} 不存在或已释放。");
        }
    }

    private void PopThrough(string name)
    {
        while (_names.Count > 0)
        {
            var top = _names.Pop();
            if (top == name) break;
        }
    }

    private void Execute(string sql)
    {
        if (_transaction is null) return;
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = _transaction;
        command.ExecuteNonQuery();
    }

    private async Task ExecuteAsync(string sql, CancellationToken ct)
    {
        if (_transaction is null) return;
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = _transaction;
        if (command is DbCommand dbCommand)
        {
            await dbCommand.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
        else
        {
            ct.ThrowIfCancellationRequested();
            command.ExecuteNonQuery();
        }
    }
}
