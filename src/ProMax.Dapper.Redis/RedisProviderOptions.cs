namespace ProMax.Dapper.Redis;

/// <summary>
/// Redis Provider 选项：连接串或宿主预注册的 <c>IConnectionMultiplexer</c> 二选一。
/// </summary>
public sealed class RedisProviderOptions
{
    /// <summary>
    /// Redis 连接串；为空时要求宿主预注册 <c>IConnectionMultiplexer</c>。
    /// </summary>
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>
    /// 缓存键前缀，默认 <c>dpm:dapper:</c>；标签索引键为「前缀 + tag:」。
    /// </summary>
    public string KeyPrefix { get; set; } = "dpm:dapper:";
}
