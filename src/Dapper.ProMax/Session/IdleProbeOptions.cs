namespace Dapper.ProMax.Session;

/// <summary>
/// 会话层空闲连接探活配置：抵御"会话长期持有、服务端已单方面断开、State 仍显示 Open"的死连接。
/// <para>默认关闭；开启后连接空闲超过阈值时，复用前执行探针，失败抛 <see cref="Guard.StorageConcurrencyException"/> 由整单元重试恢复。</para>
/// </summary>
public sealed class IdleProbeOptions
{
    /// <summary>是否启用，默认关闭（零开销）。</summary>
    public bool Enabled { get; set; }

    /// <summary>空闲阈值（秒），超过后复用前探活，默认 30。</summary>
    public int IdleSeconds { get; set; } = 30;

    /// <summary>
    /// 探针 SQL，默认 <c>SELECT 1</c>（MySQL / PostgreSQL / SQLite 均支持）。
    /// 仅在不处于事务中时执行；事务内连接由整单元重试兜底。
    /// </summary>
    public string ProbeSql { get; set; } = "SELECT 1";
}
