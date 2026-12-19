using System.Runtime.CompilerServices;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.Crud;

/// <summary>
/// SQL 模板缓存：缓存与实体值无关的 SQL（SELECT / DELETE / EXISTS / LAST_INSERT_ID）。
/// 使用 ConditionalWeakTable 绑定元数据生命周期，避免元数据卸载后缓存泄漏。
/// </summary>
public static class SqlTemplateCache
{
    private static readonly ConditionalWeakTable<EntityMetadata, PerEntity> Cache = new();

    private sealed class PerEntity
    {
        public readonly Dictionary<string, string> Select = new(StringComparer.Ordinal);
        public readonly Dictionary<string, string> Delete = new(StringComparer.Ordinal);
        public readonly Dictionary<string, string> Exists = new(StringComparer.Ordinal);
        public readonly Dictionary<string, string> LastInsertId = new(StringComparer.Ordinal);
    }

    /// <summary>获取或生成 SELECT 模板。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="dialect">方言。</param>
    /// <returns>SELECT SQL 模板。</returns>
    public static string Select(EntityMetadata metadata, IDbDialect dialect) =>
        GetOrAdd(metadata, dialect, e => e.Select, d => BuildSelect(metadata, d));

    /// <summary>获取或生成 DELETE 模板。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="dialect">方言。</param>
    /// <returns>DELETE SQL 模板。</returns>
    public static string Delete(EntityMetadata metadata, IDbDialect dialect) =>
        GetOrAdd(metadata, dialect, e => e.Delete,
            d => $"DELETE FROM {d.Quote(metadata.TableName)} WHERE {d.Quote(metadata.PrimaryKey!.ColumnName)} = @Key");

    /// <summary>获取或生成 EXISTS 模板。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="dialect">方言。</param>
    /// <returns>COUNT SQL 模板。</returns>
    public static string Exists(EntityMetadata metadata, IDbDialect dialect) =>
        GetOrAdd(metadata, dialect, e => e.Exists,
            d => d.BuildExists(metadata.TableName, metadata.PrimaryKey!.ColumnName));

    /// <summary>获取或生成自增键回读语句。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="dialect">方言。</param>
    /// <returns>回读 SQL。</returns>
    public static string LastInsertId(EntityMetadata metadata, IDbDialect dialect) =>
        GetOrAdd(metadata, dialect, e => e.LastInsertId,
            d => d.BuildLastInsertId(metadata.TableName));

    private static string GetOrAdd(
        EntityMetadata metadata,
        IDbDialect dialect,
        Func<PerEntity, Dictionary<string, string>> selector,
        Func<IDbDialect, string> factory)
    {
        var perEntity = Cache.GetValue(metadata, static _ => new PerEntity());
        var map = selector(perEntity);
        var key = dialect.Name;
        lock (map)
        {
            if (!map.TryGetValue(key, out var sql))
            {
                sql = factory(dialect);
                map[key] = sql;
            }
            return sql;
        }
    }

    private static string BuildSelect(EntityMetadata metadata, IDbDialect d) =>
        $"SELECT {string.Join(", ", metadata.Columns.Select(c => d.Quote(c.ColumnName)))} FROM {d.Quote(metadata.TableName)}";
}
