using ProMax.Dapper.Mapping;

namespace ProMax.Dapper.Sqlite.UnitTests;

/// <summary>固定租户提供者（测试用）。</summary>
internal sealed class FixedTenantProvider : ITenantProvider
{
    public FixedTenantProvider(object? tenantId) => CurrentTenantId = tenantId;

    public object? CurrentTenantId { get; }
}
