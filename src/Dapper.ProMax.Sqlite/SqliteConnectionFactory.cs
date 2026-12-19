using System.Data;
using Dapper.ProMax.Abstractions;
using Dapper.ProMax.DependencyInjection;
using Dapper.ProMax.Observability;
using Dapper.ProMax.Session;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace Dapper.ProMax.Sqlite;

/// <summary>
/// SQLite 专项连接工厂：创建 <see cref="SqliteConnection"/> 并在打开后应用调优 PRAGMA。
/// SQLite 无读写副本概念，<see cref="HasReplica"/> 恒为 false；角色参数仅保留接口兼容。
/// </summary>
public sealed class SqliteConnectionFactory : IConnectionFactory
{
    private readonly IOptions<DapperExtensionsOptions> _options;
    private readonly IOptions<SqliteProviderOptions> _tuning;
    private readonly SlowQueryOptions _slowOptions;
    private readonly ISlowQuerySink _sink;

    /// <summary>创建连接工厂。</summary>
    /// <param name="options">注册选项。</param>
    /// <param name="tuning">SQLite 调优选项。</param>
    /// <param name="slowOptions">慢查询运行时选项。</param>
    /// <param name="sink">慢查询输出。</param>
    public SqliteConnectionFactory(
        IOptions<DapperExtensionsOptions> options,
        IOptions<SqliteProviderOptions> tuning,
        SlowQueryOptions slowOptions,
        ISlowQuerySink sink)
    {
        _options = options;
        _tuning = tuning;
        _slowOptions = slowOptions;
        _sink = sink;
    }

    /// <summary>SQLite 不支持读写分离，恒为 false。</summary>
    public bool HasReplica => false;

    /// <inheritdoc />
    public IDbConnection Create(ConnectionRole role = ConnectionRole.Primary)
    {
        var raw = CreateSqlite(role);
        return _slowOptions.Enabled ? new ProfiledDbConnection(raw, _slowOptions, _sink) : raw;
    }

    /// <summary>创建并应用 PRAGMA 的 SQLite 连接。</summary>
    /// <param name="role">连接角色（SQLite 忽略）。</param>
    /// <returns>已打开且已应用 PRAGMA 的连接。</returns>
    public SqliteConnection CreateSqlite(ConnectionRole role = ConnectionRole.Primary)
    {
        var value = _options.Value.ConnectionStrings.Primary;
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException("Dapper.ProMax.Sqlite 未配置数据库连接串（ConnectionStrings.Primary 必填）。");
        }
        var connection = new SqliteConnection(value);
        if (connection.State != ConnectionState.Open) connection.Open();
        ApplyPragmas(connection);
        return connection;
    }

    private void ApplyPragmas(SqliteConnection connection)
    {
        var p = _tuning.Value.Pragmas;
        Execute(connection, $"PRAGMA journal_mode = {ValidateChoice(p.JournalMode, JournalModes, nameof(p.JournalMode))}");
        Execute(connection, $"PRAGMA synchronous = {ValidateChoice(p.Synchronous, SynchronousModes, nameof(p.Synchronous))}");
        Execute(connection, $"PRAGMA busy_timeout = {Math.Max(0, p.BusyTimeoutMs)}");
        Execute(connection, $"PRAGMA foreign_keys = {(p.ForeignKeys ? "ON" : "OFF")}");
        Execute(connection, $"PRAGMA temp_store = {(p.TempStoreMemory ? "MEMORY" : "FILE")}");
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static string ValidateChoice(string value, string[] allowed, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            !allowed.Any(x => string.Equals(x, value, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException($"非法 PRAGMA 取值：{value}；允许值：{string.Join(", ", allowed)}", paramName);
        }
        return value;
    }

    private static readonly string[] JournalModes = ["DELETE", "TRUNCATE", "PERSIST", "MEMORY", "WAL", "OFF"];
    private static readonly string[] SynchronousModes = ["OFF", "NORMAL", "FULL", "EXTRA"];
}
