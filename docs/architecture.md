# 架构设计

## 1. 架构总览

ProMax.Dapper 采用「**纯抽象主库 + 能力 Provider**」架构。主库不绑定任何具体数据库驱动、缓存后端或日志框架，全部通过接口抽象与 DI 替换点接入。

```
┌─────────────────────────────────────────────────────────┐
│                      业务应用层                          │
│   IRepository<T> / IQueryRepository<T> / IUnitOfWork    │
└────────────────────────┬────────────────────────────────┘
                         │
┌────────────────────────▼────────────────────────────────┐
│                    主库 ProMax.Dapper                    │
│  Session / Crud / Query / Mapping / Bulk / Caching /     │
│  Transactions / Dialects / Guard / Ids / Observability  │
│  依赖：Dapper + MS.DI + MS.Options（仅此三个）            │
└──────┬──────────┬──────────┬──────────┬──────────┬──────┘
       │          │          │          │          │
   ┌───▼───┐  ┌───▼───┐  ┌───▼────┐ ┌───▼───┐ ┌───▼────┐
   │ MySQL │  │SQLite │  │Postgres│ │ Redis │ │Sharding│
   └───────┘  └───────┘  └────────┘ └───────┘ └────────┘
```

---

## 2. 分层与职责

| 层 | 命名空间 / 类型 | 职责 |
|---|---|---|
| **抽象层** | `Abstractions` | `IDbSession`、`IUnitOfWork`、`IQueryCache`、`IBulkExecutor`、`IConnectionFactory`、`IConnectionRouter` 等契约 |
| **会话层** | `Session` | `DbSession`（连接 + 事务 + 保存点 + 缓存 + 拦截 + 门禁）、`UnitOfWork`、`SavepointStack`、`ConnectionFactoryBase`（连接串选择 + 慢查询装饰基类） |
| **数据访问层** | `Crud` | `Repository`（基础 CRUD）、`QueryRepository`（谓词 + 分页）、`ExtendedRepository`（列更新 CAS / 条件删除 / 软删）、`SqlBuilder`（SQL 生成）、`SqlTemplateCache`（静态 SQL 模板缓存） |
| **查询构建层** | `Query` | 谓词编译（`QueryPredicate` → 参数化 WHERE）、分页规格、链式查询构造器（`IQuery` / `IQueryFactory`）、表达式编译器（`ExpressionCompiler` / `JoinVisitor`） |
| **映射层** | `Mapping` | `EntityMetadata`（列元数据投影）、`ReflectionMetadataProvider`、`ConventionTypeMap`、注解体系、审计字段 |
| **批量层** | `Bulk` | `BulkExecutorBase`（分批/插入/Upsert/更新/删除通用逻辑）、`GenericBulkExecutor`（方言无关默认）、批量选项；Provider 仅覆写快速路径与 Upsert 差异 hook |
| **缓存层** | `Caching` | `MemoryQueryCache`（零依赖）、声明式缓存上下文、标签失效 |
| **事务层** | `Transactions` | DispatchProxy 声明式事务、保存点、`IRetryPolicy` |
| **方言层** | `Dialects` | `IDbDialect`：标识符引用、自增回读、Upsert、分页后缀、参数上限 |
| **安全层** | `Guard` | `ISqlGuard`：无 WHERE DML 拦截 |
| **ID 层** | `Ids` | 雪花算法生成器 |
| **观测层** | `Observability` | `ISlowQuerySink`（默认 Trace）、命令装饰器 |
| **装配层** | `DependencyInjection` | `AddDapperProMax` 与 Provider 注册入口 |

---

## 3. 关键设计决策

### 3.1 主库依赖收敛

**决策**：主库只依赖 `Dapper` + `Microsoft.Extensions.DependencyInjection` + `Microsoft.Extensions.Options`。

**取舍**：
- MySQL 驱动、`Serilog`、Microsoft 内存缓存实现全部下沉或改为自研零依赖实现
- `MySqlDialect` 保留为默认方言（纯字符串逻辑，无依赖），保证 `AddDapperProMax` 单独可用
- 用户必须引用一个数据库 Provider 才能获得连接工厂

**收益**：主库不含任何数据库/日志/缓存框架耦合，可独立演进。

### 3.2 方言抽象

`IDbDialect` 统一封装：
- `Quote` — 标识符引用（MySQL 反引号 / SQLite·PG 双引号）
- `BuildLastInsertId` — `LAST_INSERT_ID()` / `last_insert_rowid()` / `lastval()`
- `BuildUpsert` — `ON DUPLICATE KEY UPDATE` / `ON CONFLICT DO UPDATE`
- `BuildOffsetLimit` / `BuildKeysetOrderLimit` — 分页后缀
- `MaxBindParameters` — 批量分批上限（MySQL/PG 65535，SQLite 999）

所有方法为接口默认实现或基类实现，新增数据库只需实现方言 + 连接工厂 + 批量执行器。

### 3.3 横切关注点：注解 + 策略注入

逻辑删除、多租户、乐观锁、字段策略不侵入 SQL 生成主干：

```
注解 → ReflectionMetadataProvider → EntityMetadata（列标记）
                                        │
                                   EntityQueryPolicy（生成过滤片段）
                                        │
                            Repository / QueryRepository（SQL 追加）
```

**关键点**：
- 过滤片段参数化，插入位置在 `LIMIT` / `ORDER BY` 之前
- 分页的 total 与 items 各自独立编译谓词，避免参数名冲突
- 多租户通过 `ITenantProvider` 注入，宿主按请求上下文实现

### 3.4 声明式能力的实现路径

| 能力 | 实现方式 |
|---|---|
| 声明式事务 | `DispatchProxy` 拦截，await 后判定 Commit / Rollback |
| 声明式缓存 | 代理方法进入时注入 `AsyncLocal` 持有的共享 holder，`DbSession` 读取 |
| 声明式 UoW 重试 | `IRetryPolicy` 只包裹最外层工作单元，绝不重试事务内单条命令 |

> AsyncLocal 存**对象引用**（holder），规格值存对象可变字段，避免异步 continuation 中释放无法回写调用方上下文的问题。

### 3.5 谓词系统与参数化

```
lambda (x => x.Score > 50)
   → PredicateBuilder（表达式树提取成员名）
   → FieldPredicate（成员名 + 运算符 + 值）
   → Compile(metadata, dialect, bag)
   → `"score" > @p0` + DynamicParameters
```

- 列名经实体元数据映射（属性名 → 列名）+ 方言引用
- 值一律进 `DynamicParameters`
- 组合谓词用括号明确优先级

### 3.6 分页语义

| 类型 | SQL 形态 | 复杂度 | 适用 |
|---|---|---|---|
| 偏移分页 | `LIMIT n OFFSET m` | O(N) 深页退化 | 后台管理列表 |
| 键集游标 | `WHERE key > @cursor ORDER BY key LIMIT n` | O(log N) | 大数据量深分页、数据管道 |

### 3.7 复用与缓存结构（重构后）

重构将 Provider 的实现层重复上提为主库基类，Provider 只保留数据库差异：

| 基类 / 缓存 | 职责 | Provider 差异点 |
|---|---|---|
| `BulkExecutorBase` | 分批、多值 INSERT、Upsert、逐行 UPDATE、主键 DELETE 全链路 | `ShouldUseFastPath` / `FastInsertAsync`（MySQL LOAD DATA、PG COPY）、`BuildUpsertSource`、暂存表覆写 |
| `ConnectionFactoryBase` | 连接串选择 + 副本回落 + 慢查询装饰 | `CreateRaw(role, cs)` / `TuneCore(cs)`（SQLite 另覆写 `HasReplica=false`） |
| `SqlTemplateCache` | 以 `ConditionalWeakTable` 绑定元数据生命周期，缓存与实体值无关的静态 SQL | 无（方言作为缓存键的一部分） |
| `InterceptorReflectionCache` | 按（接口方法，目标类型）缓存事务/缓存特性查找结果 | 无 |
| `DialectResolver` | 默认方言唯一决策点（`Default` / `Resolve`），替换原先 12 处兜底 | 无（Provider 通过 DI 覆盖） |
| `ProviderRegistration` | fluent 助手统一方言/连接工厂/批量/缓存的注册语义 | 6 个装配方法按需链式调用 |
| `IMappingRegistry` | 映射注册中心契约，与静态门面共享唯一实例，无双轨状态 | 仓储可选注入，旧构造签名兼容 |

`EntityMetadata` 在构造时一次性预计算列投影并以字典索引，消除 CRUD 高频路径的 LINQ 分配。装配统一走 `ProviderRegistration`，默认方言由 `DialectResolver` 单点决策；静态门面 `MappingRegistry` 委托给 DI 共享的同一实例。

> 设计依据与逐阶段实施记录见 [重构设计](refactoring-design.md)。

### 3.8 多库接入

**决策**：同一进程接入多个独立数据库时，采用「**每库独立子容器 + 环境帧按库隔离**」，而非在单一容器里注册多套同契约服务。

```
宿主容器
  └─ IDatabaseRegistry（单例）
       ├─ "orders" → 子容器 A：IDbSession / IUnitOfWork / 方言 / 工厂 / 批量 / 缓存
       └─ "audit"  → 子容器 B：IDbSession / IUnitOfWork / 方言 / 工厂 / 批量 / 缓存
```

**关键机制**：
- `AddMultiDatabase` 为每个库构建独立 `ServiceProvider`，注入 `DatabaseIdentity(name)`；`UnitOfWork` / `AmbientDbSession` 据此把事务帧写入 `AmbientSessionContext` 的**按库命名槽**（`Get(name)` / `Set(name, frame)`），旧 `Current` 属性保留为默认库别名。
- 由此杜绝"两库同时开事务时后开者覆盖先开者 frame"的串库缺陷；`Current` 指向本库会话。
- 默认单库注册路径不注入 `DatabaseIdentity`，`UnitOfWork` 回落到默认槽，行为与改动前一致。

**收益**：支持异构库（MySQL + SQLite 并存）、库间方言/缓存/事务完全隔离；注册表按名解析，未知名称抛 `KeyNotFoundException`。

**取舍**：子容器不共享宿主容器的单例（如自定义缓存需在各库分别注册）；多库适用于"独立库实例"，库内读写分离与分表路由仍走既有机制。

---

## 4. 扩展点

| 扩展点 | 接口 / 基类 | 典型场景 |
|---|---|---|
| 新数据库 Provider | `IDbDialect` + `IConnectionFactory` + `IBulkExecutor` | SQL Server / Oracle |
| 新缓存后端 | `IQueryCache` | Memcached / 分布式缓存 |
| 慢查询输出 | `ISlowQuerySink` | 结构化日志 / APM |
| SQL 门禁策略 | `ISqlGuard` | 自定义规则 |
| 厂商异常翻译 | `IFaultGuard` / `TruthSourceUnavailableException` | 新数据库 Provider 的故障翻译 |
| 租户来源 | `ITenantProvider` | 从 Claims / Header 取租户 |
| 类型处理器 | `TypeHandlerRegistry` / Dapper `TypeHandler<T>` | 自定义列类型 |
| 分片策略 | `IShardingRouter` / `ShardingRule` | 自定义分片算法 |
| ID 生成 | `ISnowflakeIdGenerator` | 自定义分布式 ID |
| SQL 拦截 | `ISqlInterceptor` | 审计 / 脱敏 |
| SQL 运行时统计 | `ISqlStatistics` / `SqlStatisticsInterceptor` | 热点 SQL / N+1 诊断 |
| 连接泄漏告警 | `IConnectionLeaseSink` / `IConnectionLeaseTracker` | 结构化日志 / APM |
| 空闲连接探活 | `IdleProbeOptions` | 长空闲会话防死连接 |

扩展方式统一为 DI 注册 + `Replace` 覆盖默认实现，无需修改主库代码。

---

## 5. 测试策略

```
tests/
├── ProMax.Dapper.UnitTests/        # 主库：SQL 生成、谓词、门禁、类型处理、ID
├── ProMax.Dapper.Sqlite.UnitTests/ # 内存库端到端：CRUD / 分页 / 横切能力
├── ProMax.Dapper.Mysql.UnitTests/  # 方言 / 连接串调优 / DI
├── ProMax.Dapper.PostgreSql.UnitTests/
├── ProMax.Dapper.Redis.UnitTests/
├── ProMax.Dapper.Sharding.UnitTests/
└── ProMax.Dapper.IntegrationTests/ # Docker：MySQL 事务 / Redis 缓存（默认跳过）
```

- SQLite Provider 使用内存库做端到端验证，无需外部依赖
- 集成测试通过 `DAPPER_PRO_MAX_RUN_INTEGRATION=1` 开启
- 当前规模：149 单元测试通过，2 集成测试按设计跳过（含多库接入 9 项、连接健康与统计 18 项）

---

## 6. 代码约定

- **一类型一文件**：每个顶层 `class` / `interface` / `enum` / `record` 独立文件；private nested 类型保留在原文件
- **警告即错误**：`TreatWarningsAsErrors=true`，XML 文档注释必须完整
- **零第三方依赖**：主库严格限制依赖数量；Provider 仅引入必要的驱动包
- **命名一致**：文件名与类型名一致；泛型重载用 `OfTKey` 后缀区分（`RepositoryOfTKey` / `IRepositoryOfTKey`）

---

## 7. 已知边界

| 项 | 说明 |
|---|---|
| SQL 安全门禁 | 基于文本正则，非 SQL 语义解析；作误操作兜底，不替代数据库权限控制 |
| 分库分表 | 提供路由解析；库内分表的数据源切换由宿主按 `DataSourceIndex` 实现；跨库实例隔离见 §3.8 多库接入 |
| 多映射 | 1:N 关联去重水化尚未接入 |
| Source Generator | 元数据预计算 + SQL 模板缓存 + 拦截器反射缓存已实现，编译期源生成未接入 |
| XML SQL 热重载 | 未接入，与纯抽象架构不契合 |
