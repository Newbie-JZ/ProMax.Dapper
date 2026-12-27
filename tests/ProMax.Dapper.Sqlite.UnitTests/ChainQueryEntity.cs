using ProMax.Dapper.Mapping;

namespace ProMax.Dapper.Sqlite.UnitTests;

/// <summary>链式查询端到端测试主表实体。</summary>
[Table("chain_user")]
internal sealed class ChainQueryEntity
{
    [Key]
    public long Id { get; set; }

    [Column("user_name")]
    public string Name { get; set; } = string.Empty;

    public int Score { get; set; }

    [SoftDelete]
    public bool IsDeleted { get; set; }

    [Version]
    public int Version { get; set; }
}
