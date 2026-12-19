using Dapper.ProMax.Mapping;

namespace Dapper.ProMax.Sqlite.UnitTests;

/// <summary>动态查询与分页验证用实体。</summary>
[Table("q_item")]
public sealed class QueryTestEntity
{
    [ExplicitKey]
    public int Id { get; set; }

    [Column("name")]
    public string Name { get; set; } = string.Empty;

    [Column("score")]
    public int Score { get; set; }
}
