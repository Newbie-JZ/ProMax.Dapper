using System.Collections;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Dapper;
using ProMax.Dapper.Abstractions;

namespace ProMax.Dapper.Caching;

/// <summary>
/// 缓存键构造：规范化 SQL + 排序参数 → SHA256，确保键确定性。
/// </summary>
public static class CacheKeyBuilder
{
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.Compiled);

    /// <summary>构造缓存键。</summary>
    /// <param name="command">命令描述。</param>
    /// <returns>带 <c>dpm:dapper:</c> 前缀的十六进制键。</returns>
    public static string Build(CommandSpec command)
    {
        var normalized = Whitespace.Replace(command.Sql, " ").Trim();
        var builder = new StringBuilder(normalized);
        builder.Append('\u001F');
        AppendParameters(builder, command.Parameters);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()));
        return "dpm:dapper:" + Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static void AppendParameters(StringBuilder builder, object? parameters)
    {
        switch (parameters)
        {
            case null:
                break;
            case DynamicParameters dynamicParameters:
                {
                    foreach (var name in dynamicParameters.ParameterNames.OrderBy(n => n, StringComparer.Ordinal))
                    {
                        builder.Append(name).Append('=')
                            .Append(Format(dynamicParameters.Get<object?>(name))).Append('\u001E');
                    }
                    break;
                }
            case System.Collections.IDictionary dictionary:
                {
                    // 必须走 IDictionary.GetEnumerator()：泛型 Dictionary<TKey,TValue> 的 IEnumerable<T>
                    // 产出的是 KeyValuePair，Cast<DictionaryEntry>() 会抛 InvalidCastException。
                    var entries = new List<DictionaryEntry>();
                    foreach (DictionaryEntry entry in dictionary) entries.Add(entry);
                    foreach (var entry in entries.OrderBy(
                                 e => Convert.ToString(e.Key, CultureInfo.InvariantCulture), StringComparer.Ordinal))
                    {
                        builder.Append(Convert.ToString(entry.Key, CultureInfo.InvariantCulture)).Append('=')
                            .Append(Format(entry.Value)).Append('\u001E');
                    }
                    break;
                }
            default:
                {
                    var type = parameters.GetType();
                    foreach (var property in type.GetProperties()
                                 .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
                                 .OrderBy(p => p.Name, StringComparer.Ordinal))
                    {
                        builder.Append(property.Name).Append('=')
                            .Append(Format(property.GetValue(parameters))).Append('\u001E');
                    }
                    break;
                }
        }
    }

    private static string Format(object? value) => value switch
    {
        null => "null",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };
}
