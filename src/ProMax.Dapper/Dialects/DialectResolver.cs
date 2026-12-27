namespace ProMax.Dapper.Dialects;

/// <summary>
/// 默认方言的唯一决策点：所有「方言为空」的兜底均经由此处。
/// 修改默认行为只需调整 <see cref="Default"/>，无需全局搜索。
/// </summary>
public static class DialectResolver
{
    /// <summary>默认方言（MySQL），保持主库历史行为；专项 Provider 通过 DI 替换覆盖。</summary>
    public static IDbDialect Default => MySqlDialect.Instance;

    /// <summary>解析方言：为空时返回 <see cref="Default"/>。</summary>
    /// <param name="dialect">调用方传入的方言，可为空。</param>
    /// <returns>非空的方言实例。</returns>
    public static IDbDialect Resolve(IDbDialect? dialect) => dialect ?? Default;
}
