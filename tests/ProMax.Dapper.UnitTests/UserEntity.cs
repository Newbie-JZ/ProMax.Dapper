using ProMax.Dapper.Crud;
using ProMax.Dapper.Mapping;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.UnitTests;

[Table("dpm_user")]
public sealed class UserEntity
{
    [Key]
    public long Id { get; set; }

    [Column("user_name")]
    public string Name { get; set; } = string.Empty;

    public int LoginCount { get; set; }

    [Computed]
    public string DisplayName { get; set; } = string.Empty;
}
