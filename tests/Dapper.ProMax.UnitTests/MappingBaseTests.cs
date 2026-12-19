using Dapper.ProMax.Mapping;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.UnitTests;

public class MappingBaseTests
{
    [Fact]
    public void AutoIncrement注解被识别为自增主键()
    {
        var metadata = new ReflectionMetadataProvider().Get<AutoIncrementEntitySample>();
        metadata.PrimaryKey.ShouldNotBeNull();
        metadata.PrimaryKey!.IsIdentity.ShouldBeTrue();
        metadata.IdentityKey.ShouldNotBeNull();
    }

    [Fact]
    public void 自增主键不进写列清单()
    {
        var metadata = new ReflectionMetadataProvider().Get<AutoIncrementEntitySample>();
        metadata.WritableColumns.ShouldNotContain(c => c.MemberName == nameof(AutoIncrementEntitySample.Id));
    }

    [Fact]
    public void 审计字段自动填充()
    {
        var entity = new AutoIncrementEntitySample();
        var now = DateTimeOffset.UtcNow;
        AuditFields.OnInsert(entity, now);
        entity.CreatedAt.ShouldBe(now);
        entity.UpdatedAt.ShouldBe(now);

        var later = now.AddMinutes(1);
        AuditFields.OnUpdate(entity, later);
        entity.CreatedAt.ShouldBe(now, "更新不应改创建时间");
        entity.UpdatedAt.ShouldBe(later);
    }

    [Fact]
    public void 雪花实体主键为非自增()
    {
        var metadata = new ReflectionMetadataProvider().Get<SnowflakeEntitySample>();
        metadata.PrimaryKey.ShouldNotBeNull();
        metadata.PrimaryKey!.IsIdentity.ShouldBeFalse();
        metadata.WritableColumns.ShouldContain(c => c.MemberName == nameof(SnowflakeEntitySample.Id));
    }
}

