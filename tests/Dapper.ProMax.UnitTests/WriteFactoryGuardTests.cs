using Dapper.ProMax.Crud;
using Dapper.ProMax.Dialects;
using Dapper.ProMax.Guard;
using Dapper.ProMax.Mapping;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace Dapper.ProMax.UnitTests;

/// <summary>验证 IWriteFactory 的写路径异常经 IFaultGuard 翻译（跨框架语义对齐）。</summary>
public sealed class WriteFactoryGuardTests
{
    [Table("wf_guard_sample")]
    private sealed class VersionedSample : EntityBase<long>
    {
        [Version]
        public long RowVersion { get; set; }
    }

    private sealed class HostConcurrencyException : Exception
    {
        public HostConcurrencyException(string message, Exception inner) : base(message, inner) { }
    }

    private static WriteFactory CreateFactory(FakeSession session, IFaultGuard guard) =>
        new(session, new ReflectionMetadataProvider(), MappingRegistry.Ambient,
            MySqlDialect.Instance, new EntityQueryPolicy(), guard);

    [Fact]
    public async Task UpdateAsync的乐观锁异常经故障守卫翻译为宿主异常()
    {
        var session = new FakeSession { ExecuteResult = 0 }; // 命中 0 行 → 并发异常
        var options = new FaultGuardOptions();
        options.Map("host-concurrency",
            ex => ex is OptimisticConcurrencyException,
            ex => new HostConcurrencyException("宿主并发冲突", ex));
        var guard = new ConfigurableFaultGuard(Options.Create(options));
        var factory = CreateFactory(session, guard);
        var entity = new VersionedSample { Id = 1, RowVersion = 1 };

        var ex = await Should.ThrowAsync<HostConcurrencyException>(() => factory.UpdateAsync(entity));
        ex.Message.ShouldBe("宿主并发冲突");
        ex.InnerException.ShouldBeOfType<OptimisticConcurrencyException>();
    }

    [Fact]
    public async Task InsertAsync的写故障经故障守卫翻译()
    {
        var session = new FakeSession { ThrowOnExecuteIndex = 0 };
        var options = new FaultGuardOptions();
        options.Map("host-write-fault",
            ex => ex is InvalidOperationException,
            ex => new TruthSourceUnavailableException("宿主存储故障", ex));
        var guard = new ConfigurableFaultGuard(Options.Create(options));
        var factory = CreateFactory(session, guard);
        var entity = new VersionedSample { Id = 1 };

        await Should.ThrowAsync<TruthSourceUnavailableException>(() => factory.InsertAsync(entity));
    }
    [Fact]
    public async Task 非泛型InsertAsync按实际类型取表名()
    {
        var session = new FakeSession();
        var guard = new ConfigurableFaultGuard(Options.Create(new FaultGuardOptions()));
        var factory = CreateFactory(session, guard);
        EntityBase<long> entity = new VersionedSample { Id = 1, RowVersion = 1 }; // 基类引用
        await factory.InsertAsync(entity);

        session.Commands.ShouldNotBeEmpty();
        session.Commands[0].Sql.ShouldContain("INSERT INTO ");
    }

}
