namespace Dapper.ProMax.Ids;

/// <summary>
/// 雪花算法 ID 生成器：生成趋势递增的 64 位全局唯一 ID。
/// </summary>
public interface ISnowflakeIdGenerator
{
    /// <summary>生成下一个 ID。</summary>
    /// <returns>long 型唯一 ID。</returns>
    long NextId();
}
