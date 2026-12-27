# 使用方案

本文覆盖 ProMax.Dapper 各能力的完整用法。所有示例基于 .NET 10，假设已完成 `README.md` 中的注册。

---

## 1. 实体定义与主键策略

### 1.1 三种主键方式

| 方式 | 注解 / 基类 | 适用场景 |
|---|---|---|
| 自增主键 | `[Key]` + `[AutoIncrement]`，或继承 `AutoIncrementEntity` | 数据库自增 long 主键 |
| 雪花 ID | 继承 `SnowflakeEntity` + 注入 `ISnowflakeIdGenerator` | 分布式、需应用侧生成 |
| 业务主键 | `[ExplicitKey]` | 业务赋值（如编码、GUID） |

```csharp
// 自增主键（推荐）
public sealed class Order : AutoIncrementEntity
{
    [Column("order_no")]
    public string OrderNo { get; set; } = string.Empty;
}

// 雪花 ID
public sealed class Device : SnowflakeEntity
{
    public string Code { get; set; } = string.Empty;
}

// 手动指定
public sealed class Dict
{
    [ExplicitKey]
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}
```

### 1.2 雪花 ID 生成

```csharp
// DI 已默认注册单例
public sealed class IdService(ISnowflakeIdGenerator generator)
{
    public long Next() => generator.NextId();
}

// 自定义节点（多实例部署时每实例不同）
services.AddSingleton<ISnowflakeIdGenerator>(_ =>
    new SnowflakeIdGenerator(new SnowflakeOptions
    {
        DatacenterId = 1,   // 0..31
        WorkerId = 5,       // 0..31
        EpochMilliseconds = 1_577_836_800_000L, // 2020-01-01 UTC
        MaxBackwardMs = 100
    }));
```

> 同一毫秒内序列号自增，溢出等待下一毫秒；时钟回拨超过阈值直接抛异常，不生成重复 ID。

---

## 2. 基础 CRUD

```csharp
public sealed class OrderService(
    IRepository<Order, long> repo,
    IUnitOfWork uow)
{
    public Task<Order?> Get(long id) => repo.GetAsync(id);
    public Task<IReadOnlyList<Order>> GetAll() => repo.GetAllAsync();
    public Task<long> Create(Order order) => repo.InsertAsync(order);
    public Task<int> Update(Order order) => repo.UpdateAsync(order);
    public Task<int> Delete(long id) => repo.DeleteAsync(id);
    public Task<bool> Exists(long id) => repo.ExistsAsync(id);

    // 事务内多步操作（成功提交，异常回滚）
    public Task<long> CreateWithAuditAsync(Order order) =>
        uow.InTransactionAsync(async () =>
        {
            var id = await repo.InsertAsync(order);
            // 其他写操作...
            return id;
        });
}
```

---

## 3. 谓词系统（类型安全动态 WHERE）

### 3.1 支持的操作

| 方法 | 语义 |
|---|---|
| `Eq` / `Ne` | 等于 / 不等于 |
| `Gt` / `Ge` / `Lt` / `Le` | 大于 / 大于等于 / 小于 / 小于等于 |
| `Like` | 模糊匹配（自动包 `%`） |
| `In` | 集合包含 |
| `IsNull` / `IsNotNull` | 空值判断 |
| `And` / `Or` | 逻辑组合 |

### 3.2 示例

```csharp
var predicate = PredicateBuilder<Order>.Ge(x => x.CreatedAt, DateTimeOffset.UtcNow.AddDays(-7))
    .And(PredicateBuilder<Order>.Like(x => x.OrderNo, "SO"));

// 查询与计数
var orders = await queryRepo.QueryAsync(predicate);
var count = await queryRepo.CountAsync(predicate);
```

> 所有值均走 `DynamicParameters`，列名经元数据映射 + 方言引用，杜绝注入。IN 空集合编译为 `1 = 0`。

---

## 4. 分页

### 4.1 偏移分页（返回总数）

```csharp
var page = await queryRepo.QueryPageAsync(
    new PageSpec(Page: 2, PageSize: 20),
    PredicateBuilder<Order>.Ge(x => x.CreatedAt, since));

// page.Items / page.Total / page.Page / page.PageSize
```

### 4.2 键集游标分页（深分页推荐）

```csharp
var first = await queryRepo.QueryCursorPageAsync(
    new CursorPageSpec(OrderByMember: nameof(Order.Id), Take: 20));

var lastId = first.Items[^1].Id;
var second = await queryRepo.QueryCursorPageAsync(
    new CursorPageSpec(nameof(Order.Id), AfterValue: lastId, Take: 20));
```

> 键集分页基于索引 seek，深页保持 O(log N)，避免 `OFFSET` 的 O(N) 扫描退化。

---

## 5. 批量操作

```csharp
// 批量插入（按方言参数上限自动分批）
await bulk.BulkInsertAsync(rows, new BulkOptions(BatchSize: 500));

// 幂等 Upsert（各 Provider 走原生语法）
await bulk.BulkUpsertAsync(rows);

// 批量更新指定列 / 按主键批量删除
await bulk.BulkUpdateAsync(rows, [nameof(Order.OrderNo)]);
await bulk.BulkDeleteByKeyAsync([1L, 2L, 3L]);
```

Provider 专项优化：

| Provider | 触发条件 | 行为 |
|---|---|---|
| MySQL | `BulkStrategy.LoadData` + 大批量 | `LOAD DATA LOCAL INFILE` |
| PostgreSQL | `BulkStrategy.LoadData` + 大批量 | `COPY ... FROM STDIN` |
| SQLite | 默认 | `ON CONFLICT DO UPDATE`，分批受 999 参数上限约束 |

---

## 6. 缓存

### 6.1 声明式缓存

```csharp
public interface IOrderQuery
{
    [Cacheable(Seconds = 60, Tags = ["orders"])]
    Task<IReadOnlyList<Order>> GetHotAsync(CancellationToken ct = default);
}
```

> 经 `DispatchProxyFactory` 创建代理后，方法内查询自动走缓存。显式传入的 `CacheSpec` 优先。

### 6.2 Redis 共享缓存

```csharp
services.AddDapperProMaxRedis(
    o => o.ConnectionStrings.Primary = "...",
    r => { r.ConnectionString = "localhost:6379"; r.KeyPrefix = "dpm:dapper:"; });
```

### 6.3 标签失效

```csharp
public sealed class OrderService(ICacheInvalidator invalidator)
{
    // 登记失效，真正删除在根事务提交成功后
    public Task OnChangedAsync() => invalidator.InvalidateTagAsync("orders");
}
```

---

## 7. 横切能力（MyBatis 生态吸收）

### 7.1 逻辑删除

```csharp
public sealed class Order : AutoIncrementEntity
{
    [SoftDelete]
    public bool IsDeleted { get; set; }
}
```

- 查询 / 计数 / 分页自动追加 `IsDeleted = 0`
- `DeleteAsync` 自动转为 `UPDATE ... SET IsDeleted = 1`

### 7.2 多租户

```csharp
// 宿主实现当前租户
public sealed class TenantProvider(IHttpContextAccessor accessor) : ITenantProvider
{
    public object? CurrentTenantId => accessor.HttpContext?.Items["tenant"];
}

// 实体标记
public sealed class Order : AutoIncrementEntity
{
    [TenantId]
    public long TenantId { get; set; }
}
```

> 查询自动叠加租户条件；未注册 `ITenantProvider` 时不注入过滤。

### 7.3 乐观锁

```csharp
public sealed class Order : AutoIncrementEntity
{
    [Version]
    public long Version { get; set; }
}
```

- `UpdateAsync` 自动带旧版本条件并自增
- 受影响行数为 0 抛 `OptimisticConcurrencyException`

### 7.4 SQL 安全门禁

```csharp
services.Configure<SqlGuardOptions>(o =>
{
    o.Enabled = true;
    o.BlockBareUpdate = true;
    o.BlockBareDelete = true;
});
```

> 拦截无 WHERE 的 UPDATE / DELETE（去注释后判断）。定位为误操作兜底，不替代数据库权限控制。

### 7.5 字段策略

```csharp
public sealed class Order : AutoIncrementEntity
{
    [WritePolicy(WritePolicy.IgnoreNull)]
    public string? Remark { get; set; }

    [WritePolicy(WritePolicy.IgnoreDefault)]
    public int Priority { get; set; }
}
```

### 7.6 类型处理（JSON 列）

```csharp
public sealed class Order : AutoIncrementEntity
{
    [JsonColumn]
    public OrderMeta? Meta { get; set; }
}

// 启动时注册
TypeHandlerRegistry.RegisterFor<Order>();
```

---

## 8. 读写分离与连接路由

```csharp
services.AddDapperProMaxMySql(o =>
{
    o.ConnectionStrings.Primary = "Server=primary;Database=demo;";
    o.ConnectionStrings.Replica = "Server=replica;Database=demo;";
});

// 显式标记倾向副本（未配置副本时自动回落主库）
var cmd = new CommandSpec("SELECT ...", PreferReplica: true);
```

> 不做 SQL 文本自动判定，只按命令标记与配置决定，行为可预测。

---

## 9. 分库分表

```csharp
services.AddDapperProMaxSharding(
    o => o.ConnectionStrings.Primary = "...",
    s => s.AddRule(new ShardingRule(
        LogicalTable: "t_order",
        ShardingMember: nameof(Order.UserId),
        ShardCount: 8,
        DataSourceCount: 2,
        Strategy: ShardingStrategy.Modulo)));

// 解析路由结果
var location = router.Route("t_order", userId);
// location.PhysicalTable   -> t_order_3
// location.DataSourceIndex -> 1
```

> 当前提供路由解析能力；数据源的实际多连接切换需宿主按 `DataSourceIndex` 选择连接串。
> 若需在同一进程内同时接入多个独立数据库（含异构库），用下一节的**多库接入**。

---

## 9.1 多库接入

同一进程内接入多个数据库时，每个库拥有**独立的服务容器与事务上下文**，互不串扰。适用于业务库 + 审计库、多租户分库、异构库（如 MySQL + SQLite）并存。

```csharp
services.AddMultiDatabase(m =>
{
    // 每个库独立装配 Provider（方言 / 连接工厂 / 批量执行器各自隔离）
    m.Add("orders", s => s.AddDapperProMaxMySql(
        o => o.ConnectionStrings.Primary = "Server=db1;Database=orders;"));
    m.Add("audit", s => s.AddDapperProMaxSqlite(
        o => o.ConnectionStrings.Primary = "Data Source=audit.db;"));
});

// 解析注册表，按名称取库
var registry = sp.GetRequiredService<IDatabaseRegistry>();
var orders = registry.Get("orders");

// 在一个作用域内解析该库的仓储 / 会话 / 工作单元
await using var scope = orders.CreateScope();
var repo = scope.ServiceProvider.GetRequiredService<IRepository<Order>>();
var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
```

**事务隔离**：每个库通过注入的 `DatabaseIdentity` 将事务帧写入独立的 `AmbientSessionContext` 槽。即便两个库同时开启事务，各自的 `IUnitOfWork.Current` 也只指向本库会话，不会相互覆盖。

```csharp
// 在委托内执行，作用域自动创建与释放
var total = await registry.Get("audit").ExecuteAsync(async (dbSp, ct) =>
    await dbSp.GetRequiredService<IQueryRepository<AuditLog>>().CountAsync(ct: ct));
```

**行为约定**：

| 场景 | 行为 |
|---|---|
| 名称未注册 | `Get` 抛 `KeyNotFoundException`；`TryGet` 返回 `false` |
| 重复名称 | 注册时抛 `ArgumentException`（大小写敏感） |
| 零个库 | `AddMultiDatabase` 抛 `ArgumentException` |
| 生命周期 | 子容器随宿主容器释放；作用域由调用方创建/释放 |
| 默认单库 | 不走注册表，行为与改动前完全一致（向后兼容） |

> 多库解决的是"多个独立库实例"；单个库内的读写分离见第 8 节，库内分表路由见第 9 节。三者可叠加。

---

## 10. 声明式事务

```csharp
public interface IOrderService
{
    [Transactional(IsolationLevel = IsolationLevel.ReadCommitted, TimeoutSeconds = 30)]
    Task<long> CreateAsync(Order order);
}

// 创建带事务拦截的代理
var proxy = DispatchProxyFactory.Create<IOrderService, OrderService>(provider);
```

> 异步方法在 `await` 之后才判定 Commit / Rollback，覆盖 Task / ValueTask 四种返回。

---

## 11. 观测

默认慢查询输出到 `Trace`。自定义 Sink：

```csharp
services.AddSingleton<ISlowQuerySink, MySink>();
services.Configure<SlowQuerySettings>(o =>
{
    o.Enabled = true;
    o.ThresholdMs = 200;
    o.EventName = "SlowQueryDetected";
});
```

### 11.1 空闲连接探活（防死连接）

服务端 `wait_timeout` / 网络闪断会让池中连接变成死链，而 `State` 仍显示 `Open`。开启会话层探活：连接空闲超阈值、复用前执行探针，失败抛 `StorageConcurrencyException`，由整单元重试重建连接。

```csharp
services.AddDapperProMax(o =>
{
    o.ConnectionStrings.Primary = "...";
    o.IdleProbe.Enabled = true;
    o.IdleProbe.IdleSeconds = 30;   // 空闲超过 30 秒才探活
    o.IdleProbe.ProbeSql = "SELECT 1"; // 三家数据库通用
});
```

> 默认关闭（零开销）。MySQL 驱动 ≥1.4 已内置池连接借出探活；本项针对"会话长期持有、空闲后再用"的盲区。事务内连接不探活，由整单元重试兜底。

### 11.2 连接泄漏检测

跟踪"借出未归还"的会话，超时记录告警（含借出堆栈），只告警不强制回收（避免破坏进行中的事务）。

```csharp
services.Configure<LeakDetectionOptions>(o =>
{
    o.Enabled = true;
    o.LeaseTimeoutSeconds = 60;
    o.CaptureStackTrace = true;
});
services.AddSingleton<IConnectionLeaseSink, MyLeakSink>(); // 默认写 Trace
```

### 11.3 SQL 运行时统计

按参数化 SQL 模板聚合执行次数、平均/最大耗时与错误数，用于定位"高频但都不慢"的 N+1 或热点 SQL。默认关闭，显式注册后生效。

```csharp
services.AddSqlStatistics(); // 注册 ISqlStatistics + 拦截器（幂等）

var stats = sp.GetRequiredService<ISqlStatistics>();
var snapshot = stats.Snapshot();
// snapshot["SELECT * FROM t WHERE id = @id"] → Count / AvgMs / MaxMs / Errors
```

---

## 12. 链式查询与扩展写语义

> 适合复杂动态查询（投影、JOIN、聚合）。简单条件仍推荐第 3 章谓词系统，二者并存、各有适用场景。

### 12.1 入口与契约

```csharp
// DI 已默认注册 IQueryFactory（scoped）；IExtendedRepository<> 为开放式泛型注册
public sealed class ReportService(
    IQueryFactory queries,
    IExtendedRepository<Order> extended)
{
    // queries.Query<T>()        —— 默认排除软删行
    // queries.QueryIgnoringSoftDelete<T>() —— 含软删行（仅登记的豁免路径）
}
```

### 12.2 链式查询

```csharp
// 过滤 + 排序 + 跳过/取数
var rows = await queries.Query<Order>()
    .Where(x => x.Score >= 60)
    .OrderByDescending(x => x.Score)
    .Skip(20).Take(10)
    .ToListAsync();

// 终止方法：FirstAsync / AnyAsync / CountAsync（均支持带 predicate 重载）
var top = await queries.Query<Order>().FirstAsync(x => x.Score > 90);
var count = await queries.Query<Order>().CountAsync();

// 投影 + 去重（投影后不得再接 Where/OrderBy）
var names = await queries.Query<Order>()
    .Where(x => x.Score > 60)
    .Select(x => x.Name)
    .Distinct()
    .ToListAsync();

// 聚合
var max = await queries.Query<Order>().MaxAsync(x => x.Score);
```

### 12.3 内连接（双表段）

```csharp
// InnerJoin 后进入双表段：Where/OrderBy/OrderByDescending/Take/Select 用双参表达式
var rows = await queries.Query<Order>()
    .InnerJoin<Customer>((o, c) => o.CustomerId == c.Id)
    .Where((o, c) => c.Region == "华东")
    .OrderByDescending((o, c) => o.Score)
    .Select((o, c) => new { OrderNo = o.OrderNo, CustomerName = c.Name })
    .ToListAsync();
```

> 双表段只提供上述操作，终止在投影段完成。所有表达式值走参数化，列名/表名走方言引用。

### 12.4 软删绕过

```csharp
// 默认查询自动排除软删行；需要查全量时显式绕过
var all = await queries.QueryIgnoringSoftDelete<Order>().CountAsync();
```

### 12.5 扩展写语义

```csharp
// 表达式列更新（CAS）：可引用参数做推进，不施加版本条件、不自增版本
var affected = await extended.UpdateColumnsAsync(
    x => new Order { AttemptCount = x.AttemptCount + 1 },
    x => x.Id == orderId,
    updatedAt: DateTime.UtcNow);
// affected == 0 表示条件未命中，调用方据此回滚/重试

// 条件硬删除（软删请用 IRepository.DeleteAsync）
await extended.DeleteAsync(x => x.Id == orderId);

// 带审计人的软删：置软删标记 + 版本自增 + 审计时间 + 审计人（若实体有对应列）
await extended.SoftDeleteAsync(order, actorId: 99);
```

### 12.6 可配置异常适配

核心库定义 `IFaultGuard` 契约 + 中立异常体系；**映射规则可配置**，宿主无需改 Provider 代码：

| 中立异常 | 语义 | 由谁抛出 |
|---|---|---|
| `TruthSourceUnavailableException` | 存储不可用（503）| 兜底：Timeout/OperationCanceled |
| `UniqueViolationException` | 唯一键冲突（幂等 catch 用）| 规则：MySQL 1062 / PG 23505 / SQLite UNIQUE |
| `StorageConcurrencyException` | 锁冲突/死锁 | 规则：MySQL 1205/1213 / PG 40001/40P01 / SQLite BUSY/LOCKED |

```csharp
public sealed class SnapshotLoader(IFaultGuard guard)
{
    public Task<Snapshot> LoadAsync(CancellationToken ct) =>
        guard.ExecuteAsync(async () =>
        {
            // 命中规则 → 对应中立异常；未命中且非瞬时 → 原样抛出；业务异常不进规则
            return await /* ... */;
        }, ct);
}
```

宿主自定义规则（追加/覆盖/删除，按名幂等）：

```csharp
services.Configure<FaultGuardOptions>(o =>
{
    // 自定义厂商异常 → 中立异常
    o.MapUniqueViolation("custom-duplicate", ex => ex is MyException { Code: 42 });
    o.Map("custom-timeout", ex => ex is MyException { Code: 99 },
          ex => new TruthSourceUnavailableException(ex.Message, ex));

    o.Remove("mysql-unique-1062");              // 移除某条 Provider 默认规则
    o.Enabled = false;                           // 关闭全部翻译
    o.TranslateTransientFallback = false;        // 只按规则翻译，不做兜底
});
```

> 规则按注册顺序判定，**首个命中生效**；同名规则覆盖（幂等）。跨框架迁移时，宿主可把 ProMax 中立异常再映射为自身异常（如 `UniqueViolationException` → `Edu.UniqueViolationException`），无需改动业务 catch。

### 12.7 能力边界

| 项 | 说明 |
|---|---|
| 投影段 | 仅 Distinct + 终止方法；投影后禁 Where/OrderBy |
| 双表段 | 仅 Where/OrderBy/OrderByDescending/Take/Select，无终止方法 |
| 表达式支持 | 比较、逻辑（&&/||/!）、Contains/StartsWith/EndsWith、ToLower/ToUpper、算术、闭包取值 |
| 软删 | 默认自动过滤；JOIN 场景软删条件带主表别名前缀 |
| JOIN 限制 | 当前支持 INNER JOIN 双表；更多表需多次连接或手写 SQL |
| 故障守卫覆盖面 | 三个数据库 Provider 各注册映射规则；Redis/Sharding 非 truth source，用主库默认 |
| 乐观锁异常 | 仓储抛 `OptimisticConcurrencyException`（强类型）；跨框架迁移时由宿主映射为自身中立异常（如 `ConcurrencyConflictException`） |
| 提交回调语义 | `IUnitOfWork.AfterCommitAsync`：仅最外层提交后执行、嵌套回调交回外层、回滚丢弃、异常不传播、无事务立即执行 |
