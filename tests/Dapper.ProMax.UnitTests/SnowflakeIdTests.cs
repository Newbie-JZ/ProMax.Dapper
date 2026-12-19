using Dapper.ProMax.Ids;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.UnitTests;

public class SnowflakeIdTests
{
    [Fact]
    public void 生成的ID趋势递增且唯一()
    {
        var generator = new SnowflakeIdGenerator(new SnowflakeOptions { WorkerId = 1, DatacenterId = 2 });
        var ids = Enumerable.Range(0, 1000).Select(_ => generator.NextId()).ToList();

        ids.Distinct().Count().ShouldBe(1000);
        for (var i = 1; i < ids.Count; i++) ids[i].ShouldBeGreaterThan(ids[i - 1]);
    }

    [Fact]
    public void 不同节点的ID不冲突()
    {
        var a = new SnowflakeIdGenerator(new SnowflakeOptions { WorkerId = 1, DatacenterId = 1 });
        var b = new SnowflakeIdGenerator(new SnowflakeOptions { WorkerId = 2, DatacenterId = 1 });
        a.NextId().ShouldNotBe(b.NextId());
    }

    [Fact]
    public void 非法节点ID被拒绝()
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            new SnowflakeIdGenerator(new SnowflakeOptions { WorkerId = 32 }));
        Should.Throw<ArgumentOutOfRangeException>(() =>
            new SnowflakeIdGenerator(new SnowflakeOptions { DatacenterId = -1 }));
    }

    [Fact]
    public void 多线程生成仍然唯一()
    {
        var generator = new SnowflakeIdGenerator(new SnowflakeOptions());
        var ids = new System.Collections.Concurrent.ConcurrentBag<long>();
        Parallel.For(0, 2000, _ => ids.Add(generator.NextId()));
        ids.Distinct().Count().ShouldBe(2000);
    }
}
