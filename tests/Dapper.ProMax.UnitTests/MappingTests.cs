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

public sealed class NoKeyEntity
{
    public int Value { get; set; }
}

public sealed class DuplicateColumnEntity
{
    [Column("same")]
    public int First { get; set; }

    [Column("same")]
    public int Second { get; set; }
}

public class MappingTests
{
    private readonly ReflectionMetadataProvider _provider = new();

    [Fact]
    public void 元数据解析特性与snake_并排除计算列()
    {
        var metadata = _provider.Get<UserEntity>();

        metadata.TableName.ShouldBe("edu_user");
        metadata.FindByColumnName("user_name")!.MemberName.ShouldBe("Name");
        metadata.FindByColumnName("login_count")!.ColumnName.ShouldBe("login_count");
        metadata.FindByColumnName("display_name")!.IsComputed.ShouldBeTrue();
        metadata.WritableColumns.Select(c => c.ColumnName).ShouldBe(new[] { "user_name", "login_count" });
        metadata.IdentityKey!.MemberName.ShouldBe("Id");
    }

    [Fact]
    public void 更新语句不含计算列与主键赋值()
    {
        var metadata = _provider.Get<UserEntity>();
        var (sql, _) = SqlBuilder.BuildUpdate(metadata, new UserEntity { Id = 7, Name = "a" });

        sql.ShouldContain("`user_name` = @user_name");
        sql.ShouldContain("WHERE `id` = @Key");
        sql.ShouldNotContain("display_name");
        sql.ShouldNotContain("`id` = @id");
    }

    [Fact]
    public void 插入语句排除计算列与自增主键并按重命名列取值()
    {
        var metadata = _provider.Get<UserEntity>();
        var (sql, raw) = SqlBuilder.BuildInsert(metadata, new UserEntity
        {
            Id = 9,
            Name = "renamed",
            LoginCount = 3,
            DisplayName = "computed"
        });

        sql.ShouldContain("`user_name`");
        sql.ShouldContain("`login_count`");
        sql.ShouldNotContain("display_name");
        sql.ShouldNotContain("`id`");
        var parameters = (global::Dapper.DynamicParameters)raw;
        parameters.Get<string>("user_name").ShouldBe("renamed");
        metadata.FindByColumnName("user_name")!.MemberName.ShouldBe("Name");
        metadata.FindByMemberName("Name")!.ColumnName.ShouldBe("user_name");
    }

    [Fact]
    public void 类型映射按列名反查成员()
    {
        var metadata = _provider.Get<UserEntity>();
        var map = new ConventionTypeMap(metadata);

        map.GetMember("login_count")!.Property!.Name.ShouldBe("LoginCount");
        map.GetMember("not_exist").ShouldBeNull();
    }

    [Fact]
    public void 无主键与重复列在元数据阶段报错()
    {
        Should.Throw<InvalidOperationException>(() => _provider.Validate<NoKeyEntity>());
        Should.Throw<InvalidOperationException>(() => _provider.Get<DuplicateColumnEntity>());
    }

    [Fact]
    public void 缓存命中后返回同一份元数据()
    {
        _provider.Get<UserEntity>().ShouldBeSameAs(_provider.Get<UserEntity>());
    }
}
