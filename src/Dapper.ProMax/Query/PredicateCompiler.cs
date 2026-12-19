using Dapper;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.Query;

/// <summary>
/// 谓词编译入口：把 <see cref="Predicate{T}"/> 编译为 WHERE 片段与参数对象。
/// </summary>
public static class PredicateCompiler
{
    /// <summary>编译谓词；无谓词时返回空的 WHERE 与空参数。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <param name="predicate">谓词；可为空。</param>
    /// <param name="metadata">实体元数据。</param>
    /// <param name="dialect">方言。</param>
    /// <returns>WHERE 子句（不含 WHERE 关键字）与参数对象。</returns>
    public static (string Where, object Parameters) Compile<T>(
        QueryPredicate<T>? predicate, EntityMetadata metadata, IDbDialect dialect) where T : class
    {
        var bag = new PredicateParameterBag();
        if (predicate is null) return ("1 = 1", bag.Parameters);
        return (predicate.Compile(metadata, dialect, bag), bag.Parameters);
    }
}
