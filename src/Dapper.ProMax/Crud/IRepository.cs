namespace Dapper.ProMax.Crud;

/// <summary>
/// 泛型仓储（object 主键便捷面），继承强类型接口。
/// </summary>
/// <typeparam name="T">实体类型。</typeparam>
public interface IRepository<T> : IRepository<T, object> where T : class
{
}
