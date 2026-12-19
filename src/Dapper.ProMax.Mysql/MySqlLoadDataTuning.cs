namespace Dapper.ProMax.Mysql;

/// <summary>
/// LOAD DATA 高速导入配置：阈值与 CSV 转义行为。
/// </summary>
public sealed class MySqlLoadDataTuning
{
    /// <summary>启用 LOAD DATA 快速路径，默认 true。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>触发 LOAD DATA 的最小行数；低于该值走参数化多值插入，默认 200。</summary>
    public int MinRows { get; set; } = 200;

    /// <summary>CSV 字段分隔符，默认逗号。</summary>
    public char FieldTerminator { get; set; } = ',';

    /// <summary>CSV 行分隔符，默认换行。</summary>
    public char LineTerminator { get; set; } = '\n';

    /// <summary>字段引号字符，默认双引号。</summary>
    public char QuoteCharacter { get; set; } = '"';

    /// <summary>转义字符，默认反斜杠。</summary>
    public char EscapeCharacter { get; set; } = '\\';
}
