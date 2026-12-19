namespace Dapper.ProMax.PostgreSql;

/// <summary>COPY 高速导入配置：阈值与文本格式选项。</summary>
public sealed class PostgreSqlCopyTuning
{
    /// <summary>启用 COPY 快速路径，默认 true。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>触发 COPY 的最小行数；低于该值走参数化多值插入，默认 200。</summary>
    public int MinRows { get; set; } = 200;

    /// <summary>字段分隔符（制表符），COPY TEXT 格式默认。</summary>
    public char FieldTerminator { get; set; } = '\t';

    /// <summary>行分隔符（换行），COPY TEXT 格式默认。</summary>
    public char LineTerminator { get; set; } = '\n';

    /// <summary>NULL 值标记，默认 \N（PostgreSQL COPY TEXT 默认 \N）。</summary>
    public string NullMarker { get; set; } = @"\N";
}
