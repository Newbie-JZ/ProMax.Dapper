using System.Linq.Expressions;
using Dapper;
using ProMax.Dapper.Dialects;
using ProMax.Dapper.Mapping;

namespace ProMax.Dapper.Query;

/// <summary>双参 lambda（Join / 双表 Where）→ SQL 片段，按参数名区分左右表列。</summary>
internal sealed class JoinVisitor
{
    private readonly EntityMetadata _left;
    private readonly DynamicParameters _bag;
    private readonly IDbDialect _dialect;
    private readonly Dictionary<string, EntityMetadata> _rightTables = [];
    private int _counter;

    /// <summary>创建访问器。</summary>
    /// <param name="left">主表元数据。</param>
    /// <param name="bag">参数容器。</param>
    /// <param name="dialect">方言。</param>
    public JoinVisitor(EntityMetadata left, DynamicParameters bag, IDbDialect dialect)
    {
        _left = left;
        _bag = bag;
        _dialect = dialect;
    }

    /// <summary>登记右表元数据。</summary>
    /// <typeparam name="T">右表实体类型。</typeparam>
    /// <param name="parameterName">lambda 中右表参数名。</param>
    /// <param name="metadata">右表元数据。</param>
    public void RegisterRight<T>(string parameterName, EntityMetadata metadata)
        => _rightTables[parameterName] = metadata;

    /// <summary>编译表达式体。</summary>
    /// <param name="body">表达式体。</param>
    /// <returns>SQL 片段。</returns>
    public string Compile(Expression body) => Visit(body);

    private string Visit(Expression expr)
    {
        switch (expr)
        {
            case BinaryExpression b:
                var op = b.NodeType switch
                {
                    ExpressionType.AndAlso => "AND",
                    ExpressionType.OrElse => "OR",
                    ExpressionType.Equal => "=",
                    ExpressionType.NotEqual => "<>",
                    ExpressionType.GreaterThan => ">",
                    ExpressionType.GreaterThanOrEqual => ">=",
                    ExpressionType.LessThan => "<",
                    ExpressionType.LessThanOrEqual => "<=",
                    ExpressionType.Add => "+",
                    ExpressionType.Subtract => "-",
                    _ => throw new NotSupportedException($"Join 谓词不支持：{b.NodeType}")
                };
                return $"({Visit(b.Left)} {op} {Visit(b.Right)})";
            case UnaryExpression u when u.NodeType is ExpressionType.Convert or ExpressionType.ConvertChecked:
                return Visit(u.Operand);
            case UnaryExpression u when u.NodeType == ExpressionType.Not:
                return $"NOT ({Visit(u.Operand)})";
            case MemberExpression m:
                Expression? cur = m;
                while (cur is MemberExpression inner) cur = inner.Expression;
                if (cur is ParameterExpression root)
                {
                    var alias = root.Name ?? "t";
                    var md = _rightTables.TryGetValue(alias, out var r) ? r : _left;
                    var col = md.FindByMemberName(m.Member.Name)?.ColumnName ?? m.Member.Name.ToLowerInvariant();
                    return $"{alias}.{_dialect.Quote(col)}";
                }
                return AddValueParameter(m);
            case ConstantExpression c:
                return AddValueParameter(c);
            case MethodCallExpression call when call.Method.Name == "Contains" && call.Arguments.Count == 1 && call.Object is not null:
                return $"{Visit(call.Arguments[0])} IN {Visit(call.Object)}";
            default:
                return AddValueParameter(expr);
        }
    }

    private string AddValueParameter(Expression expr)
    {
        try
        {
            var value = Expression.Lambda(Expression.Convert(expr, typeof(object))).Compile().DynamicInvoke();
            var name = $"j{_counter++}";
            ExpressionCompiler.AddParam(_bag, name, value);
            return "@" + name;
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException)
        {
            throw new NotSupportedException($"无法解析 Join 表达式：{expr}");
        }
    }
}
