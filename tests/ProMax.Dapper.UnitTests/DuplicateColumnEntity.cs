using ProMax.Dapper.Crud;
using ProMax.Dapper.Mapping;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.UnitTests;

public sealed class DuplicateColumnEntity
{
    [Column("same")]
    public int First { get; set; }

    [Column("same")]
    public int Second { get; set; }
}
