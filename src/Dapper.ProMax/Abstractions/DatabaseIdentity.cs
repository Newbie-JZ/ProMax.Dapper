using Dapper.ProMax.Session;

namespace Dapper.ProMax.Abstractions;

/// <summary>
/// 数据库标识：注入到工作单元，用于将环境事务帧隔离到各自数据库槽。
/// <para>单库场景使用 <see cref="Default"/>；多库由宿主按库注册具名实例。</para>
/// </summary>
/// <param name="Name">数据库唯一标识。</param>
public sealed record DatabaseIdentity(string Name)
{
    /// <summary>默认库标识。</summary>
    public static readonly DatabaseIdentity Default = new(AmbientSessionContext.DefaultDatabase);
}
