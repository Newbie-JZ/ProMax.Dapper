namespace ProMax.Dapper.Guard;

/// <summary>
/// 存储层乐观并发冲突的中立异常：版本 CAS 命中 0 行、或厂商事务冲突翻译而来。
/// 与 <see cref="Crud.OptimisticConcurrencyException"/> 并存：后者为仓储层强类型异常，
/// 本类型用于经 IFaultGuard 映射的厂商冲突（如 PG 40001 序列化失败）。
/// </summary>
public sealed class StorageConcurrencyException : Exception
{
    /// <summary>创建异常。</summary>
    /// <param name="message">消息。</param>
    /// <param name="innerException">原始异常。</param>
    public StorageConcurrencyException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
