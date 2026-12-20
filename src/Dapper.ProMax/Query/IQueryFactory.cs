namespace Dapper.ProMax.Query;

/// <summary>
/// 链式查询入口：按实体类型创建查询构造器，提供默认与绕过软删两种视图。
/// </summary>
public interface IQueryFactory
{
    /// <summary>创建查询（默认排除软删行）。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <returns>查询构造器。</returns>
    IQuery<T> Query<T>() where T : class;

    /// <summary>创建查询（含已软删行，仅供登记的豁免路径使用）。</summary>
    /// <typeparam name="T">实体类型。</typeparam>
    /// <returns>查询构造器。</returns>
    IQuery<T> QueryIgnoringSoftDelete<T>() where T : class;
}
