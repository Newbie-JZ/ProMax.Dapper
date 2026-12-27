using System.Data;
using System.Data.Common;
using System.Diagnostics;
using ProMax.Dapper.Abstractions;

namespace ProMax.Dapper.Session;

/// <summary>
/// 事务作用域实现：根层提交真实事务，内层操作保存点，回调只在根提交成功后执行。
/// </summary>
public sealed class UnitOfWorkScope : IUnitOfWorkScope
{
    private readonly SessionFrame _frame;
    private readonly bool _isRoot;
    private readonly string? _savepointName;
    private readonly SessionFrame? _restoreFrame;
    private readonly string _database;
    private bool _completed;

    internal UnitOfWorkScope(
        SessionFrame frame,
        bool isRoot,
        string? savepointName,
        SessionFrame? restoreFrame,
        string? database = null)
    {
        _frame = frame;
        _isRoot = isRoot;
        _savepointName = savepointName;
        _restoreFrame = restoreFrame;
        _database = database ?? AmbientSessionContext.DefaultDatabase;
    }

    /// <inheritdoc />
    public async Task CommitAsync(CancellationToken ct = default)
    {
        ThrowIfCompleted();
        if (_savepointName is not null)
        {
            await _frame.Savepoints.ReleaseAsync(_savepointName, ct).ConfigureAwait(false);
            await HandOffCallbacksAsync(ct).ConfigureAwait(false);
        }
        else if (_isRoot)
        {
            if (_frame.Session.Transaction is DbTransaction dbTransaction)
            {
                await dbTransaction.CommitAsync(ct).ConfigureAwait(false);
            }
            else
            {
                _frame.Session.Transaction?.Commit();
            }
            await RunCallbacksAsync(ct).ConfigureAwait(false);
        }
        else
        {
            await HandOffCallbacksAsync(ct).ConfigureAwait(false);
        }
        _completed = true;
    }

    /// <inheritdoc />
    public async Task RollbackAsync(CancellationToken ct = default)
    {
        ThrowIfCompleted();
        if (_savepointName is not null)
        {
            await _frame.Savepoints.RollbackToAsync(_savepointName, ct).ConfigureAwait(false);
        }
        else if (_isRoot && _frame.Session.Transaction is DbTransaction dbTransaction)
        {
            await dbTransaction.RollbackAsync(ct).ConfigureAwait(false);
        }
        else
        {
            _frame.Session.Transaction?.Rollback();
        }
        _frame.AfterCommit.Clear();
        _completed = true;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        // AsyncLocal 的赋值必须在同步段完成，否则异步方法返回时执行上下文回退，外层会看到陈旧帧。
        AmbientSessionContext.Set(_database, _restoreFrame);
        return _frame.OwnsSession ? DisposeOwnedAsync() : DisposeBorrowedAsync();
    }

    private async ValueTask DisposeOwnedAsync()
    {
        if (!_completed)
        {
            await TryRollbackAsync().ConfigureAwait(false);
        }
        await _frame.Session.DisposeAsync().ConfigureAwait(false);
    }

    private async ValueTask DisposeBorrowedAsync()
    {
        if (_completed) return;
        await TryRollbackAsync().ConfigureAwait(false);
    }

    private async Task TryRollbackAsync()
    {
        try
        {
            await RollbackAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Trace.TraceWarning($"ProMax.Dapper 作用域释放时自动回滚失败：{ex.Message}");
        }
    }

    private async Task HandOffCallbacksAsync(CancellationToken ct)
    {
        var parent = _frame.Parent;
        if (parent is null)
        {
            await RunCallbacksAsync(ct).ConfigureAwait(false);
            return;
        }
        foreach (var callback in _frame.AfterCommit)
        {
            parent.AfterCommit.Add(callback);
        }
        _frame.AfterCommit.Clear();
    }

    private async Task RunCallbacksAsync(CancellationToken ct)
    {
        foreach (var callback in _frame.AfterCommit)
        {
            try
            {
                await callback(ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // 提交已成功：副作用失败只记日志，不把业务结果翻成失败。
                Trace.TraceWarning($"ProMax.Dapper 提交后回调执行失败：{ex.Message}");
            }
        }
        _frame.AfterCommit.Clear();
    }

    private void ThrowIfCompleted()
    {
        if (_completed) throw new InvalidOperationException("事务作用域已结束，不能重复提交或回滚。");
    }
}
