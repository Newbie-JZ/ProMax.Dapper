using Microsoft.Extensions.DependencyInjection;

namespace Dapper.ProMax.Abstractions;

/// <summary>
/// 一个具名数据库：独立的作用域工厂，可解析该库专属的仓储、会话与工作单元。
/// <para>作用域由调用方创建与释放；在作用域内解析的服务共享同一事务上下文。</para>
/// </summary>
public interface IDatabase
{
    /// <summary>数据库唯一标识。</summary>
    string Name { get; }

    /// <summary>创建该库的服务作用域。</summary>
    /// <returns>服务作用域。</returns>
    IServiceScope CreateScope();

    /// <summary>在该库的一个作用域内执行委托，自动创建并释放作用域。</summary>
    /// <typeparam name="TResult">委托返回值类型。</typeparam>
    /// <param name="work">接收该库服务提供者的委托。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>委托结果。</returns>
    Task<TResult> ExecuteAsync<TResult>(
        Func<IServiceProvider, CancellationToken, Task<TResult>> work, CancellationToken ct = default);
}
