namespace Dapper.ProMax.Guard;

/// <summary>
/// 存储唯一键冲突的中立异常：由异常映射规则把厂商唯一键错误（MySQL 1062 / PG 23505 /
/// SQLite SQLITE_CONSTRAINT_UNIQUE）统一翻译而来。模块 catch 本类型做幂等分支，不感知具体驱动。
/// </summary>
public sealed class UniqueViolationException : Exception
{
    /// <summary>创建异常。</summary>
    /// <param name="message">消息（保留原异常消息以兼容上游响应体）。</param>
    /// <param name="innerException">原始厂商异常。</param>
    public UniqueViolationException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
