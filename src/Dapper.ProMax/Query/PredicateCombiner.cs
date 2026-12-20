using System.Linq.Expressions;

namespace Dapper.ProMax.Query;

/// <summary>
/// 表达式谓词组合器：把多个谓词以 OR / AND 连接成单一表达式。
/// <para>链式 Where(a).Where(b) 是 AND；需要并集时用 <see cref="OrAny{T}"/>。</para>
/// </summary>
public static class PredicateCombiner
{
    /// <summary>把多个谓词以 OR 连接；单个原样返回，空集返回恒假谓词。</summary>
    public static Expression<Func<T, bool>> OrAny<T>(IReadOnlyList<Expression<Func<T, bool>>> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        if (parts.Count == 0) return _ => false;
        if (parts.Count == 1) return parts[0];

        var parameter = Expression.Parameter(typeof(T), "p");
        Expression? body = null;
        foreach (var part in parts)
        {
            var rebound = new ParameterRebind(part.Parameters[0], parameter).Visit(part.Body)!;
            body = body is null ? rebound : Expression.OrElse(body, rebound);
        }
        return Expression.Lambda<Func<T, bool>>(body!, parameter);
    }

    private sealed class ParameterRebind(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : node;
    }
}
