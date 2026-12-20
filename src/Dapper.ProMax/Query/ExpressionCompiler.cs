using System.Linq.Expressions;
using Dapper;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.Query;

/// <summary>
/// 表达式→参数化 SQL 编译器：把链式 Where / CAS 列更新 / 条件删除的表达式编译为 SQL 片段。
/// 值一律进 <see cref="DynamicParameters"/>；标识符走方言 <see cref="IDbDialect.Quote"/>，杜绝 SQL 注入。
/// </summary>
internal sealed class ExpressionCompiler
{
    private readonly EntityMetadata _metadata;
    private readonly IDbDialect _dialect;
    private int _counter;

    /// <summary>创建编译器。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="dialect">数据库方言。</param>
    public ExpressionCompiler(EntityMetadata metadata, IDbDialect dialect)
    {
        _metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
        _dialect = dialect ?? throw new ArgumentNullException(nameof(dialect));
    }

    /// <summary>编译 WHERE 谓词为 SQL 片段（不含 WHERE 关键字）。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <param name="predicate">谓词表达式。</param>
    /// <param name="bag">参数容器。</param>
    /// <returns>SQL 片段。</returns>
    public string CompileWhere<T>(Expression<Func<T, bool>> predicate, DynamicParameters bag)
        => CompileBoolean(predicate.Body, bag, "p");

    /// <summary>编译表达式列更新 + 条件为 UPDATE SQL。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <param name="setters">成员初始化形式的列赋值表达式。</param>
    /// <param name="where">更新条件。</param>
    /// <param name="updatedAt">由调用方给定的更新时间（同批共用）。</param>
    /// <param name="updatedMember">审计时间成员名；元数据无此列时留空。</param>
    /// <returns>SQL 与参数。</returns>
    public (string Sql, DynamicParameters Parameters) BuildUpdateColumns<T>(
        Expression<Func<T, T>> setters,
        Expression<Func<T, bool>> where,
        DateTime updatedAt,
        string updatedMember = "UpdatedAt")
    {
        var bag = new DynamicParameters();
        var sets = new List<string>();
        if (setters.Body is MemberInitExpression init)
        {
            foreach (var binding in init.Bindings.OfType<MemberAssignment>())
            {
                var col = ResolveColumn(binding.Member.Name);
                var val = CompileValue(binding.Expression, bag, $"set{sets.Count}");
                sets.Add($"{_dialect.Quote(col)} = {val}");
            }
        }
        if (sets.Count == 0)
        {
            throw new ArgumentException("列更新表达式至少需要一个赋值成员。", nameof(setters));
        }
        var updatedCol = _metadata.FindByMemberName(updatedMember)?.ColumnName;
        if (updatedCol is not null)
        {
            bag.Add("__updatedAt", updatedAt);
            sets.Add($"{_dialect.Quote(updatedCol)} = @__updatedAt");
        }
        var whereSql = CompileWhere(where, bag);
        return ($"UPDATE {_dialect.Quote(_metadata.TableName)} SET {string.Join(", ", sets)} WHERE {whereSql}", bag);
    }

    /// <summary>编译条件删除为 DELETE SQL。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <param name="where">删除条件。</param>
    /// <returns>SQL 与参数。</returns>
    public (string Sql, DynamicParameters Parameters) BuildDelete<T>(Expression<Func<T, bool>> where)
    {
        var bag = new DynamicParameters();
        return ($"DELETE FROM {_dialect.Quote(_metadata.TableName)} WHERE {CompileWhere(where, bag)}", bag);
    }

    /// <summary>编译排序键为引用列名。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <param name="key">成员选择表达式。</param>
    /// <returns>引用后的列名。</returns>
    public string ResolveKey<T>(Expression<Func<T, object?>> key)
    {
        var body = key.Body is UnaryExpression u ? u.Operand : key.Body;
        if (body is MemberExpression m) return _dialect.Quote(ResolveColumn(m.Member.Name));
        throw new NotSupportedException($"不支持的排序键：{key}");
    }

    /// <summary>编译投影键为列名（用于 MaxAsync 等聚合）。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <typeparam name="TResult">投影类型。</typeparam>
    /// <param name="selector">成员选择表达式。</param>
    /// <returns>引用后的列名。</returns>
    public string ResolveSelectColumn<T, TResult>(Expression<Func<T, TResult>> selector)
    {
        var body = selector.Body is UnaryExpression u ? u.Operand : selector.Body;
        if (body is MemberExpression m) return _dialect.Quote(ResolveColumn(m.Member.Name));
        throw new NotSupportedException($"不支持的投影键：{selector}");
    }

    private string CompileBoolean(Expression expr, DynamicParameters bag, string prefix)
    {
        switch (expr)
        {
            case BinaryExpression b when b.NodeType == ExpressionType.AndAlso:
                return $"({CompileBoolean(b.Left, bag, prefix + "a")} AND {CompileBoolean(b.Right, bag, prefix + "b")})";
            case BinaryExpression b when b.NodeType == ExpressionType.OrElse:
                return $"({CompileBoolean(b.Left, bag, prefix + "a")} OR {CompileBoolean(b.Right, bag, prefix + "b")})";
            case UnaryExpression u when u.NodeType == ExpressionType.Not:
                return $"NOT ({CompileBoolean(u.Operand, bag, prefix)})";
            case BinaryExpression b:
                return CompileComparison(b, bag, prefix);
            case MethodCallExpression call when call.Method.Name == "Contains":
                var (listExpr, itemExpr) = call.Object is not null
                    ? (call.Object, call.Arguments[0])
                    : (call.Arguments[0], call.Arguments[1]);
                var col = CompileValue(itemExpr, bag, prefix + "c");
                var list = CompileValue(listExpr, bag, prefix + "l");
                return $"{col} IN {list}";
            default:
                return CompileValue(expr, bag, prefix);
        }
    }

    private string CompileComparison(BinaryExpression b, DynamicParameters bag, string prefix)
    {
        var op = b.NodeType switch
        {
            ExpressionType.Equal => "=",
            ExpressionType.NotEqual => "<>",
            ExpressionType.GreaterThan => ">",
            ExpressionType.GreaterThanOrEqual => ">=",
            ExpressionType.LessThan => "<",
            ExpressionType.LessThanOrEqual => "<=",
            _ => throw new NotSupportedException($"不支持的二元运算：{b.NodeType}")
        };
        if (b.Left.Type == typeof(bool) && b.Right is ConstantExpression { Value: true })
            return CompileValue(b.Left, bag, prefix);
        if (!ReferencesColumn(b.Left) && !ReferencesColumn(b.Right))
        {
            return Evaluate(b) is true ? "1 = 1" : "1 = 0";
        }
        return $"{CompileValue(b.Left, bag, prefix + "l")} {op} {CompileValue(b.Right, bag, prefix + "r")}";
    }

    private string CompileValue(Expression expr, DynamicParameters bag, string prefix)
    {
        switch (expr)
        {
            case BinaryExpression b when b.NodeType is ExpressionType.Add or ExpressionType.Subtract
                                          or ExpressionType.Multiply or ExpressionType.Divide:
                var op = b.NodeType switch
                {
                    ExpressionType.Add => "+",
                    ExpressionType.Subtract => "-",
                    ExpressionType.Multiply => "*",
                    _ => "/"
                };
                return $"({CompileValue(b.Left, bag, prefix + "l")} {op} {CompileValue(b.Right, bag, prefix + "r")})";
            case UnaryExpression u when u.NodeType is ExpressionType.Convert or ExpressionType.ConvertChecked:
                return CompileValue(u.Operand, bag, prefix);
            case MemberExpression m when IsParameterRoot(m):
                return _dialect.Quote(ResolveColumn(m.Member.Name));
            case MethodCallExpression call when call.Method.Name == "StartsWith" && call.Object is not null:
                return $"CONCAT({CompileValue(call.Arguments[0], bag, prefix + "v")}, '%') LIKE {CompileValue(call.Object, bag, prefix + "c")}";
            case MethodCallExpression call when call.Method.Name == "EndsWith" && call.Object is not null:
                return $"CONCAT('%', {CompileValue(call.Arguments[0], bag, prefix + "v")}) LIKE {CompileValue(call.Object, bag, prefix + "c")}";
            case MethodCallExpression call when call.Method.Name == "ToLower" && call.Object is not null:
                return $"LOWER({CompileValue(call.Object, bag, prefix)})";
            case MethodCallExpression call when call.Method.Name == "ToUpper" && call.Object is not null:
                return $"UPPER({CompileValue(call.Object, bag, prefix)})";
            default:
                var name = Unique(prefix);
                AddParam(bag, name, Evaluate(expr));
                return "@" + name;
        }
    }

    private static bool ReferencesColumn(Expression expr)
    {
        if (expr is UnaryExpression u) return ReferencesColumn(u.Operand);
        if (expr is MemberExpression m) return IsParameterRoot(m);
        return false;
    }

    private static bool IsParameterRoot(MemberExpression m)
    {
        Expression? cur = m;
        while (cur is MemberExpression inner) cur = inner.Expression;
        return cur is ParameterExpression;
    }

    private static object? Evaluate(Expression expr)
    {
        if (expr is ConstantExpression c) return c.Value;
        return Expression.Lambda(Expression.Convert(expr, typeof(object))).Compile().DynamicInvoke();
    }

    private string ResolveColumn(string memberName)
        => _metadata.FindByMemberName(memberName)?.ColumnName
           ?? throw new InvalidOperationException($"实体 {_metadata.TableName} 无成员 {memberName} 的列映射");

    private string Unique(string prefix) => $"{prefix}{_counter++}";

    /// <summary>参数值归一化：DateOnly 转 DateTime（MySqlConnector 不支持 DateOnly 参数）。</summary>
    internal static void AddParam(DynamicParameters bag, string name, object? value)
    {
        if (value is DateOnly d) value = d.ToDateTime(TimeOnly.MinValue);
        bag.Add(name, value);
    }
}
