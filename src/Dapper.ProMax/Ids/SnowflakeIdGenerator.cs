namespace Dapper.ProMax.Ids;

/// <summary>
/// 零依赖雪花算法实现：1 符号位 + 41 位时间戳 + 5 位数据中心 + 5 位工作节点 + 12 位序列号。
/// 同一毫秒内序列号自增，溢出时等待下一毫秒；时钟小幅回拨等待追平，大幅回拨抛异常。
/// </summary>
public sealed class SnowflakeIdGenerator : ISnowflakeIdGenerator
{
    private const int WorkerBits = 5;
    private const int DatacenterBits = 5;
    private const int SequenceBits = 12;

    private const long MaxWorkerId = (1L << WorkerBits) - 1;
    private const long MaxDatacenterId = (1L << DatacenterBits) - 1;
    private const long SequenceMask = (1L << SequenceBits) - 1;

    private const int WorkerShift = SequenceBits;
    private const int DatacenterShift = SequenceBits + WorkerBits;
    private const int TimestampShift = SequenceBits + WorkerBits + DatacenterBits;

    private readonly long _datacenterId;
    private readonly long _workerId;
    private readonly long _epoch;
    private readonly long _maxBackwardMs;
    private readonly object _lock = new();

    private long _lastTimestamp = -1L;
    private long _sequence;

    /// <summary>创建雪花 ID 生成器。</summary>
    /// <param name="options">节点与纪元配置。</param>
    public SnowflakeIdGenerator(SnowflakeOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.DatacenterId < 0 || options.DatacenterId > MaxDatacenterId)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options), $"DatacenterId 必须在 0..{MaxDatacenterId} 之间。");
        }
        if (options.WorkerId < 0 || options.WorkerId > MaxWorkerId)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options), $"WorkerId 必须在 0..{MaxWorkerId} 之间。");
        }
        if (options.MaxBackwardMs < 0) throw new ArgumentOutOfRangeException(nameof(options), "MaxBackwardMs 不能为负。");

        _datacenterId = options.DatacenterId;
        _workerId = options.WorkerId;
        _epoch = options.EpochMilliseconds;
        _maxBackwardMs = options.MaxBackwardMs;
    }

    /// <inheritdoc />
    public long NextId()
    {
        lock (_lock)
        {
            var timestamp = CurrentTimestamp();
            if (timestamp < _lastTimestamp)
            {
                var backward = _lastTimestamp - timestamp;
                if (backward > _maxBackwardMs)
                {
                    throw new InvalidOperationException(
                        $"时钟回拨 {backward}ms 超过容忍阈值 {_maxBackwardMs}ms，拒绝生成 ID。");
                }
                // 小幅回拨：等待系统时钟追平上次时间戳。
                timestamp = WaitUntil(_lastTimestamp);
            }

            if (timestamp == _lastTimestamp)
            {
                _sequence = (_sequence + 1) & SequenceMask;
                if (_sequence == 0) timestamp = WaitUntil(_lastTimestamp + 1);
            }
            else
            {
                _sequence = 0;
            }

            _lastTimestamp = timestamp;
            return ((timestamp - _epoch) << TimestampShift)
                   | (_datacenterId << DatacenterShift)
                   | (_workerId << WorkerShift)
                   | _sequence;
        }
    }

    private long WaitUntil(long target)
    {
        long current;
        do
        {
            current = CurrentTimestamp();
            if (current < target) Thread.SpinWait(20);
        } while (current < target);
        return current;
    }

    private long CurrentTimestamp() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
}
