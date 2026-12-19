namespace Dapper.ProMax.Crud;

/// <summary>乐观锁并发冲突：版本不匹配导致更新影响 0 行。</summary>
public sealed class OptimisticConcurrencyException : InvalidOperationException
{
    /// <summary>创建并发异常。</summary>
    /// <param name="entityType">实体类型名。</param>
    public OptimisticConcurrencyException(string entityType)
        : base($"实体 {entityType} 更新时版本不匹配，数据已被其他操作修改。")
    {
    }
}
