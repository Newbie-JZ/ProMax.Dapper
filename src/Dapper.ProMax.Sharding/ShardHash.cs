using System.Globalization;
using System.Text;

namespace Dapper.ProMax.Sharding;

/// <summary>分片键到分片的确定性哈希：数值直接取模，字符串用 FNV-1a。</summary>
public static class ShardHash
{
    /// <summary>把分片键值归一为分片索引。</summary>
    /// <param name="value">分片键值。</param>
    /// <param name="shardCount">分片数。</param>
    /// <returns>0..shardCount-1 的索引。</returns>
    public static int ToShard(object? value, int shardCount)
    {
        if (shardCount <= 0) throw new ArgumentOutOfRangeException(nameof(shardCount));
        if (value is null) return 0;

        var hash = value switch
        {
            sbyte or byte or short or ushort or int or uint or long or ulong =>
                ToNonNegative(Convert.ToInt64(value, CultureInfo.InvariantCulture)),
            string text => Fnv1a(text),
            IFormattable formattable => Fnv1a(formattable.ToString(null, CultureInfo.InvariantCulture)),
            _ => Fnv1a(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty)
        };
        return (int)(hash % (ulong)shardCount);
    }

    private static ulong ToNonNegative(long value) =>
        value == long.MinValue ? (ulong)long.MaxValue + 1 : (ulong)Math.Abs(value);

    private static ulong Fnv1a(string text)
    {
        const ulong offset = 14_695_981_039_346_656_037UL;
        const ulong prime = 1_099_511_628_211UL;
        var hash = offset;
        foreach (var c in Encoding.UTF8.GetBytes(text))
        {
            hash ^= c;
            hash *= prime;
        }
        return hash;
    }
}
