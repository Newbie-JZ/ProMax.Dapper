namespace Dapper.ProMax.Mysql;

/// <summary>
/// MySQL 专项调优选项：连接串默认参数与批量导入阈值。
/// 均为可选，未显式设置时由 <see cref="MySqlConnectionFactory"/> 使用推荐值。
/// </summary>
public sealed class MySqlProviderOptions
{
    /// <summary>连接串调优配置。</summary>
    public MySqlConnectionTuning Connection { get; } = new();

    /// <summary>高速导入配置。</summary>
    public MySqlLoadDataTuning LoadData { get; } = new();
}

/// <summary>
/// 连接串调优：只补充用户未显式给出的键，不覆盖用户连接串已有设置。
/// </summary>
public sealed class MySqlConnectionTuning
{
    /// <summary>是否启用连接池，默认 true。</summary>
    public bool Pooling { get; set; } = true;

    /// <summary>最小池大小，默认 0。</summary>
    public uint MinimumPoolSize { get; set; }

    /// <summary>最大池大小，默认 50。</summary>
    public uint MaximumPoolSize { get; set; } = 50;

    /// <summary>允许 SQL 语句使用用户变量（声明式事务/保存点需要），默认 true。</summary>
    public bool AllowUserVariables { get; set; } = true;

    /// <summary>把零日期时间转为 <see cref="DateTime.MinValue"/>，默认 true。</summary>
    public bool ConvertZeroDateTime { get; set; } = true;

    /// <summary>服务端字符集，默认 utf8mb4。</summary>
    public string CharacterSet { get; set; } = "utf8mb4";

    /// <summary>命令默认超时（秒），默认 30。</summary>
    public uint DefaultCommandTimeout { get; set; } = 30;

    /// <summary>TCP KeepAlive 间隔（秒），默认 0（关闭）。</summary>
    public uint KeepAlive { get; set; }
}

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
