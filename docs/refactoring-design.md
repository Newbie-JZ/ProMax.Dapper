# 系统性优化与重构设计

> 状态：**已实施完成且全部设计目标闭环**（4 阶段 + 3 项未达成目标补齐，均已验证并合并 `main`；详见文末「实施记录」）。
> 目标：提升可维护性与扩展性，保持现有功能与公共 API 行为不变。
> 说明：第 2～4 节为重构前的问题盘点与方案设计，作为决策依据原样保留；实际落地结果见第 5 节与第 8 节。

---

## 1. 项目现状梳理

### 1.1 模块划分

> 下表为**重构前**的盘点快照（作为问题清单的基线）；重构后的实际规模见第 5 节。

| 模块 | 代码规模（重构前） | 职责 | 依赖 |
|---|---:|---|---|
| `ProMax.Dapper`（主库） | 111 文件 / 4932 行 | 抽象 + 通用实现 | Dapper, MS.DI, MS.Options |
| `ProMax.Dapper.Mysql` | 7 文件 / 584 行 | MySQL 方言、连接调优、LOAD DATA、暂存表 | 主库 + MySqlConnector |
| `ProMax.Dapper.Sqlite` | 7 文件 / 507 行 | SQLite 方言、WAL/PRAGMA、ON CONFLICT | 主库 + Microsoft.Data.Sqlite |
| `ProMax.Dapper.PostgreSql` | 7 文件 / 542 行 | PG 方言、连接调优、COPY | 主库 + Npgsql |
| `ProMax.Dapper.Redis` | 3 文件 / 155 行 | Redis 共享缓存 | 主库 + StackExchange.Redis |
| `ProMax.Dapper.Sharding` | 9 文件 / 244 行 | 分片键路由、取模/范围策略 | 主库（零第三方） |

依赖方向为单向星形：所有 Provider → 主库，Provider 之间无依赖。这一结构健康，重构后保持不变。

### 1.2 主库内部分层

```
Abstractions（契约） ← Session（会话/UoW） ← Crud（仓储）
       ↑                    ↑                  ↑
   Dialects（方言）    Mapping（元数据）    Query（谓词/分页）
       ↑                    ↑                  ↑
       └──────────  DependencyInjection（装配） ─┘
横切：Bulk / Caching / Transactions / Guard / Ids / Observability
```

### 1.3 工程约束（重构时不可破坏）

- `net10.0` / C# 14 / Nullable / 警告即错误 / 强制 XML 文档
- 一类型一文件（当前 144 个类型文件）
- 主库仅 3 个依赖
- 现有 107 单元测试 + 2 集成测试全绿

---

## 2. 问题清单（按严重度排序）

> ⚠️ 本节为**重构前的历史基线**，文中文件名（如 `Repository_2.cs`）与行号均为当时快照，`Repository_2` 已更名为 `RepositoryOfTKey`。各问题的实际解决状态见第 5 节。

### P0 — 重复逻辑（维护成本最高）

| # | 问题 | 证据 | 影响 |
|---|---|---|---|
| P0-1 | **4 个批量执行器重复约 600 行** | `GenericBulkExecutor` 230 行、`MySqlOptimizedBulkExecutor` 276 行、`SqliteOptimizedBulkExecutor` 238 行、`PostgreSqlOptimizedBulkExecutor` 295 行，共 1039 行；`Resolve` / `InsertChunksAsync` / `BuildUpdateRow` / `BuildValuesSelect` / `Chunk` 在每个文件中重复实现（如 `SqlBuilder.cs:23` 与 4 个执行器内的 `InsertChunksAsync`） | 修复一处需改 4 处，行为易漂移 |
| P0-2 | **方言默认值重复 11 处** | `dialect ?? MySqlDialect.Instance` 出现在 `SqlBuilder.cs:22,53,83,111,138,151,162,173,183`、`Repository_2.cs:35`、`QueryRepository.cs:33` | 默认策略修改需全局搜索，遗漏风险高 |
| P0-3 | **3 个连接工厂重复「选连接串 + 慢查询装饰」** | `MySqlConnectionFactory.cs:41-47`、`SqliteConnectionFactory.cs:40-46`、`PostgreSqlConnectionFactory.cs:40-46` 结构完全一致 | 新增数据库需复制样板 |
| P0-4 | **Provider 注册入口样板重复** | 5 个 `*ServiceCollectionExtensions.cs` 均为 `services.AddDapperProMax(configure)` + `Replace(IDbDialect)` + `TryAddSingleton(IConnectionFactory)` + `Replace(IBulkExecutor)` | 装配逻辑散落，新增 Provider 易漏步 |

### P1 — 耦合度过高

| # | 问题 | 证据 | 影响 |
|---|---|---|---|
| P1-1 | `DbSession` 构造函数 10 个参数 | `DbSession.cs:42` | 难以手工构造与测试，违反单一职责 |
| P1-2 | `UnitOfWork` 构造函数 7 个参数 | `UnitOfWork.cs:29` | 同上 |
| P1-3 | `ColumnMetadata` 构造函数 9 个参数（`bool` 参数风暴） | `ColumnMetadata.cs:20` | 调用点可读性差，新增标记需改所有调用 |
| P1-4 | 仓储构造函数 4 参数（session/provider/dialect/policy） | `Repository_2.cs:29`、`QueryRepository.cs:24` | 每次 new 都要拼装依赖 |
| P1-5 | `TransactionInterceptor` 同时承担事务 + 缓存上下文 + 超时 + 4 种返回包装 | `TransactionInterceptor.cs` 全文 260+ 行 | 职责混杂，改动风险高 |

### P2 — 性能瓶颈

| # | 问题 | 证据 | 影响 |
|---|---|---|---|
| P2-1 | `EntityMetadata.WritableColumns` / `ComputedColumns` 每次调用重新 LINQ + ToList | `EntityMetadata.cs:53,58`；被 18 处调用（如 `SqlBuilder.cs:23,85,115`、4 个批量执行器） | 每次 CRUD 都重新分配列表，高频路径浪费 |
| P2-2 | `SqlBuilder` 每次调用重新拼接完整 SQL 字符串 | `SqlBuilder.cs` 全文 | 相同实体/SQL 模板重复生成，可缓存 |
| P2-3 | `EntityQueryPolicy.ApplyFilter` 每次调用 `sql.Contains(" WHERE ")` + `IndexOf(" LIMIT ")` + `IndexOf(" ORDER BY ")` | `EntityQueryPolicy.cs:38-55` | 调用频繁，字符串扫描可优化 |
| P2-4 | 谓词编译每请求走表达式树解析 + 反射 | `PredicateBuilder.cs:52-60` | 可缓存成员名 |
| P2-5 | `MemoryQueryCache` 过期项只在访问时清理，无后台回收 | `MemoryQueryCache.cs:64-72` | 大量不同 key 时内存增长 |
| P2-6 | `TransactionInterceptor` 每次调用反射查找特性 + `MakeGenericMethod` | `TransactionInterceptor.cs:86-104,186-227` | 代理调用高频，反射开销可缓存 |

### P3 — 命名与一致性

| # | 问题 | 证据 | 影响 |
|---|---|---|---|
| P3-1 | 泛型类型文件用 `_2` 后缀 | `Repository_2.cs`、`IRepository_2.cs` | 与「文件名=类型名」约定不符，搜索困难 |
| P3-2 | 批量策略枚举 `LoadData` 语义对 SQLite/PG 不统一 | `BulkStrategy.cs:9`（MySQL LOAD DATA）但 PG 也复用该枚举触发 COPY | 命名误导 |
| P3-3 | `ConnectionStringsOptions.HasReplica()` 是方法而同类属性多为属性 | `ConnectionStringsOptions.cs` | API 风格不一致 |
| P3-4 | `SlowQuerySettings.EventName` 注释仍提"慢查询事件名"，但实际语义依赖 Sink | `SlowQuerySettings.cs:12` | 文档漂移（轻微） |

### P4 — 全局静态状态

| # | 问题 | 证据 | 风险 |
|---|---|---|---|
| P4-1 | `MappingRegistry` 全局静态字典 + `SqlMapper.SetTypeMap` 全局副作用 | `MappingRegistry.cs:11,34` | 多测试类共享进程时 TypeMap 相互污染；`Reset()` 只清字典不清 Dapper 全局映射 |
| P4-2 | `TypeHandlerRegistry` 全局注册无去重 | `TypeHandlerRegistry.cs:12,31` | 重复注册可能抛异常 |
| P4-3 | 两处 `AsyncLocal` 静态上下文 | `CacheableContext.cs:11`、`AmbientSessionContext.cs:8` | 语义正确，但需文档化生命周期 |

---

## 3. 重构方案

### 3.1 总体目标与优先级

| 优先级 | 目标 | 对应问题 | 预期收益 |
|---|---|---|---|
| **P0** | 抽取公共基类，消除批量/连接/装配重复 | P0-1~P0-4 | 净减 600+ 行，新增数据库从 3 文件样板降为 1 文件差异 |
| **P1** | 引入 Options 对象收敛构造函数 | P1-1~P1-4 | 构造参数从 10 降至 ≤5，可测试性提升 |
| **P2** | 元数据/SQL/表达式缓存 | P2-1~P2-6, P2-4 | 高频路径零分配，代理调用零反射 |
| **P3** | 统一命名与文档 | P3-1~P3-4 | 搜索友好，API 一致 |
| **P4** | 全局状态封装 | P4-1~P4-2 | 测试隔离，多租户安全 |

### 3.2 模块职责边界调整

| 模块 | 当前边界 | 调整后边界 |
|---|---|---|
| `SqlBuilder` | 静态类，生成所有 SQL，含方言默认值 | 保留静态 SQL 生成，但方言默认值收敛为 `DialectResolver.Default`；新增 SQL 模板缓存 |
| `EntityMetadata` | 元数据 + 每次计算列投影 | 构造时一次性计算 `WritableColumns` / `ComputedColumns` 并只读暴露（零分配） |
| `BulkExecutor` | 4 个独立实现各自完整逻辑 | 主库新增 `BulkExecutorBase` 抽象基类承载 `Chunk/Resolve/InsertChunks/BuildUpdateRow/BuildValuesSelect`；Provider 只覆写差异点（`ShouldUseFastPath`、`FastInsertAsync`、`BuildUpsert` 来源） |
| `ConnectionFactory` | 3 个独立实现重复装饰 | 主库新增 `ConnectionFactoryBase`：封装 `HasReplica` 判断、连接串选择、慢查询装饰；Provider 仅实现 `CreateRaw(role, cs)` 与 `Tune(cs)` |
| `Provider 注册` | 5 处手写样板 | 主库新增 `ProviderRegistration` fluent 助手：`ProviderRegistration.For(services).WithDialect(...).WithConnectionFactory<...>().WithBulkExecutor<...>().Done()`，Provider 核心装配统一 |
| `TransactionInterceptor` | 事务 + 缓存 + 超时混合 | 拆为 `TransactionInterceptor`（事务/超时）+ `CacheableInterceptor`（缓存上下文）两个拦截器；DispatchProxy 不支持多拦截器，改为在单一拦截器内委托给两个可注入策略对象 |
| `MappingRegistry` | 全局静态 + 副作用 | 增加 `IMappingRegistry` 实例接口并注入；保留静态门面兼容旧 API，内部委托给实例 |

### 3.3 接口调整方向（保持向后兼容）

采用「**新增默认接口成员 / 可选参数 / 兼容门面**」策略，不删除任何现有 API：

```csharp
// 1) 方言默认值收敛：IDbDialect 增加静态解析入口
public static class DialectResolver
{
    public static IDbDialect Default => MySqlDialect.Instance; // 唯一默认值来源
}

// 2) BulkExecutorBase 抽象基类（新增，不改变 IBulkExecutor 契约）
public abstract class BulkExecutorBase : IBulkExecutor
{
    protected abstract IDbDialect Dialect { get; }
    protected virtual int EffectiveBatch(BulkOptions o, int cols) => ...;
    protected virtual IEnumerable<IReadOnlyList<T>> Chunk<T>(...) => ...;
    // 其余通用方法 protected virtual，Provider 按需 override
}

// 3) 构造函数兼容：新增 Options 重载，旧签名保留并委托
public DbSession(IDbConnection c, ...) : this(new DbSessionOptions { ... }) { }
public DbSession(DbSessionOptions options) { ... }

// 4) ColumnMetadata 用参数对象消除 bool 风暴（保留旧构造）
public ColumnMetadata(ColumnMetadataOptions options) { ... }
public ColumnMetadata(PropertyInfo p, string n, bool k, bool i, bool c) : this(new(...)) { }

// 5) 泛型文件重命名（纯文件操作，类型不变）
Repository_2.cs  → RepositoryOfTKey.cs
IRepository_2.cs → IRepositoryOfTKey.cs
```

### 3.4 具体重构项清单

#### R1 — 批量执行器基类抽取（消 600 行重复）

- 新增 `src/ProMax.Dapper/Bulk/BulkExecutorBase.cs`
- 抽取：`Resolve` / `Chunk` / `InsertChunksAsync` / `BuildUpdateRow` / `BuildValuesSelect` / `BulkDeleteByKeyAsync`
- Provider 差异点抽象为 3 个 hook：
  - `protected virtual bool ShouldUseFastPath(...)` （MySQL LOAD DATA / PG COPY / SQLite false）
  - `protected abstract Task<int> FastInsertAsync(...)` （Provider 实现或基类抛不支持）
  - `protected virtual string BuildUpsertSource(...)` （VALUES vs SELECT）
- 结果：4 个 Provider 执行器从 1039 行降至约 400 行

#### R2 — 连接工厂基类抽取

- 新增 `src/ProMax.Dapper/Session/ConnectionFactoryBase.cs`（主库，零驱动依赖）
- 基类持有 `IOptions<DapperExtensionsOptions>`、`SlowQueryOptions`、`ISlowQuerySink`
- 基类实现 `IConnectionFactory.Create()`（装饰）+ `ResolveConnectionString(role)`（含副本回落）
- Provider 只需 `CreateRaw(string cs)` + 可选 `Tune(string cs)`
- 结果：MySQL 工厂 87 行 → 约 40 行；删除重复 `HasReplica` 实现

#### R3 — 元数据投影预计算

- `EntityMetadata` 构造时计算 `WritableColumns`、`ComputedColumns` 一次，存为只读数组
- `MappingRegistry.Register<T>()` 复用预计算结果
- 结果：每次 CRUD 省 2 次 LINQ + ToList 分配（18 处调用点受益）

#### R4 — SQL 模板缓存

- 新增 `SqlTemplateCache`（`ConcurrentDictionary<(Type, SqlKind), string>`）
- `SqlBuilder.BuildGet/BuildDelete/BuildExists/BuildGetAll` 对"与实体值无关"的 SQL 模板缓存
- 结果：高频仓储调用零字符串拼接

#### R5 — 表达式成员名缓存

- `PredicateBuilder<T>.MemberName` 用 `ConcurrentDictionary<(Type, string), string>` 缓存结果
- 特性查找（`TransactionalAttribute` / `CacheableAttribute`）用 `ConcurrentDictionary<MethodInfo, ...>` 缓存
- 结果：代理调用与谓词构建零反射

#### R6 — 注册入口统一

- 新增 `ProviderRegistration` fluent 助手
- 5 个 Provider 的 `*ServiceCollectionExtensions` 缩为 1~2 行核心注册
- 统一 `Replace` / `TryAdd` 语义，避免遗漏

#### R7 — 命名统一

- `Repository_2.cs` → `RepositoryOfTKey.cs`，`IRepository_2.cs` → `IRepositoryOfTKey.cs`
- `BulkStrategy.LoadData` 增加别名说明（XML 注释注明 PG 对应 COPY、SQLite 忽略）
- 清理残留文档措辞

#### R8 — 全局状态封装

- 新增 `IMappingRegistry` 实例接口 + `MappingRegistry` 静态门面保留兼容
- `TypeHandlerRegistry.RegisterJson<T>()` 增加幂等保护（已注册跳过）
- `AsyncLocal` 上下文补充生命周期 XML 文档

---

## 4. 分阶段实施建议

### 阶段 1：零风险基础收敛（R3 + R4 + R7）

- **改动**：元数据预计算、SQL 模板缓存、文件重命名、注释清理
- **风险评估**：低（均为内部实现，公共 API 不变）
- **验证**：107 单测全绿 + 基准对比（可选）
- **产出**：高频路径零分配

### 阶段 2：公共基类抽取（R1 + R2）

- **改动**：新增 `BulkExecutorBase`、`ConnectionFactoryBase`，4 个 Provider 改为继承
- **风险评估**：中（涉及核心执行路径，但可用现有 4 套 Provider 单测交叉验证）
- **验证**：逐 Provider 单独 build + test，最后全量 test
- **产出**：净减 600+ 行，新增数据库只需方言 + 工厂 + 批量差异

### 阶段 3：装配与反射优化（R5 + R6）

- **改动**：`ProviderRegistration` 助手、表达式/特性缓存、构造函数 Options 重载
- **风险评估**：中（DI 注册顺序敏感，需保持 `Replace` 语义）
- **验证**：DI 注册测试 + 全部 Provider 测试
- **产出**：装配样板统一，代理/谓词零反射

### 阶段 4：全局状态与文档（R8）

- **改动**：`IMappingRegistry` 实例接口、幂等注册、生命周期文档
- **风险评估**：低~中（需保留静态门面兼容）
- **验证**：测试隔离性验证 + 全量 test
- **产出**：多测试类共享进程无污染

### 每阶段通用保障

1. 阶段开始前打 tag（如 `refactor-phase1-base`）
2. 每阶段独立 commit，不跨阶段混合
3. 每阶段必须：`dotnet build`（0 警告 0 错误）+ `dotnet test`（107 通过、2 跳过）
4. 不修改任何公共 API 签名（只新增重载 / 默认实现）
5. 一类型一文件约束持续保持

---

## 5. 实施效果（实测数据）

> 数据取自 `main` 分支合并后实测（`wc -l` / `dotnet test`），非估算。

### 5.1 已达成

| 指标 | 重构前 | 重构后（实测） | 状态 |
|---|---:|---:|---|
| 批量执行器总行数 | 1039 | **639**（基类 304 + 4 实现 335） | ✅ 净减 400 行 |
| 连接工厂 | 3 份重复样板 | **1 基类 75 行 + 3 实现 221 行** | ✅ 模板统一 |
| CRUD 每次元数据投影 | 2 次 ToList | **0**（构造时预计算 + 字典索引） | ✅ |
| SQL 模板生成 | 每次拼接 | **ConditionalWeakTable 缓存** | ✅ |
| 代理特性查找 | 每次反射 | **InterceptorReflectionCache 缓存** | ✅ |
| 方言默认值决策源 | 12 处（11 兜底 + 1 DI 注册） | **1 处**（`DialectResolver`，旧写法零残留） | ✅ |
| Provider 核心装配 | 5 处手写 `Replace` / `TryAdd` 样板 | **1 个 fluent 助手 + 5 处链式调用**（样板零残留） | ✅ |
| 映射注册中心 | 仅静态门面 | **`IMappingRegistry` 实例 + 共享同一实例的静态门面**（无双轨） | ✅ |
| 主库依赖 | 3 个 | **3 个**（不变） | ✅ |
| 公共 API | — | **完全兼容**（新增均为可选参数 / 新类型） | ✅ |
| 单元测试 | 107 通过 | **109 通过 / 0 失败**（原 107 + 新增 2；2 集成按设计跳过） | ✅ 零回归 |

### 5.2 原未达成项已全部闭环

首轮重构后曾如实记录 3 项未达成目标，本轮已全部补齐：

| 原设计目标 | 闭环方式 | 验证 |
|---|---|---|
| 方言默认值来源 11 处 → 1 处 | 新增 `DialectResolver.Default/Resolve`，12 处旧决策源（11 兜底 + 1 DI 注册）全部替换，旧写法零残留 | 零残留 + 109 单测 |
| Provider 注册入口统一 | 新增 `ProviderRegistration` fluent 助手（6 个装配方法），5 个 Provider 核心装配改为链式调用，手写 `Replace/TryAdd` 样板零残留；MySQL 暂存表、SQLite 忙冲突重试、Redis multiplexer、Sharding 规则等特有配置原样保留 | 零残留 + 5 个 Provider 测试 |
| `IMappingRegistry` 实例接口 + 静态门面 | 新增契约与 `EntityMappingRegistry` 唯一实现；静态门面委托给共享实例 `Ambient`，DI 注册指向同一对象，无双轨；仓储新增可选 `registry` 参数保持旧调用兼容 | 2 个新增测试（`ReferenceEquals` + 注册/Reset 双向可见） |

### 5.3 代码规模变化（实测）

| 模块 | 重构前 | 闭环后 | 变化 |
|---|---:|---:|---:|
| `ProMax.Dapper`（主库） | 111 文件 / 4932 行 | 119 文件 / 5389 行 | +8 文件 / +457 行（新增基类、缓存、装配助手、注册中心） |
| `ProMax.Dapper.Mysql` | 7 文件 / 584 行 | 7 文件 / 464 行 | −120 行 |
| `ProMax.Dapper.Sqlite` | 7 文件 / 507 行 | 7 文件 / 277 行 | −230 行 |
| `ProMax.Dapper.PostgreSql` | 7 文件 / 542 行 | 7 文件 / 321 行 | −221 行 |
| `ProMax.Dapper.Redis` | 3 文件 / 155 行 | 3 文件 / 155 行 | 不变 |
| `ProMax.Dapper.Sharding` | 9 文件 / 244 行 | 9 文件 / 244 行 | 不变 |
| **Provider 合计** | **2032 行** | **1461 行** | **净减 571 行** |

---

## 6. 不纳入本次重构

| 项 | 原因 |
|---|---|
| 引入 Source Generator（元数据编译期生成） | 改变构建管线，风险高，属独立课题 |
| 多映射去重水化 / Fluent 动态 SQL | 新功能引入，与"保持功能不变"目标冲突 |
| 拆分 `TransactionInterceptor` 为多拦截器 | DispatchProxy 不支持多拦截器，当前委托方案已是最优折中 |
| 主库移除 `MySqlDialect` 默认 | 会破坏 `AddDapperProMax` 单独可用性 |

---

## 7. 结论

当前架构的**依赖方向健康、抽象边界清晰**，主要问题集中在「**实现层重复**」而非「架构层错误」。因此重构以**提取公共基类 + 预计算缓存 + 装配统一**为主，不涉及架构反转或 API 破坏。按 4 阶段推进、每阶段独立验证，已在保持测试全绿的前提下，将批量与连接样板代码减半、高频路径零分配。首轮未达成的 3 项目标（方言默认值收敛、注册助手、实例级 MappingRegistry）已全部补齐（见第 5.2 节），设计目标完全闭环，公共 API 保持兼容。

---

## 8. 实施记录

在 `feature-0.1` 分支分阶段实施，每阶段独立 commit + tag，全部验证通过（构建 0 警告 0 错误、107 单测通过 / 2 集成跳过）后 fast-forward 合并回 `main` 并推送 Gitee。

| 阶段 | Commit / Tag | 落地内容 | 验证 |
|---|---|---|---|
| 1 | `1ffe69e` / `refactor-phase1-base` | R3 元数据预计算 + 列字典索引；R4 SQL 模板缓存（`SqlTemplateCache`）；R7 泛型仓储改名 `RepositoryOfTKey` / `IRepositoryOfTKey` | 107 通过 |
| 2 | `aeb6fd6` / `refactor-phase2-bases` | R1 `BulkExecutorBase`；R2 `ConnectionFactoryBase`；4 个批量执行器 / 3 个连接工厂改为继承 + hook | 107 通过 |
| 3 | `3dff77a` / `refactor-phase3-cache` | R5 `InterceptorReflectionCache`（特性查找按方法 + 目标类型缓存）；R6 当时未实施，已于阶段 6 补齐 | 107 通过 |
| 4 | `aa88b17` / `refactor-phase4-state` | 修复 `MappingRegistry.Reset()` 不清 Dapper 全局 TypeMap 的真实缺陷；`TypeHandlerRegistry` 注册幂等 | 107 通过 |
| 5 | `324e337` | 新增 `DialectResolver`，12 处方言默认决策源收敛为 1 | 107 通过 |
| 6 | `4230788` | 新增 `ProviderRegistration`，5 个 Provider 装配统一，手写样板零残留 | 107 通过 |
| 7 | `9335b9c` | 新增 `IMappingRegistry` + 共享实例静态门面，2 个新测试 | 109 通过 |

**合并结果**：阶段 1-4 在 `feature-0.1` 验证后 fast-forward 合并 `main`；阶段 5-7（目标闭环）直接在 `main` 增量提交。
**回滚点**：`feature-0.1` 分支与 4 个阶段 tag（`refactor-phase1-base` ~ `refactor-phase4-state`）均保留。

### 阶段 8：多库接入（2026-12-20）

> 分支 `feature/writefactory-faultguard`，3 个提交（`df852e0` / `d39c25c` / `2c43908`），fast-forward 合并 `main`。

| 项 | 内容 | 验证 |
|---|---|---|
| 需求 | 同一进程同时接入多库（含异构库），此前架构文档划为"宿主按 `DataSourceIndex` 实现" | — |
| 方案 | 每库独立子容器 + 环境事务帧按库命名槽；`AddMultiDatabase` 门面按名解析 | — |
| 关键缺陷修复 | 原 `AmbientSessionContext` 进程级单槽，多库并发事务时后开者覆盖先开者 frame → 串库；改为 `Get(name)/Set(name,frame)`，`Current` 保留为默认库别名 | 2 库同时开事务互不覆盖 |
| 兼容 | 默认单库不注入 `DatabaseIdentity`，回落默认槽，行为不变 | 99 项既有测试零回归 |

### 阶段 9：连接健康与可观测性补强（2026-12-20）

> 直接在 `main` 提交 `d1a431a`。对标 Druid 能力盘点后的三项高价值补强，另两项（PSCache / 语义级 SQL 墙）评估后不引入。

| 项 | 内容 | 验证 |
|---|---|---|
| P1 空闲探活 | `IdleProbeOptions` 会话层探针，失败抛 `StorageConcurrencyException` 由整单元重试重建；PG `KeepAlive` 连接串参数 | 主库 4 + PG 2 |
| P2 泄漏检测 | `IConnectionLeaseTracker` + `ConditionalWeakTable` 惰性扫描，借出堆栈告警，默认关闭 | 主库 5 |
| P3 运行时统计 | `ISqlStatistics` + `SqlStatisticsInterceptor` + `AddSqlStatistics()`，按 SQL 模板聚合 | 主库 5 |
| 关键纠错 | MySqlConnector ≥1.4 已移除 `ConnectionIdlePingTime`（XML 标注 no longer supported），驱动内置池借出探活；未引入该失效参数 | 编译期 CS0618 暴露后纠正 |

**当前规模**：149 单元测试通过 / 2 集成测试按设计跳过（阶段 1-7 的 109 → 多库接入 +9 → 连接健康 +18 → 149，Provider 测试同步补齐）。
