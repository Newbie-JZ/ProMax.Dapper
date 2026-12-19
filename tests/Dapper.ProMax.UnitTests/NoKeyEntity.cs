using Dapper.ProMax.Crud;
using Dapper.ProMax.Mapping;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.UnitTests;

public sealed class NoKeyEntity
{
    public int Value { get; set; }
}
