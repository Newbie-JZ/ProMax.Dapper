using Dapper.ProMax.Caching;

namespace Dapper.ProMax.Abstractions;

/// <summary>
/// 对外统一的命令描述：不暴露 Dapper 类型，便于 R7 门禁与后续 ORM 替换。
/// </summary>
/// <param name="Sql">参数化 SQL 文本。</param>
/// <param name="Parameters">匿名对象、<see cref="System.Collections.IDictionary"/> 或 Dapper 动态参数。</param>
/// <param name="Timeout">命令超时；未设置时用注册的默认值。</param>
/// <param name="PreferReplica">显式倾向只读副本；未配置副本时回落主库。</param>
/// <param name="Cache">查询缓存开关；为 <see langword="null"/> 时不走缓存。</param>
public sealed record CommandSpec(
    string Sql,
    object? Parameters = null,
    TimeSpan? Timeout = null,
    bool PreferReplica = false,
    CacheSpec? Cache = null);
