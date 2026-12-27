namespace ProMax.Dapper.Mapping;

/// <summary>
/// 自增主键实体基类：long 主键由数据库自增生成，含审计字段与软删除。
/// </summary>
public abstract class AutoIncrementEntity : EntityBase<long>
{
}
