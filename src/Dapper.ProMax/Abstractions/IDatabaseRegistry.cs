namespace Dapper.ProMax.Abstractions;

/// <summary>
/// 多库注册表：按名称解析已注册的具名数据库。
/// <para>每个数据库拥有独立的作用域与事务上下文，互不串扰。</para>
/// </summary>
public interface IDatabaseRegistry
{
    /// <summary>所有已注册数据库的名称。</summary>
    IReadOnlyCollection<string> Names { get; }

    /// <summary>按名称取数据库。</summary>
    /// <param name="name">数据库名称。</param>
    /// <returns>具名数据库。</returns>
    /// <exception cref="KeyNotFoundException">名称未注册时抛出。</exception>
    IDatabase Get(string name);

    /// <summary>尝试按名称取数据库。</summary>
    /// <param name="name">数据库名称。</param>
    /// <param name="database">命中的数据库；未命中为 <see langword="null"/>。</param>
    /// <returns>命中返回 <see langword="true"/>。</returns>
    bool TryGet(string name, out IDatabase? database);
}
