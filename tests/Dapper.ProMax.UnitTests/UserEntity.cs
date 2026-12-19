using Dapper.ProMax.Crud;
using Dapper.ProMax.Mapping;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.UnitTests;

[Table("edu_user")]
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
