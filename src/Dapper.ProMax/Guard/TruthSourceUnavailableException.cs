namespace Dapper.ProMax.Guard;

/// <summary>
/// 存储故障中立异常：由 Provider 的厂商异常翻译层抛出，调用方无需感知具体数据库驱动。
/// 对应上游 503 truth_source_unavailable 语义。
/// </summary>
public sealed class TruthSourceUnavailableException : Exception
{
    /// <summary>创建异常。</summary>
    /// <param name="message">故障描述。</param>
    /// <param name="inner">原始厂商异常。</param>
    public TruthSourceUnavailableException(string message, Exception inner) : base(message, inner)
    {
    }
}
