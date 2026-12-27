using System.Linq.Expressions;

namespace ProMax.Dapper.Query;

/// <summary>
/// 类型安全谓词构建器：用 lambda 选择成员，避免列名字符串硬编码。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
public static class PredicateBuilder<T> where T : class
{
    /// <summary>等于。</summary>
    public static QueryPredicate<T> Eq<TValue>(Expression<Func<T, TValue>> member, TValue value) =>
        Field(member, CompareOperator.Equal, value);

    /// <summary>不等于。</summary>
    public static QueryPredicate<T> Ne<TValue>(Expression<Func<T, TValue>> member, TValue value) =>
        Field(member, CompareOperator.NotEqual, value);

    /// <summary>大于。</summary>
    public static QueryPredicate<T> Gt<TValue>(Expression<Func<T, TValue>> member, TValue value) =>
        Field(member, CompareOperator.GreaterThan, value);

    /// <summary>大于等于。</summary>
    public static QueryPredicate<T> Ge<TValue>(Expression<Func<T, TValue>> member, TValue value) =>
        Field(member, CompareOperator.GreaterThanOrEqual, value);

    /// <summary>小于。</summary>
    public static QueryPredicate<T> Lt<TValue>(Expression<Func<T, TValue>> member, TValue value) =>
        Field(member, CompareOperator.LessThan, value);

    /// <summary>小于等于。</summary>
    public static QueryPredicate<T> Le<TValue>(Expression<Func<T, TValue>> member, TValue value) =>
        Field(member, CompareOperator.LessThanOrEqual, value);

    /// <summary>模糊匹配；自动包裹 % 通配符（若值未包含）。</summary>
    public static QueryPredicate<T> Like(Expression<Func<T, string>> member, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var pattern = value.Contains('%') ? value : $"%{value}%";
        return Field(member, CompareOperator.Like, pattern);
    }

    /// <summary>包含于集合。</summary>
    public static QueryPredicate<T> In<TValue>(Expression<Func<T, TValue>> member, IEnumerable<TValue> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return Field(member, CompareOperator.In, values.ToList());
    }

    /// <summary>IS NULL。</summary>
    public static QueryPredicate<T> IsNull<TValue>(Expression<Func<T, TValue>> member) =>
        Field(member, CompareOperator.IsNull, null);

    /// <summary>IS NOT NULL。</summary>
    public static QueryPredicate<T> IsNotNull<TValue>(Expression<Func<T, TValue>> member) =>
        Field(member, CompareOperator.IsNotNull, null);

    private static QueryPredicate<T> Field<TValue>(
        Expression<Func<T, TValue>> member, CompareOperator op, object? value) =>
        new FieldPredicate<T>(MemberName(member), op, value);

    private static string MemberName<TValue>(Expression<Func<T, TValue>> expression)
    {
        if (expression.Body is MemberExpression member) return member.Member.Name;
        if (expression.Body is UnaryExpression unary && unary.Operand is MemberExpression inner) return inner.Member.Name;
        throw new ArgumentException("仅支持直接选择成员（x => x.Prop）的表达式。", nameof(expression));
    }
}
