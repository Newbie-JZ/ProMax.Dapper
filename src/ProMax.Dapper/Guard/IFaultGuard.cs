namespace ProMax.Dapper.Guard;

/// <summary>
/// 厂商异常翻译契约：把存储层故障翻译为中立异常，业务异常原样穿透。
/// 核心库只定义契约，具体实现由数据库 Provider 提供。
/// </summary>
public interface IFaultGuard
{
    /// <summary>执行工作并把存储故障翻译为 <see cref="TruthSourceUnavailableException"/>。</summary>
    /// <typeparam name="TResult">结果类型。</typeparam>
    /// <param name="work">要执行的工作。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>工作结果。</returns>
    Task<TResult> ExecuteAsync<TResult>(Func<Task<TResult>> work, CancellationToken ct = default);
}
