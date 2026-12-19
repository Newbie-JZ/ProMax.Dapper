using Dapper;
using Dapper.ProMax.Dialects;

namespace Dapper.ProMax.Mapping;

/// <summary>
/// 实体查询策略：根据元数据生成逻辑删除与多租户的 WHERE 过滤片段（参数化）。
/// 由仓储注入，在查询 SQL 上叠加横切条件。
/// </summary>
public sealed class EntityQueryPolicy
{
    private readonly ITenantProvider? _tenantProvider;

    /// <summary>创建查询策略。</summary>
    /// <param name="tenantProvider">租户提供者；可为空。</param>
    public EntityQueryPolicy(ITenantProvider? tenantProvider = null) => _tenantProvider = tenantProvider;

    /// <summary>把过滤条件追加到已有 SQL（自动判断 WHERE/AND 连接）。</summary>
    /// <param name="sql">原始查询 SQL。</param>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="dialect">方言。</param>
    /// <param name="parameters">参数对象（DynamicParameters）。</param>
    /// <returns>追加过滤后的 SQL。</returns>
    public (string Sql, DynamicParameters Parameters) ApplyFilter(
        string sql, EntityMetadata metadata, IDbDialect dialect, object? parameters)
    {
        var bag = parameters as DynamicParameters ?? new DynamicParameters();
        var conditions = new List<string>();

        if (metadata.SoftDeleteKey is { } soft)
        {
            var name = "flt_not_deleted";
            bag.Add(name, false);
            conditions.Add($"{dialect.Quote(soft.ColumnName)} = @{name}");
        }

        var tenantId = _tenantProvider?.CurrentTenantId;
        if (tenantId is not null && metadata.TenantKey is { } tenant)
        {
            var name = "flt_tenant";
            bag.Add(name, tenantId);
            conditions.Add($"{dialect.Quote(tenant.ColumnName)} = @{name}");
        }

        if (conditions.Count == 0) return (sql, bag);
        var fragment = string.Join(" AND ", conditions);

        // 分页 SQL 带 ORDER BY / LIMIT：过滤条件必须插在它们之前。
        var limitIndex = sql.IndexOf(" LIMIT ", StringComparison.OrdinalIgnoreCase);
        var orderIndex = sql.IndexOf(" ORDER BY ", StringComparison.OrdinalIgnoreCase);
        var insertAt = limitIndex >= 0 && orderIndex >= 0 ? Math.Min(limitIndex, orderIndex)
            : limitIndex >= 0 ? limitIndex : orderIndex;
        if (insertAt >= 0)
        {
            var head = sql[..insertAt];
            var tail = sql[insertAt..];
            var connector = head.Contains(" WHERE ", StringComparison.OrdinalIgnoreCase) ? " AND " : " WHERE ";
            return (head + connector + fragment + tail, bag);
        }

        var normalConnector = sql.Contains(" WHERE ", StringComparison.OrdinalIgnoreCase) ? " AND " : " WHERE ";
        return (sql + normalConnector + fragment, bag);
    }

    /// <summary>实体是否启用逻辑删除。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <returns>启用返回 true。</returns>
    public bool HasSoftDelete(EntityMetadata metadata) => metadata.SoftDeleteKey is not null;

    /// <summary>生成逻辑删除转换语句（UPDATE 标记删除）。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="dialect">方言。</param>
    /// <param name="keyValue">主键值。</param>
    /// <returns>SQL 与参数。</returns>
    public (string Sql, object Parameters) BuildSoftDelete(
        EntityMetadata metadata, IDbDialect dialect, object keyValue)
    {
        var soft = metadata.SoftDeleteKey ?? throw new InvalidOperationException("实体未标记逻辑删除列。");
        var key = metadata.PrimaryKey ?? throw new InvalidOperationException("实体无主键。");
        var parameters = new DynamicParameters();
        parameters.Add("Key", keyValue);
        var sql = $"UPDATE {dialect.Quote(metadata.TableName)} " +
                  $"SET {dialect.Quote(soft.ColumnName)} = 1 " +
                  $"WHERE {dialect.Quote(key.ColumnName)} = @Key";
        return (sql, parameters);
    }
}
