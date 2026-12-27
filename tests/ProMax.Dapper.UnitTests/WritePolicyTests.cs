using ProMax.Dapper.Crud;
using ProMax.Dapper.Dialects;
using ProMax.Dapper.Mapping;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.UnitTests;

public class WritePolicyTests
{
    [Fact]
    public void IgnoreNull列值为null时不进INSERT()
    {
        var metadata = new ReflectionMetadataProvider().Get<PolicySample>();
        var entity = new PolicySample { Id = 0, Name = "a", Optional = null };
        var (sql, _) = SqlBuilder.BuildInsert(metadata, entity, MySqlDialect.Instance);

        sql.ShouldContain("`name`");
        sql.ShouldNotContain("`optional`");
    }

    [Fact]
    public void IgnoreNull列值非null时正常写入()
    {
        var metadata = new ReflectionMetadataProvider().Get<PolicySample>();
        var entity = new PolicySample { Id = 0, Name = "a", Optional = "x" };
        var (sql, _) = SqlBuilder.BuildInsert(metadata, entity, MySqlDialect.Instance);
        sql.ShouldContain("`optional`");
    }

    [Fact]
    public void IgnoreDefault列值为0时不进INSERT()
    {
        var metadata = new ReflectionMetadataProvider().Get<PolicySample>();
        var entity = new PolicySample { Id = 0, Name = "a", Count = 0 };
        var (sql, _) = SqlBuilder.BuildInsert(metadata, entity, MySqlDialect.Instance);
        sql.ShouldNotContain("`count`");
    }
}
