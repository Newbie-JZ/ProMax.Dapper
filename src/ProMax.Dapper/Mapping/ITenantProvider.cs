namespace ProMax.Dapper.Mapping;

/// <summary>
/// 当前租户提供者：多租户过滤的数据来源。由宿主按请求上下文实现。
/// </summary>
public interface ITenantProvider
{
    /// <summary>当前租户 ID；返回 null 表示无租户上下文（不过滤/不填充）。</summary>
    object? CurrentTenantId { get; }
}
