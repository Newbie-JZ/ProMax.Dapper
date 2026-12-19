using System.Data;
using Dapper.ProMax.Mapping;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.UnitTests;

public class JsonTypeHandlerTests
{
    [Fact]
    public void 序列化与反序列化往返一致()
    {
        var handler = new JsonTypeHandler<SamplePayload>();
        var original = new SamplePayload { Name = "测试", Count = 3 };

        var parameter = new FakeParameter();
        handler.SetValue(parameter, original);
        parameter.Value.ShouldBe("{\"name\":\"测试\",\"count\":3}");

        var parsed = handler.Parse(parameter.Value!);
        parsed!.Name.ShouldBe("测试");
        parsed.Count.ShouldBe(3);
    }

    [Fact]
    public void null值写为DBNull()
    {
        var handler = new JsonTypeHandler<SamplePayload>();
        var parameter = new FakeParameter();
        handler.SetValue(parameter, null);
        parameter.Value.ShouldBe(DBNull.Value);
        handler.Parse(DBNull.Value).ShouldBeNull();
    }
}
