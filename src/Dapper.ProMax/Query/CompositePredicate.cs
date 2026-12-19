using Dapper.ProMax.Dialects;
using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.Query;

/// <summary>
/// 组合谓词：以 AND / OR 连接两个子谓词。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
public sealed class CompositePredicate<T> : QueryPredicate<T> where T : class
{
    private readonly QueryPredicate<T> _left;
    private readonly QueryPredicate<T> _right;
    private readonly bool _isAnd;

    /// <summary>创建组合谓词。</summary>
    /// <param name="left">左谓词。</param>
    /// <param name="right">右谓词。</param>
    /// <param name="isAnd">true 为 AND，false 为 OR。</param>
    public CompositePredicate(QueryPredicate<T> left, QueryPredicate<T> right, bool isAnd)
    {
        _left = left ?? throw new ArgumentNullException(nameof(left));
        _right = right ?? throw new ArgumentNullException(nameof(right));
        _isAnd = isAnd;
    }

    /// <inheritdoc />
    public override string Compile(EntityMetadata metadata, IDbDialect dialect, PredicateParameterBag bag)
    {
        var left = _left.Compile(metadata, dialect, bag);
        var right = _right.Compile(metadata, dialect, bag);
        return $"({left}) {(_isAnd ? "AND" : "OR")} ({right})";
    }
}
