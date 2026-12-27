# ProMax.Dapper

一个零第三方运行时依赖的 Dapper 增强数据访问层。主库只依赖 `Dapper` + `Microsoft.Extensions.DependencyInjection` + `Microsoft.Extensions.Options`，所有数据库驱动、缓存后端、观测实现均以独立 Provider 提供，按需引用。

- 目标框架：.NET 10 / C# 14
- 构建约定：Nullable 开启、警告即错误、XML 文档强制、一类型一文件
- 仓库：`https://gitee.com/yuexiademao/dapper.-pro-max.git`

---

## 1. 核心理念

| 原则 | 说明 |
|---|---|
| 主库极简 | 主库只保留抽象与通用实现，不绑定任何具体数据库/缓存/日志框架 |
| Provider 化 | MySQL / SQLite / PostgreSQL / Redis / 分库分表各自独立项目，按需引用 |
| 显式优于隐式 | 连接路由、缓存、Upsert 冲突策略均显式声明，不做 SQL 文本猜测 |
| 多库隔离 | 多库接入时每库独立子容器，环境事务帧按库隔离，杜绝跨库串扰 |
| 参数化一切 | 谓词、分页、批量、过滤条件全部走 `DynamicParameters`，杜绝 SQL 注入 |
| 横切可插拔 | 逻辑删除、多租户、乐观锁、SQL 门禁、字段策略通过注解 + 策略注入，不侵入业务代码 |

---

## 2. 项目结构

```
ProMax.Dapper.slnx
├── src/
│   ├── ProMax.Dapper/            # 主库：抽象 + 通用实现（3 个依赖）
│   ├── ProMax.Dapper.Mysql/      # MySQL Provider（连接调优 + LOAD DATA）
│   ├── ProMax.Dapper.Sqlite/     # SQLite Provider（WAL/PRAGMA + ON CONFLICT）
│   ├── ProMax.Dapper.PostgreSql/ # PostgreSQL Provider（COPY + ON CONFLICT）
│   ├── ProMax.Dapper.Redis/      # Redis 共享缓存 Provider
│   └── ProMax.Dapper.Sharding/   # 分库分表路由 Provider
└── tests/
    ├── ProMax.Dapper.UnitTests/           # 主库单测
    ├── ProMax.Dapper.IntegrationTests/    # Docker 集成测试
    └── ProMax.Dapper.*.UnitTests/         # 各 Provider 单测
```

### 主库内部命名空间

| 命名空间 | 职责 |
|---|---|
| `Abstractions` | 会话 / 工作单元 / 缓存 / 批量 / 路由等接口 |
| `Session` | `DbSession`、`UnitOfWork`、保存点、连接路由、`ConnectionFactoryBase` |
| `Crud` | 仓储、SqlBuilder、`SqlTemplateCache`、谓词驱动的查询仓储 |
| `Query` | 谓词系统、分页（偏移 / 键集游标）、链式查询构造器与表达式编译器 |
| `Mapping` | 元数据、注解、类型映射、`IMappingRegistry`、审计字段、雪花 ID 配置相关注解 |
| `Bulk` | `BulkExecutorBase`、通用批量执行器、批量选项 |
| `Caching` | 内存缓存、声明式缓存上下文、缓存失效 |
| `Transactions` | 声明式事务代理、重试策略 |
| `Dialects` | 方言抽象（标识符 / 自增回读 / Upsert / 分页）与 `DialectResolver` |
| `Guard` | SQL 安全门禁 |
| `Ids` | 雪花算法 ID 生成器 |
| `Observability` | 慢查询观测、SQL 运行时统计、连接泄漏检测与空闲探活 |
| `DependencyInjection` | 注册入口与配置 |

---

## 3. 能力矩阵

| 能力 | 主库 | MySQL | SQLite | PostgreSQL | Redis | Sharding |
|---|:---:|:---:|:---:|:---:|:---:|:---:|
| 会话 / UoW / 保存点 | ✅ | | | | | |
| 声明式事务 + 整单元重试 | ✅ | | | | | |
| 通用 CRUD 仓储 | ✅ | | | | | |
| 谓词系统（lambda 类型安全） | ✅ | | | | | |
| 链式查询（Where/排序/投影/JOIN/聚合） | ✅ | | | | | |
| 扩展写语义（列更新 CAS / 条件删除 / 软删） | ✅ | | | | | |
| 偏移分页 + 键集游标分页 | ✅ | | | | | |
| 批量 INSERT / UPSERT / UPDATE / DELETE | ✅ | LOAD DATA 加速 | ON CONFLICT | COPY 加速 | | |
| 读写分离路由 | ✅ | ✅ | | ✅ | | |
| 查询缓存（内存 / 标签失效） | ✅ | | | | ✅ 共享缓存 | |
| 声明式 `[Cacheable]` | ✅ | | | | | |
| 逻辑删除 / 多租户 / 乐观锁 | ✅ | | | | | |
| SQL 安全门禁 / 字段策略 | ✅ | | | | | |
| 可配置异常适配（唯一键/并发/503 中立映射） | ✅ 引擎 | ✅ 规则 | ✅ 规则 | ✅ 规则 | | |
| 雪花 ID / 通用实体基类 | ✅ | | | | | |
| 多库接入（每库独立容器 + 事务隔离） | ✅ | ✅ | ✅ | ✅ | | |
| 分库分表路由 | | | | | | ✅ |
| 慢查询观测 | ✅ Trace | | | | | |
| 空闲连接探活（防死连接） | ✅ 会话层可选 | | | | | |
| 连接泄漏检测（借出堆栈告警） | ✅ 可选 | | | | | |
| SQL 运行时统计（次数/RT/错误） | ✅ 可选 | | | | | |

---

## 4. 快速开始

### 4.1 安装

```bash
dotnet add package ProMax.Dapper
# 按数据库选择其一
dotnet add package ProMax.Dapper.Mysql
dotnet add package ProMax.Dapper.Sqlite
dotnet add package ProMax.Dapper.PostgreSql
```

### 4.2 注册

```csharp
// MySQL
services.AddDapperProMaxMySql(
    o => o.ConnectionStrings.Primary = "Server=localhost;Database=demo;",
    mysql => mysql.Connection.MaximumPoolSize = 100);

// SQLite
services.AddDapperProMaxSqlite(
    o => o.ConnectionStrings.Primary = "Data Source=demo.db;");

// PostgreSQL
services.AddDapperProMaxPostgreSql(
    o => o.ConnectionStrings.Primary = "Host=localhost;Database=demo;");
```

### 4.3 定义实体与使用仓储

```csharp
[Table("users")]
public sealed class User : AutoIncrementEntity
{
    [Column("user_name")]
    public string Name { get; set; } = string.Empty;
}

// 注入基础仓储
public sealed class UserService(IRepository<User, long> repo)
{
    public Task<User?> Get(long id) => repo.GetAsync(id);
    public Task<long> Create(string name) => repo.InsertAsync(new User { Name = name });
}
```

### 4.4 动态查询与分页

```csharp
// 注入查询仓储 IQueryRepository<User>
var page = await queryRepo.QueryPageAsync(
    new PageSpec(Page: 2, PageSize: 20),
    PredicateBuilder<User>.Ge(x => x.CreatedAt, DateTimeOffset.UtcNow.AddDays(-7))
        .And(PredicateBuilder<User>.Like(x => x.Name, "张")));

// 键集游标分页（深分页 O(log N)）
var cursor = await queryRepo.QueryCursorPageAsync(
    new CursorPageSpec(nameof(User.Id), AfterValue: lastId, Take: 20));
```

### 4.5 多库接入

同一进程接入多个独立库（可异构），每库独立容器与事务上下文：

```csharp
services.AddMultiDatabase(m =>
{
    m.Add("orders", s => s.AddDapperProMaxMySql(
        o => o.ConnectionStrings.Primary = "Server=db1;Database=orders;"));
    m.Add("audit", s => s.AddDapperProMaxSqlite(
        o => o.ConnectionStrings.Primary = "Data Source=audit.db;"));
});

// 按名取库，在作用域内解析该库的仓储 / UoW
var registry = sp.GetRequiredService<IDatabaseRegistry>();
await using var scope = registry.Get("orders").CreateScope();
var repo = scope.ServiceProvider.GetRequiredService<IRepository<Order, long>>();
```

两库同时开启事务时各自持有独立会话，不会相互覆盖。详见[使用方案](docs/usage-guide.md) §9.1。

---

## 5. 文档

- [使用方案](docs/usage-guide.md) — 各能力的完整使用示例与配置说明
- [架构设计](docs/architecture.md) — 分层设计、关键决策、扩展点
- [重构设计](docs/refactoring-design.md) — 问题盘点、实施方案、实测效果与逐阶段记录

---

## 6. 构建与测试

```bash
dotnet build ProMax.Dapper.slnx        # 0 警告 0 错误
dotnet test  ProMax.Dapper.slnx        # 149 单测通过 / 2 集成跳过；集成测试需 Docker
```

集成测试默认跳过，设置环境变量 `DAPPER_PRO_MAX_RUN_INTEGRATION=1` 并确保本机 Docker 可用后执行。
