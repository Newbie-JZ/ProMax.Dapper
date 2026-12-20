using System.Collections;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.Query;

/// <summary>
/// 字段比较谓词：<c>成员 &lt;op&gt; 值</c>，值一律参数化。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
public sealed class FieldPredicate<T> : QueryPredicate<T> where T : class
{
    private readonly string _memberName;
    private readonly CompareOperator _op;
    private readonly object? _value;

    /// <summary>创建字段谓词。</summary>
    /// <param name="memberName">实体属性名（或列名）。</param>
    /// <param name="op">比较运算符。</param>
    /// <param name="value">比较值；IN 时为集合。</param>
    public FieldPredicate(string memberName, CompareOperator op, object? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memberName);
        _memberName = memberName;
        _op = op;
        _value = value;
    }

    /// <inheritdoc />
    public override string Compile(EntityMetadata metadata, IDbDialect dialect, PredicateParameterBag bag)
    {
        var column = metadata.FindByMemberName(_memberName) ?? metadata.FindByColumnName(_memberName)
            ?? throw new ArgumentException($"实体 {metadata.TableName} 无成员或列：{_memberName}", nameof(_memberName));
        var quoted = dialect.Quote(column.ColumnName);

        switch (_op)
        {
            case CompareOperator.IsNull:
                return $"{quoted} IS NULL";
            case CompareOperator.IsNotNull:
                return $"{quoted} IS NOT NULL";
            case CompareOperator.In:
                {
                    if (_value is not IEnumerable values || _value is string)
                    {
                        throw new ArgumentException("IN 谓词的值必须是集合（字符串除外）。", nameof(_value));
                    }
                    var names = new List<string>();
                    foreach (var item in values)
                    {
                        names.Add("@" + bag.Add(item));
                    }
                    if (names.Count == 0) return "1 = 0"; // 空集合永不匹配
                    return $"{quoted} IN ({string.Join(", ", names)})";
                }
            default:
                {
                    var name = bag.Add(_value);
                    var symbol = _op switch
                    {
                        CompareOperator.Equal => "=",
                        CompareOperator.NotEqual => "<>",
                        CompareOperator.GreaterThan => ">",
                        CompareOperator.GreaterThanOrEqual => ">=",
                        CompareOperator.LessThan => "<",
                        CompareOperator.LessThanOrEqual => "<=",
                        CompareOperator.Like => "LIKE",
                        _ => throw new ArgumentOutOfRangeException(nameof(_op), _op, "不支持的比较运算符。")
                    };
                    return $"{quoted} {symbol} @{name}";
                }
        }
    }
}
