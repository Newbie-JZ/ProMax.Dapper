using System.Data;
using System.Data.Common;
using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Crud;
using ProMax.Dapper.Mapping;

namespace ProMax.Dapper.Mysql;

/// <summary>
/// 暂存表生命周期管理：dpm_stg_{guid} + finally DROP，全程同一会话事务。
/// </summary>
public sealed class StagingTableManager
{
    private readonly IDbSession _session;
    private readonly ISessionConnectionAccessor _accessor;

    /// <summary>创建暂存表管理器。</summary>
    /// <param name="session">当前会话。</param>
    /// <exception cref="InvalidOperationException">会话不支持物理连接访问时抛出。</exception>
    public StagingTableManager(IDbSession session)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _accessor = session as ISessionConnectionAccessor
                    ?? throw new InvalidOperationException("批量执行器需要 ProMax.Dapper 会话实现。");
    }

    /// <summary>创建与目标表同结构的临时暂存表。</summary>
    /// <param name="targetTable">目标表名。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>暂存表名。</returns>
    public async Task<string> CreateAsync(string targetTable, CancellationToken ct = default)
    {
        var staging = $"dpm_stg_{Guid.NewGuid():N}";
        var sql = $"CREATE TEMPORARY TABLE {SqlBuilder.Quote(staging)} LIKE {SqlBuilder.Quote(targetTable)}";
        await ExecuteAsync(sql, ct).ConfigureAwait(false);
        return staging;
    }

    /// <summary>删除暂存表。</summary>
    /// <param name="stagingTable">暂存表名。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>异步完成。</returns>
    public async Task DropAsync(string stagingTable, CancellationToken ct = default)
    {
        await ExecuteAsync($"DROP TEMPORARY TABLE IF EXISTS {SqlBuilder.Quote(stagingTable)}", ct)
            .ConfigureAwait(false);
    }

    /// <summary>暂存表合并到目标表：ON DUPLICATE KEY UPDATE。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="stagingTable">暂存表名。</param>
    /// <param name="columns">参与合并的列。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>受影响行数。</returns>
    public async Task<int> MergeUpsertAsync(
        EntityMetadata metadata,
        string stagingTable,
        IReadOnlyList<ColumnMetadata> columns,
        CancellationToken ct = default)
    {
        var names = string.Join(", ", columns.Select(c => SqlBuilder.Quote(c.ColumnName)));
        var updates = string.Join(", ", columns.Select(c =>
            $"{SqlBuilder.Quote(c.ColumnName)} = VALUES({SqlBuilder.Quote(c.ColumnName)})"));
        var sql = $"INSERT INTO {SqlBuilder.Quote(metadata.TableName)} ({names}) " +
                  $"SELECT {names} FROM {SqlBuilder.Quote(stagingTable)} " +
                  $"ON DUPLICATE KEY UPDATE {updates}";
        return await _session.ExecuteAsync(new CommandSpec(sql), ct).ConfigureAwait(false);
    }

    /// <summary>暂存表按主键合并更新目标表指定列。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="stagingTable">暂存表名。</param>
    /// <param name="columns">要更新的列。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>受影响行数。</returns>
    /// <exception cref="InvalidOperationException">实体无主键时抛出。</exception>
    public async Task<int> MergeUpdateAsync(
        EntityMetadata metadata,
        string stagingTable,
        IReadOnlyList<ColumnMetadata> columns,
        CancellationToken ct = default)
    {
        var key = metadata.PrimaryKey ?? throw new InvalidOperationException("批量更新要求实体有主键。");
        var target = SqlBuilder.Quote(metadata.TableName);
        var staging = SqlBuilder.Quote(stagingTable);
        var sets = string.Join(", ", columns.Select(c =>
            $"{target}.{SqlBuilder.Quote(c.ColumnName)} = {staging}.{SqlBuilder.Quote(c.ColumnName)}"));
        var sql = $"UPDATE {target} INNER JOIN {staging} " +
                  $"ON {target}.{SqlBuilder.Quote(key.ColumnName)} = {staging}.{SqlBuilder.Quote(key.ColumnName)} " +
                  $"SET {sets}";
        return await _session.ExecuteAsync(new CommandSpec(sql), ct).ConfigureAwait(false);
    }

    private async Task ExecuteAsync(string sql, CancellationToken ct)
    {
        var connection = _accessor.Connection;
        if (connection.State != ConnectionState.Open) connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = _accessor.Transaction;
        if (command is DbCommand dbCommand)
        {
            await dbCommand.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
        else
        {
            command.ExecuteNonQuery();
        }
    }
}
