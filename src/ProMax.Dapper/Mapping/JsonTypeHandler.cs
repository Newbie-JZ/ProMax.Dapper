using System.Data;
using System.Text.Json;
using Dapper;

namespace ProMax.Dapper.Mapping;

/// <summary>
/// JSON 列类型处理器：把 CLR 对象序列化为 JSON 文本存入单列，读取时反序列化。
/// </summary>
/// <typeparam name="T">CLR 类型。</typeparam>
public sealed class JsonTypeHandler<T> : SqlMapper.TypeHandler<T>
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <inheritdoc />
    public override void SetValue(IDbDataParameter parameter, T? value)
    {
        parameter.Value = value is null ? DBNull.Value : JsonSerializer.Serialize(value, Options);
    }

    /// <inheritdoc />
    public override T? Parse(object value)
    {
        if (value is null || value is DBNull) return default;
        var text = value as string ?? value.ToString() ?? string.Empty;
        return JsonSerializer.Deserialize<T>(text, Options);
    }
}
