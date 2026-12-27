using System.Text;
using Dapper;
using ProMax.Dapper.Dialects;
using ProMax.Dapper.Mapping;

namespace ProMax.Dapper.Crud;

/// <summary>
/// 由实体元数据生成 CRUD 与批量 SQL；计算列与自增主键天然不进写列。
/// 所有方法接受可选方言，缺省为 MySQL 方言（主库历史行为）。
/// </summary>
public static class SqlBuilder
{
    /// <summary>生成单条插入语句。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="entity">实体实例。</param>
    /// <param name="dialect">数据库方言；为空用 MySQL。</param>
    /// <returns>SQL 与参数对象。</returns>
    public static (string Sql, object Parameters) BuildInsert(
        EntityMetadata metadata, object entity, IDbDialect? dialect = null)
    {
        var d = DialectResolver.Resolve(dialect);
        var columns = metadata.WritableColumns
            .Where(c => !ShouldSkip(c, c.Property.GetValue(entity)))
            .ToList();
        var parameters = new DynamicParameters();
        foreach (var column in columns)
        {
            AddParam(parameters, column.ColumnName, column.Property.GetValue(entity));
        }
        var sql = $"INSERT INTO {d.Quote(metadata.TableName)} ({string.Join(", ", columns.Select(c => d.Quote(c.ColumnName)))}) " +
                  $"VALUES ({string.Join(", ", columns.Select(c => "@" + c.ColumnName))})";
        return (sql, parameters);
    }

    /// <summary>生成多值插入语句（每批参数化，受方言绑定参数上限约束）。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="tableName">目标表名（暂存表场景传入暂存表名）。</param>
    /// <param name="columns">参与插入的列。</param>
    /// <param name="rows">实体实例集合。</param>
    /// <param name="prefix">参数名前缀，避免不同批冲突。</param>
    /// <param name="dialect">数据库方言；为空用 MySQL。</param>
    /// <returns>SQL 与参数对象。</returns>
    public static (string Sql, object Parameters) BuildMultiValueInsert(
        EntityMetadata metadata,
        string tableName,
        IReadOnlyList<ColumnMetadata> columns,
        IReadOnlyList<object> rows,
        string prefix = "p",
        IDbDialect? dialect = null)
    {
        if (rows.Count == 0) throw new ArgumentException("批量插入至少需要一行。", nameof(rows));
        var d = DialectResolver.Resolve(dialect);
        var parameters = new DynamicParameters();
        var builder = new StringBuilder();
        builder.Append("INSERT INTO ").Append(d.Quote(tableName))
            .Append(" (").Append(string.Join(", ", columns.Select(c => d.Quote(c.ColumnName)))).Append(") VALUES ");
        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            if (rowIndex > 0) builder.Append(',');
            builder.Append('(');
            for (var columnIndex = 0; columnIndex < columns.Count; columnIndex++)
            {
                if (columnIndex > 0) builder.Append(',');
                var name = $"{prefix}{rowIndex}_{columns[columnIndex].ColumnName}";
                builder.Append('@').Append(name);
                AddParam(parameters, name, columns[columnIndex].Property.GetValue(rows[rowIndex]));
            }
            builder.Append(')');
        }
        return (builder.ToString(), parameters);
    }

    /// <summary>生成按主键更新语句。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="entity">实体实例。</param>
    /// <param name="dialect">数据库方言；为空用 MySQL。</param>
    /// <returns>SQL 与参数对象。</returns>
    /// <exception cref="InvalidOperationException">实体无主键时抛出。</exception>
    public static (string Sql, object Parameters) BuildUpdate(
        EntityMetadata metadata, object entity, IDbDialect? dialect = null)
    {
        var d = DialectResolver.Resolve(dialect);
        var key = metadata.PrimaryKey ?? throw new InvalidOperationException($"{metadata.TableName} 缺少主键，无法更新。");
        var columns = metadata.WritableColumns
            .Where(c => !c.IsKey && !ShouldSkip(c, c.Property.GetValue(entity)))
            .ToList();
        var parameters = new DynamicParameters();
        foreach (var column in columns)
        {
            AddParam(parameters, column.ColumnName, column.Property.GetValue(entity));
        }
        AddParam(parameters, "Key", key.Property.GetValue(entity));
        var sql = $"UPDATE {d.Quote(metadata.TableName)} SET " +
                  string.Join(", ", columns.Select(c => $"{d.Quote(c.ColumnName)} = @{c.ColumnName}")) +
                  $" WHERE {d.Quote(key.ColumnName)} = @Key";
        return (sql, parameters);
    }

    /// <summary>
    /// 生成带乐观锁的更新语句：版本列 SET +1，WHERE 以旧版本作为条件。
    /// </summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="entity">实体实例。</param>
    /// <param name="dialect">数据库方言；为空用 MySQL。</param>
    /// <returns>SQL 与参数对象。</returns>
    /// <exception cref="InvalidOperationException">实体无主键或无版本列时抛出。</exception>
    public static (string Sql, object Parameters) BuildUpdateWithVersion(
        EntityMetadata metadata, object entity, IDbDialect? dialect = null)
    {
        var d = DialectResolver.Resolve(dialect);
        var key = metadata.PrimaryKey ?? throw new InvalidOperationException($"{metadata.TableName} 缺少主键。");
        var version = metadata.VersionKey
            ?? throw new InvalidOperationException($"{metadata.TableName} 无版本列，无法使用乐观锁。");
        var columns = metadata.WritableColumns.Where(c => !c.IsKey && !c.IsVersion).ToList();
        var parameters = new DynamicParameters();
        foreach (var column in columns)
        {
            AddParam(parameters, column.ColumnName, column.Property.GetValue(entity));
        }
        AddParam(parameters, "Key", key.Property.GetValue(entity));
        AddParam(parameters, "__version_old", version.Property.GetValue(entity));
        var sets = columns.Select(c => $"{d.Quote(c.ColumnName)} = @{c.ColumnName}").ToList();
        sets.Add($"{d.Quote(version.ColumnName)} = {d.Quote(version.ColumnName)} + 1");
        var sql = $"UPDATE {d.Quote(metadata.TableName)} SET {string.Join(", ", sets)} " +
                  $"WHERE {d.Quote(key.ColumnName)} = @Key " +
                  $"AND {d.Quote(version.ColumnName)} = @__version_old";
        return (sql, parameters);
    }

    /// <summary>生成按主键删除语句。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="dialect">数据库方言；为空用 MySQL。</param>
    /// <returns>SQL 与参数对象。</returns>
    /// <exception cref="InvalidOperationException">实体无主键时抛出。</exception>
    public static (string Sql, object Parameters) BuildDelete(EntityMetadata metadata, IDbDialect? dialect = null)
    {
        var d = DialectResolver.Resolve(dialect);
        RequireKey(metadata);
        return (SqlTemplateCache.Delete(metadata, d), new DynamicParameters());
    }

    /// <summary>生成按主键查询单行的语句。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="dialect">数据库方言；为空用 MySQL。</param>
    /// <returns>SQL 与参数对象。</returns>
    /// <exception cref="InvalidOperationException">实体无主键时抛出。</exception>
    public static (string Sql, object Parameters) BuildGet(EntityMetadata metadata, IDbDialect? dialect = null)
    {
        var d = DialectResolver.Resolve(dialect);
        var key = RequireKey(metadata);
        return (SqlTemplateCache.Select(metadata, d) + $" WHERE {d.Quote(key.ColumnName)} = @Key",
            new DynamicParameters());
    }

    /// <summary>生成全表查询语句。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="dialect">数据库方言；为空用 MySQL。</param>
    /// <returns>SQL 与参数对象。</returns>
    public static (string Sql, object Parameters) BuildGetAll(EntityMetadata metadata, IDbDialect? dialect = null)
    {
        var d = DialectResolver.Resolve(dialect);
        return (SqlTemplateCache.Select(metadata, d), new DynamicParameters());
    }

    /// <summary>生成按主键存在性查询语句。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="dialect">数据库方言；为空用 MySQL。</param>
    /// <returns>SQL 与参数对象。</returns>
    /// <exception cref="InvalidOperationException">实体无主键时抛出。</exception>
    public static (string Sql, object Parameters) BuildExists(EntityMetadata metadata, IDbDialect? dialect = null)
    {
        var d = DialectResolver.Resolve(dialect);
        RequireKey(metadata);
        return (SqlTemplateCache.Exists(metadata, d), new DynamicParameters());
    }

    /// <summary>生成自增键回读语句。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="dialect">数据库方言；为空用 MySQL。</param>
    /// <returns>SQL 文本。</returns>
    public static string BuildLastInsertId(EntityMetadata metadata, IDbDialect? dialect = null) =>
        SqlTemplateCache.LastInsertId(metadata, DialectResolver.Resolve(dialect));

    /// <summary>引用 MySQL 标识符，拒绝注入字符（兼容重载，固定 MySQL 方言）。</summary>
    /// <param name="identifier">表名或列名。</param>
    /// <returns>反引号包裹的标识符。</returns>
    /// <exception cref="ArgumentException">标识符含非法字符时抛出。</exception>
    public static string Quote(string identifier) => MySqlDialect.Instance.Quote(identifier);

    private static ColumnMetadata RequireKey(EntityMetadata metadata) =>
        metadata.PrimaryKey ?? throw new InvalidOperationException($"{metadata.TableName} 缺少主键。");

    private static bool ShouldSkip(ColumnMetadata column, object? value)
    {
        if (column.WritePolicy == WritePolicy.Always) return false;
        if (value is null) return true;
        if (column.WritePolicy == WritePolicy.IgnoreDefault)
        {
            var defaultOfType = column.ClrType.IsValueType ? Activator.CreateInstance(column.ClrType) : null;
            return Equals(value, defaultOfType);
        }
        return false;
    }

    /// <summary>
    /// 参数值归一化：MySqlConnector 不支持 DateOnly/TimeOnly 作为参数值，
    /// 转 DateTime（DateOnly → 当日 00:00），与主流 ORM 行为一致。
    /// </summary>
    private static void AddParam(DynamicParameters bag, string name, object? value)
    {
        if (value is DateOnly d) value = d.ToDateTime(TimeOnly.MinValue);
        bag.Add(name, value);
    }
}
