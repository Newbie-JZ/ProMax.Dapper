namespace Dapper.ProMax.Abstractions;

/// <summary>
/// 事务作用域：最外层提交/回滚真实事务，内层提交/回滚保存点。
/// </summary>
public interface IUnitOfWorkScope : IAsyncDisposable
{
    /// <summary>提交当前层；内层只释放保存点，外层真正提交并把回调交给宿主。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>提交完成。</returns>
    Task CommitAsync(CancellationToken ct = default);

    /// <summary>回滚当前层；内层回滚到保存点，外层整体回滚并丢弃回调。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>回滚完成。</returns>
    Task RollbackAsync(CancellationToken ct = default);
}
