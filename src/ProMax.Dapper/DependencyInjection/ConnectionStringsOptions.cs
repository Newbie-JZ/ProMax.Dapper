namespace ProMax.Dapper.DependencyInjection;

/// <summary>主库/副本连接串。</summary>
public sealed class ConnectionStringsOptions
{
    /// <summary>主库连接串（必填）。</summary>
    public string Primary { get; set; } = string.Empty;

    /// <summary>只读副本连接串；为空表示不启用读写分离。</summary>
    public string Replica { get; set; } = string.Empty;

    /// <summary>是否已经配置了副本连接串。</summary>
    /// <returns>配置了返回 <see langword="true"/>。</returns>
    public bool HasReplica() => !string.IsNullOrWhiteSpace(Replica);
}
