using Dapper.ProMax.Abstractions;

namespace Dapper.ProMax.Caching;

/// <summary>
/// 提交后缓存失效端口：写服务登记标签，真正删除发生在根事务提交成功之后。
/// </summary>
public interface ICacheInvalidator
{
    /// <summary>登记标签失效（提交后执行）。</summary>
    /// <param name="tag">标签。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>登记完成。</returns>
    Task InvalidateTagAsync(string tag, CancellationToken ct = default);
}
