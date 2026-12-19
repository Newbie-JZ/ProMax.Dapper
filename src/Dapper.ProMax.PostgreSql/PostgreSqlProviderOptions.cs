namespace Dapper.ProMax.PostgreSql;

/// <summary>PostgreSQL 专项选项：连接串调优与 COPY 高速导入阈值。</summary>
public sealed class PostgreSqlProviderOptions
{
    /// <summary>连接串调优配置。</summary>
    public PostgreSqlConnectionTuning Connection { get; } = new();

    /// <summary>COPY 高速导入配置。</summary>
    public PostgreSqlCopyTuning Copy { get; } = new();
}
