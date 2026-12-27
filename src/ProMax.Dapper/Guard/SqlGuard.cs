using System.Text.RegularExpressions;
using ProMax.Dapper.Abstractions;
using Microsoft.Extensions.Options;

namespace ProMax.Dapper.Guard;

/// <summary>
/// SQL 安全门禁实现：拦截无 WHERE 的 UPDATE / DELETE。
/// 使用正则剥离注释后判断语句开头，避免误伤带 WHERE 的正常语句。
/// </summary>
public sealed class SqlGuard : ISqlGuard
{
    private static readonly Regex LineComment = new(@"--[^\r\n]*", RegexOptions.Compiled);
    private static readonly Regex BlockComment = new(@"/\*.*?\*/", RegexOptions.Compiled | RegexOptions.Singleline);
    private readonly SqlGuardOptions _options;

    /// <summary>创建门禁。</summary>
    /// <param name="options">门禁配置。</param>
    public SqlGuard(IOptions<SqlGuardOptions> options) => _options = options.Value;

    /// <inheritdoc />
    public void Validate(CommandSpec command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (!_options.Enabled) return;

        var sql = BlockComment.Replace(LineComment.Replace(command.Sql, string.Empty), string.Empty).Trim();
        if (sql.Length == 0) return;

        if (_options.BlockBareUpdate && IsBareDml(sql, "UPDATE"))
        {
            throw new DangerousSqlException("检测到无 WHERE 条件的 UPDATE，拒绝执行全表更新。");
        }
        if (_options.BlockBareDelete && IsBareDml(sql, "DELETE"))
        {
            throw new DangerousSqlException("检测到无 WHERE 条件的 DELETE，拒绝执行全表删除。");
        }
    }

    private static bool IsBareDml(string sql, string verb)
    {
        if (!sql.StartsWith(verb, StringComparison.OrdinalIgnoreCase)) return false;
        // 动词后必须跟空白（避免误匹配 updated_at 等标识符）。
        if (sql.Length > verb.Length && !char.IsWhiteSpace(sql[verb.Length])) return false;
        return !Regex.IsMatch(sql, @"\bWHERE\b", RegexOptions.IgnoreCase);
    }
}
