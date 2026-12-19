namespace Dapper.ProMax.PostgreSql;

/// <summary>
/// 连接串调优：只补充用户未显式给出的键。默认开启连接池、SSL Mode=Require、
/// 应用名标识（便于服务端诊断），并统一时区为 UTC。
/// </summary>
public sealed class PostgreSqlConnectionTuning
{
    /// <summary>是否启用连接池，默认 true。</summary>
    public bool Pooling { get; set; } = true;

    /// <summary>最大池大小，默认 50。</summary>
    public int MaximumPoolSize { get; set; } = 50;

    /// <summary>最小池大小，默认 0。</summary>
    public int MinimumPoolSize { get; set; }

    /// <summary>SSL 模式，默认 Require。可选 Disable / Allow / Prefer / Require / VerifyCA / VerifyFull。</summary>
    public string SslMode { get; set; } = "Require";

    /// <summary>应用名（application_name），默认 Dapper.ProMax。</summary>
    public string ApplicationName { get; set; } = "Dapper.ProMax";

    /// <summary>时区，默认 UTC。</summary>
    public string Timezone { get; set; } = "UTC";

    /// <summary>命令默认超时（秒），默认 30。</summary>
    public int Timeout { get; set; } = 30;
}
