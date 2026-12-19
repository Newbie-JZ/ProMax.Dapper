using Dapper.ProMax.Crud;
using Dapper.ProMax.Mapping;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.UnitTests;

public sealed class DuplicateColumnEntity
{
    [Column("same")]
    public int First { get; set; }

    [Column("same")]
    public int Second { get; set; }
}
