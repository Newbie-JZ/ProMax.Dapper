using ProMax.Dapper.Mapping;

namespace ProMax.Dapper.Sqlite.UnitTests;

/// <summary>链式查询端到端测试右表实体（JOIN 用）。</summary>
[Table("chain_order")]
internal sealed class ChainQueryOrderEntity
{
    [Key]
    public long Id { get; set; }

    [Column("user_id")]
    public long UserId { get; set; }

    public string Title { get; set; } = string.Empty;
}
