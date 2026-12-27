using ProMax.Dapper.Abstractions;
using ProMax.Dapper.Crud;
using ProMax.Dapper.DependencyInjection;
using ProMax.Dapper.Dialects;
using ProMax.Dapper.Guard;
using ProMax.Dapper.Mapping;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace ProMax.Dapper.UnitTests;

/// <summary>
/// PM-1 机制对拍：用中立替身类型验证核心异常翻译机制，不引用 Edu 业务类型（核心厂商中立）。
/// 覆盖宿主前置规则优先、WriteFactory 写路径经 IFaultGuard、多库子容器规则继承、versionAlreadyBumped 参数化。
/// </summary>
public sealed class Pm1MechanismCrossCheckTests
{
    /// <summary>宿主侧唯一冲突替身（代替宿主 Contracts 异常）。</summary>
    private sealed class HostUniqueViolationException : Exception
    {
        /// <summary>创建宿主唯一冲突替身。</summary>
        /// <param name="message">消息。</param>
        /// <param name="inner">内部异常。</param>
        public HostUniqueViolationException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>宿主侧并发冲突替身。</summary>
    private sealed class HostConcurrencyException : Exception
    {
        /// <summary>创建宿主并发冲突替身。</summary>
        /// <param name="message">消息。</param>
        /// <param name="inner">内部异常。</param>
        public HostConcurrencyException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>宿主侧存储故障替身。</summary>
    private sealed class HostFaultException : Exception
    {
        /// <summary>创建宿主存储故障替身。</summary>
        /// <param name="message">消息。</param>
        /// <param name="inner">内部异常。</param>
        public HostFaultException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>厂商侧异常替身：携带 Number，模拟 MySqlException 的按号判定，不依赖具体厂商类型。</summary>
    private sealed class SurrogateDbException : Exception
    {
        /// <summary>获取错误号。</summary>
        public int Number { get; }

        /// <summary>创建厂商异常替身。</summary>
        /// <param name="number">错误号。</param>
        /// <param name="message">消息。</param>
        public SurrogateDbException(int number, string message) : base(message) => Number = number;
    }

    /// <summary>记录型守卫：统计 ExecuteAsync 调用次数，验证写路径是否经过 IFaultGuard。</summary>
    private sealed class RecordingFaultGuard : IFaultGuard
    {
        /// <summary>获取调用次数。</summary>
        public int CallCount { get; private set; }

        /// <inheritdoc />
        public async Task<TResult> ExecuteAsync<TResult>(Func<Task<TResult>> work, CancellationToken ct = default)
        {
            CallCount++;
            return await work().ConfigureAwait(false);
        }
    }

    [Table("pm1_crosscheck_sample")]
    private sealed class VersionedSample : EntityBase<long>
    {
        [Version]
        public long RowVersion { get; set; }
    }

    private static ConfigurableFaultGuard CreateGuard(FaultGuardOptions options)
        => new(Options.Create(options));

    private static WriteFactory CreateFactory(FakeSession session, IFaultGuard guard, bool versionAlreadyBumped = false)
        => new(session, new ReflectionMetadataProvider(), MappingRegistry.Ambient,
            MySqlDialect.Instance, new EntityQueryPolicy(), guard, versionAlreadyBumped);

    /// <summary>验证宿主前置规则按 Number 优先于厂商规则（唯一键 1062）。</summary>
    [Fact]
    public void Test_HostPrependUniqueRuleWinsOverVendorRuleByNumber()
    {
        var options = new FaultGuardOptions();
        options.MapUniqueViolation("vendor-1062", ex => ex is SurrogateDbException { Number: 1062 });
        options.PrependMap("host-1062",
            ex => ex is SurrogateDbException { Number: 1062 },
            ex => new HostUniqueViolationException("host-unique-1062", ex));
        var guard = CreateGuard(options);

        var ex = Should.Throw<HostUniqueViolationException>(() =>
            guard.ExecuteAsync<int>(() => throw new SurrogateDbException(1062, "no keyword in message"))
                .GetAwaiter().GetResult());

        ex.Message.ShouldBe("host-unique-1062");
        ex.InnerException.ShouldBeOfType<SurrogateDbException>();
        options.Rules[0].Name.ShouldBe("host-1062", "宿主规则必须插在厂商规则之前");
        options.Rules[1].Name.ShouldBe("vendor-1062", "厂商规则保留为兜底");
    }

    /// <summary>验证宿主前置规则按 Number 优先于厂商规则（锁冲突 1205/1213）。</summary>
    /// <param name="number">错误号（1205 或 1213）。</param>
    [Theory]
    [InlineData(1205)]
    [InlineData(1213)]
    public void Test_HostPrependConcurrencyRuleWinsOverVendorRuleByNumber(int number)
    {
        var options = new FaultGuardOptions();
        options.MapConcurrency("vendor-lock", ex => ex is SurrogateDbException { Number: 1205 or 1213 });
        options.PrependMap("host-lock",
            ex => ex is SurrogateDbException { Number: 1205 or 1213 },
            ex => new HostConcurrencyException("host-lock", ex));
        var guard = CreateGuard(options);

        var ex = Should.Throw<HostConcurrencyException>(() =>
            guard.ExecuteAsync<int>(() => throw new SurrogateDbException(number, "plain message"))
                .GetAwaiter().GetResult());

        ex.Message.ShouldBe("host-lock");
        ex.InnerException.ShouldBeOfType<SurrogateDbException>();
        options.Rules[0].Name.ShouldBe("host-lock", "宿主规则必须插在厂商规则之前");
    }

    /// <summary>验证宿主规则未命中时厂商规则仍作为兜底生效。</summary>
    [Fact]
    public void Test_VendorRuleRemainsFallbackWhenHostRuleDoesNotMatch()
    {
        var options = new FaultGuardOptions();
        options.MapUniqueViolation("vendor-1062", ex => ex is SurrogateDbException { Number: 1062 });
        options.PrependMap("host-1062",
            ex => ex is SurrogateDbException { Number: 1062 } &&
                  ex.Message.Contains("edu", StringComparison.Ordinal),
            ex => new HostUniqueViolationException("host", ex));
        var guard = CreateGuard(options);

        Should.Throw<UniqueViolationException>(() =>
            guard.ExecuteAsync<int>(() => throw new SurrogateDbException(1062, "vendor-only"))
                .GetAwaiter().GetResult());
    }

    /// <summary>验证 WriteFactory.Repo 写路径经 IFaultGuard 翻译。</summary>
    [Fact]
    public async Task Test_RepoWritePathGoesThroughFaultGuard()
    {
        var session = new FakeSession { ThrowOnExecuteIndex = 0 };
        var options = new FaultGuardOptions();
        options.Map("host-write-fault",
            ex => ex is InvalidOperationException,
            ex => new HostFaultException("host-fault", ex));
        var factory = CreateFactory(session, CreateGuard(options));

        await Should.ThrowAsync<HostFaultException>(() =>
            factory.Repo<VersionedSample>().InsertAsync(new VersionedSample { Id = 1 }));
    }

    /// <summary>验证 WriteFactory.Extended 写路径经 IFaultGuard 翻译。</summary>
    [Fact]
    public async Task Test_ExtendedWritePathGoesThroughFaultGuard()
    {
        var session = new FakeSession { ThrowOnExecuteIndex = 0 };
        var options = new FaultGuardOptions();
        options.Map("host-write-fault",
            ex => ex is InvalidOperationException,
            ex => new HostFaultException("host-fault", ex));
        var factory = CreateFactory(session, CreateGuard(options));

        await Should.ThrowAsync<HostFaultException>(() =>
            factory.Extended<VersionedSample>().UpdateColumnsAsync(
                v => new VersionedSample { RowVersion = v.RowVersion + 1 },
                v => v.Id == 1,
                DateTime.UtcNow));
    }

    /// <summary>验证 Repo 读路径不经过 IFaultGuard（维持现状，仅写路径经守卫）。</summary>
    [Fact]
    public async Task Test_RepoReadPathBypassesFaultGuard()
    {
        var session = new FakeSession();
        var recorder = new RecordingFaultGuard();
        var repo = CreateFactory(session, recorder).Repo<VersionedSample>();

        await repo.GetAsync(1);
        await repo.ExistsAsync(1);

        recorder.CallCount.ShouldBe(0, "读路径应原样转发，不经 IFaultGuard");
    }

    /// <summary>验证 versionAlreadyBumped 默认 false：更新后内存版本自增。</summary>
    [Fact]
    public async Task Test_VersionAlreadyBumpedDefaultsToFalse()
    {
        var session = new FakeSession { ExecuteResult = 1 };
        var factory = CreateFactory(session, CreateGuard(new FaultGuardOptions()));
        var entity = new VersionedSample { Id = 1, RowVersion = 5 };

        await factory.Repo<VersionedSample>().UpdateAsync(entity);

        entity.RowVersion.ShouldBe(6, "默认语义：内存版本 ++");
    }

    /// <summary>验证 versionAlreadyBumped 为 true：调用方已推进版本时仓储不再自增。</summary>
    [Fact]
    public async Task Test_VersionAlreadyBumpedTrueKeepsCallerVersion()
    {
        var session = new FakeSession { ExecuteResult = 1 };
        var factory = CreateFactory(session, CreateGuard(new FaultGuardOptions()), versionAlreadyBumped: true);
        var entity = new VersionedSample { Id = 1, RowVersion = 6 };

        await factory.Repo<VersionedSample>().UpdateAsync(entity);

        entity.RowVersion.ShouldBe(6, "宿主语义：调用方版本已推进，仓储不再 ++");
    }

    /// <summary>验证多库子容器继承宿主前置规则，IFaultGuard 翻译行为与单库一致。</summary>
    [Fact]
    public async Task Test_MultiDatabaseChildContainerInheritsHostPrependedRule()
    {
        var services = new ServiceCollection();
        services.Configure<FaultGuardOptions>(o => o.PrependMap("host-1062",
            ex => ex is SurrogateDbException { Number: 1062 },
            ex => new HostUniqueViolationException("host-from-child", ex)));
        services.AddMultiDatabase(m =>
            m.Add("dbA", s => s.AddDapperProMax(o => o.ConnectionStrings.Primary = "Server=localhost;")));
        using var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IDatabaseRegistry>();

        await registry.Get("dbA").ExecuteAsync(async (sp, _) =>
        {
            var guard = sp.GetRequiredService<IFaultGuard>();
            var ex = await Should.ThrowAsync<HostUniqueViolationException>(() =>
                guard.ExecuteAsync<int>(() => throw new SurrogateDbException(1062, "plain")));
            ex.Message.ShouldBe("host-from-child");
            return 0;
        }, default);
    }
}
