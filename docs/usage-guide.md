# 使用方案

本文覆盖 Dapper.ProMax 各能力的完整用法。所有示例基于 .NET 10，假设已完成 `README.md` 中的注册。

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
