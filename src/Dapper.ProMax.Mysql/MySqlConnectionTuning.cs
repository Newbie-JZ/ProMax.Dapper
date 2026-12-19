namespace Dapper.ProMax.Mysql;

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
