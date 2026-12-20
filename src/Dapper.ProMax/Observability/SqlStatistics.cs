using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Dapper.ProMax.Observability;

/// <summary>
/// 内存 SQL 统计实现：按归一化 SQL 模板聚合，线程安全，零第三方依赖。
/// </summary>
public sealed class SqlStatistics : ISqlStatistics
{
    private readonly ConcurrentDictionary<string, Entry> _entries = new();

    /// <inheritdoc />
    public void Record(string sql, TimeSpan elapsed, bool failed)
    {
        if (string.IsNullOrWhiteSpace(sql)) return;
        var key = Normalize(sql);
        var entry = _entries.GetOrAdd(key, _ => new Entry());
        lock (entry)
        {
            entry.Count++;
            entry.TotalMs += elapsed.TotalMilliseconds;
            entry.MaxMs = Math.Max(entry.MaxMs, elapsed.TotalMilliseconds);
            if (failed) entry.Errors++;
        }
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, SqlStatSnapshot> Snapshot()
    {
        var result = new Dictionary<string, SqlStatSnapshot>(StringComparer.Ordinal);
        foreach (var (key, entry) in _entries)
        {
            lock (entry)
            {
                result[key] = new SqlStatSnapshot(entry.Count, entry.TotalMs, entry.MaxMs, entry.Errors);
            }
        }
        return result;
    }

    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.Compiled);

    private static string Normalize(string sql) => Whitespace.Replace(sql.Trim(), " ");

    private sealed class Entry
    {
        public long Count;
        public double TotalMs;
        public double MaxMs;
        public long Errors;
    }
}
