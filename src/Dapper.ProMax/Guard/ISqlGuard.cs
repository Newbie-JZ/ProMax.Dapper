using Dapper.ProMax.Abstractions;

namespace Dapper.ProMax.Guard;

/// <summary>
/// SQL 安全门禁：在命令执行前检查危险 SQL（如无 WHERE 的 UPDATE/DELETE）。
/// </summary>
public interface ISqlGuard
{
    /// <summary>校验命令；危险 SQL 抛出异常。</summary>
    /// <param name="command">命令描述。</param>
    void Validate(CommandSpec command);
}
