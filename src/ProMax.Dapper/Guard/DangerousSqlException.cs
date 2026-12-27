namespace ProMax.Dapper.Guard;

/// <summary>危险 SQL 被安全门禁拦截。</summary>
public sealed class DangerousSqlException : InvalidOperationException
{
    /// <summary>创建异常。</summary>
    /// <param name="reason">拦截原因。</param>
    public DangerousSqlException(string reason) : base($"ProMax.Dapper 安全门禁拦截：{reason}")
    {
    }
}
