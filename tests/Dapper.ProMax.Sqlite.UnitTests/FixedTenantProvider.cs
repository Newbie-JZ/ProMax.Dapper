using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.Sqlite.UnitTests;

/// <summary>固定租户提供者（测试用）。</summary>
internal sealed class FixedTenantProvider : ITenantProvider
{
    public FixedTenantProvider(object? tenantId) => CurrentTenantId = tenantId;

    public object? CurrentTenantId { get; }
}
