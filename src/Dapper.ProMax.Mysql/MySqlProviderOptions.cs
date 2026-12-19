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
