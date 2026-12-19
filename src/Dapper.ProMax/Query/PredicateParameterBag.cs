using Dapper;

namespace Dapper.ProMax.Query;

/// <summary>
/// 谓词编译期的参数收集器：分配唯一参数名并累积到 <see cref="DynamicParameters"/>。
/// </summary>
public sealed class PredicateParameterBag
{
    private int _index;

    /// <summary>收集到的参数。</summary>
    public DynamicParameters Parameters { get; } = new();

    /// <summary>分配一个唯一参数名并登记值。</summary>
    /// <param name="value">参数值。</param>
    /// <returns>参数名（不含 @）。</returns>
    public string Add(object? value)
    {
        var name = "p" + _index++;
        Parameters.Add(name, value);
        return name;
    }
}
