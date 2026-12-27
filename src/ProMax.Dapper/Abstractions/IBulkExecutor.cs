using ProMax.Dapper.Bulk;

namespace ProMax.Dapper.Abstractions;

/// <summary>
/// MySQL 批量执行器：多值 INSERT / LOAD DATA / 暂存表合并三种路径的统一入口。
/// </summary>
public interface IBulkExecutor
{
    /// <summary>批量插入。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <param name="rows">待插入行。</param>
    /// <param name="options">批量选项。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>受影响行数。</returns>
    Task<int> BulkInsertAsync<T>(IReadOnlyList<T> rows, BulkOptions? options = null, CancellationToken ct = default);

    /// <summary>批量 Upsert（暂存表 + ON DUPLICATE KEY UPDATE）。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <param name="rows">待写入行。</param>
    /// <param name="options">批量选项。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>受影响行数。</returns>
    Task<int> BulkUpsertAsync<T>(IReadOnlyList<T> rows, BulkOptions? options = null, CancellationToken ct = default);

    /// <summary>按主键批量更新指定列。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <param name="rows">待更新行。</param>
    /// <param name="columns">要更新的列名（实体属性名 or 列名）。</param>
    /// <param name="options">批量选项。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>受影响行数。</returns>
    Task<int> BulkUpdateAsync<T>(IReadOnlyList<T> rows, string[] columns, BulkOptions? options = null, CancellationToken ct = default);

    /// <summary>按主键批量删除。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <param name="keys">主键值集合。</param>
    /// <param name="options">批量选项。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>受影响行数。</returns>
    Task<int> BulkDeleteByKeyAsync<T>(IReadOnlyList<object> keys, BulkOptions? options = null, CancellationToken ct = default);
}
