using Dapper.ProMax.Dialects;
using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.Query;

/// <summary>
/// 类型安全谓词：编译为参数化 WHERE 片段。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
public abstract class QueryPredicate<T> where T : class
{
    /// <summary>把谓词编译为 WHERE 片段（不含 WHERE 关键字）。</summary>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="dialect">方言。</param>
    /// <param name="bag">参数收集器。</param>
    /// <returns>参数化 SQL 片段。</returns>
    public abstract string Compile(EntityMetadata metadata, IDbDialect dialect, PredicateParameterBag bag);

    /// <summary>逻辑与。</summary>
    /// <param name="other">另一谓词。</param>
    /// <returns>组合谓词。</returns>
    public QueryPredicate<T> And(QueryPredicate<T> other) => new CompositePredicate<T>(this, other, isAnd: true);

    /// <summary>逻辑或。</summary>
    /// <param name="other">另一谓词。</param>
    /// <returns>组合谓词。</returns>
    public QueryPredicate<T> Or(QueryPredicate<T> other) => new CompositePredicate<T>(this, other, isAnd: false);
}
