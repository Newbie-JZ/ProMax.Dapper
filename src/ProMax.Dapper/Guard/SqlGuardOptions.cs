namespace ProMax.Dapper.Guard;

/// <summary>SQL 安全门禁配置。</summary>
public sealed class SqlGuardOptions
{
    /// <summary>是否启用门禁，默认 true。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>是否拦截无 WHERE 的 UPDATE，默认 true。</summary>
    public bool BlockBareUpdate { get; set; } = true;

    /// <summary>是否拦截无 WHERE 的 DELETE，默认 true。</summary>
    public bool BlockBareDelete { get; set; } = true;
}
