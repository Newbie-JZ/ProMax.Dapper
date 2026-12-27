namespace ProMax.Dapper.Ids;

/// <summary>
/// 雪花算法配置：节点标识、起始纪元与时钟回拨容忍度。
/// </summary>
public sealed class SnowflakeOptions
{
    /// <summary>数据中心 ID（0..31）。</summary>
    public int DatacenterId { get; set; }

    /// <summary>工作节点 ID（0..31）。</summary>
    public int WorkerId { get; set; }

    /// <summary>
    /// 起始纪元（UTC 毫秒时间戳）。默认 2020-01-01T00:00:00Z，换算出约 69 年的可用期。
    /// </summary>
    public long EpochMilliseconds { get; set; } = 1_577_836_800_000L;

    /// <summary>
    /// 允许的时钟回拨毫秒数：回拨不超过该值时等待追平，超过则抛异常。默认 100。
    /// </summary>
    public int MaxBackwardMs { get; set; } = 100;
}
