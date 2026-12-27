# Swdm2.Core C4-C6 实施设计（wave-2）

作者：core-lead（领域负责人） · 2026-10-10 14:30
依据：DEV_PLAN_2.1.md §3.1 任务表（captain 认可）+ core.md（接手报告/计划草案）
原则：计划先行——本设计经 captain 评审通过后才写产品代码；C1-C3 双门（110/0+0-0 构建）为质量标杆。
领域边界：全部变更限定 `swdm2/src/Swdm2.Core/**`、`swdm2/tests/Swdm2.Core.Tests/**`、`swdm2/tests/CoreTestsDriver/**`，不动 App/Steam/Downloads/UiTests。

---

## 0. 前置裁决：NewsError.CircuitOpen 补值（C1 增量/债务清除）

**裁决：补 `NewsError.CircuitOpen`。** 理由链：
1. 语义证据（SteamError.cs:3-5 类注释 + :30-31 成员注释）：CircuitOpen=熔断器开态独立码，UI 据此区分"网络不通"与"主动熔断保护中"两种文案。这是已确立的架构语义，非新概念。
2. 新闻客户端规划有独立熔断器实例（SN-8：news bucket + ResiliencePipeline，breaker 独立实例）→ 熔断开态是新闻域真实状态，不是 Steam 域私有状态；NewsError.cs:4 注释"避免跨域语义耦合" 指**不复用 SteamError 枚举类型**，不排斥同构状态码。
3. sn-news-impl 的临时映射 A 存在=证明新闻路径确实产生熔断开态；若不补值，A 方案转正会把熔断开态折叠进 Network，UI 信息损失永久化（用户体验依据：R7-R9 错误/过场状态是 PCL2 式验收的关切）。
4. 成本极低：enum +1 成员（仿 SteamError 注释"熔断器开启中（冷却后半开重试）"）；契约测试 `ResultTests.Error_Enums_Have_Contract_Members`（Enum.IsDefined 全量遍历）自动覆盖新成员，无需手写新测；现有 110 测不受影响。

实施：插入位置仿 SteamError 顺序（Network/Timeout/**CircuitOpen**/RateLimited），即 `NewsError.cs:17 Timeout` 之后、`:19 RateLimited` 之前。
验证：dotnet build 0-0 + CoreTestsDriver 110/0。
实施时机：并入 C5 批次同波派单（独立小任务，禁与 C5 其他条目批量）。

---

## 1. C4 — ImmutabilityTests 自动化通道（可选，降本项）

### 1.1 现状
`swdm2/tests/Swdm2.Core.Tests/Immutability/ImmutabilityTests.cs` 为 7 个手写 per-type [Fact]：新类型（如 C1 的 NewsItem）不自动获得覆盖，靠作者自觉补测——这正是 L5 类债务的生成机制。

### 1.2 设计
新增 `swdm2/tests/Swdm2.Core.Tests/Immutability/ImmutabilityScanTests.cs`，一个 [Fact] 反射扫描：

- 程序集：`typeof(AppId).Assembly`（= Swdm2.Core）。
- 类型筛选：`t.IsClass && t.IsSealed && t.IsRecord`（排除 record struct 与非密封 record；值对象如 AppId/PublishedFileId/UgcId/DownloadTaskId 均为 sealed record class，命中）。
- 断言 A（init-only）：每个公共实例属性 `GetSetters(nonPublic: true)` 的返回方法须带 `modreq(System.Runtime.CompilerServices.IsExternalInit)`（= init-only setter）。
- 断言 B（集合只读）：属性类型 `IsAssignableTo(typeof(IReadOnlyList<>))` 或 `IReadOnlyCollection<>` 时通过；显式可变集合（List<T>/IList<T>/数组暴露）FAIL。
- 失败信息含类型名+属性名（可读性）。

### 1.3 A/B 实证（验证方式）
- A（正常）：当前 Core 全部 sealed record（DownloadTask/GameInfo/WorkshopItem/CollectionDetails/ModLibraryEntry/NewsItem 等）断言通过。
- B（故意破坏）：测试副本里加一个带普通 public setter 的 sealed record → 必须 FAIL；加一个暴露 `List<string>` 的属性 → 必须 FAIL。实证后删除副本。
- 现有 7 手写 [Fact] 保持通过（**补充非替代**：行为测试如 ctor/init 双路径防御拷贝、Equals 集合 SequenceEqual 语义仍手写——反射只查形状，不查行为）。

### 1.4 验收判据
1. ImmutabilityScanTests.cs 1 个 [Fact]，A 实证 pass、B 实证两处 fail（副本移除后仓库无破坏副本残留）。
2. 现有 7 手写 [Fact] + 全部 110 测不受影响。
3. `dotnet clean` + `dotnet build Swdm2.sln -warnaserror` 必 0-0；`cd swdm2; dotnet run --project tests/CoreTestsDriver` 全绿（预期 110/0 或 110+/0，取决于并入的 C1 增量）。

---

## 2. C5 — 已知债务修复批次（六条独立小任务，禁批量合并派单）

每条独立派单、独立验证。通用验证方式：`dotnet clean` + `dotnet build Swdm2.sln -warnaserror` 0-0 + CoreTestsDriver 全绿 + 全量回归（迭代四要素）。

| # | 债务 | 位置 | 修复设计 | 验收判据 |
|---|---|---|---|---|
| C5-1 | AppId 放行负数 | `AppId.cs:13-15`（守卫仅 `value != 0`）；:24 TryParse 同口径 | 守卫改 `value <= 0` 抛 ArgumentOutOfRangeException；TryParse 返回 false；负数测试 `new AppId(-1)` 期望抛 | 72 时代遗留测全绿（现有测只用正值）；新增 1-2 [Fact]（负数 ctor 抛+TryParse false） |
| C5-2 | DpapiCredentialStore 裸抛 JsonException | `DpapiCredentialStore.cs:108` | catch JsonException 包装抛 CredentialStoreException（配套"凭据文件格式损坏"语义，与现有 FormatException 分支一致） | 新增 1 [Fact]（损坏 JSON → CredentialStoreException 而非 JsonException） |
| C5-3 | CollectionDetails 零测试覆盖 | `CollectionDetails.cs:6` | 补 4-5 [Fact]：ctor 拷贝、init setter 拷贝、Equals/GetHashCode 集合语义、ChildIds 只读 | 新测全绿；ImmutabilityScan 命中 CollectionDetails |
| C5-4 | DownloadTaskId 缺显式转换运算符 | `DownloadTaskId.cs:4` | 补 `public static explicit operator Guid(DownloadTaskId id)`（对齐 AppId/PublishedFileId/UgcId 显式转换风格，:32/:35/:36） | 新增 1 [Fact] 转换往返；其余三 ID 测不受影响 |
| C5-5 | IAsyncCache XML 注释转义损坏 | `IAsyncCache.cs:8` | 修 XML 注释中的转义/格式（`<`/`>` 转义或 cref 修正） | **build -warnaserror 0-0**（此债纯构建门） |
| C5-6 | init setter 绕防御拷贝 | GameInfo.cs:16+26 / WorkshopItem.cs:31+43 / CollectionDetails.cs:15+21 | **先评估两路线报 captain 认可后再修**：①record 原生 `with` 表达式（编译器生成 copy ctor，集合字段若为 IReadOnlyList 则 with 不重新拷贝——需确认是否会引入共享可变状态风险）；②私有 setter+工厂方法（显式控制拷贝点，但破坏 init 语法一致性，调用方改造成本待估） | 产出评估对比（一行风险/成本表）报 captain；**本波不落代码** |

注：C5-1 修复后，`AppId(-1)` 在反射扫描/值对象不变量上的行为变化需同步检查 DownloadTask 等引用方（皆为正值使用，预期无影响）。

---

## 3. C6 — AsyncCache 默认 TTL + 持久化层评估（可选）

### 3.1 默认 TTL（约 3 行，可落码）
- 现状：`AsyncCache.cs:25,48` 的 TTL 是 `GetOrAddAsync(key, factory, ttl, ct)` 逐调用参数；300s 消费方在 Core 外。
- 设计：构造加 `TimeSpan? defaultTtl = null`（向后兼容，默认 null=维持现状语义"必须显式传 ttl"）。
- 语义规则：逐调用 ttl 参数非 null 时覆盖默认；为 null 时回落构造默认；构造默认也是 null 时**抛 ArgumentException**（防止"不显式传 TTL 又无默认"的静默无限缓存——不吞异常纪律）。
- 验证：现有 10 测不受影响（全部显式传 ttl）；新增 2 [Fact]：默认 TTL 生效回落 + 双 null 抛。

### 3.2 持久化层评估（不落码，产出评估）
命题：新闻磁盘缓存（D10 离线缓存回落同依赖）的持久化层落 core 原语还是上层组合？
- 路线 A（core 提供持久化原语）：core 新增 `IAsyncCachePersistence` 或 PersistentAsyncCache 装饰器。代价：core 引入文件 IO 依赖，违反"core 只定义不可变值对象+明确契约，行为放上层"的领域原则。
- 路线 B（上层组合）：消费层（或 sysfeat）在 AsyncCache 外包一层持久化源（news 缓存路径 `PathService.cs:25-30` 间加 NewsCacheDirectory=Path.Combine(Root,"news")，core.md C1 已留切口）。core 只保证 AsyncCache 内存语义+TTL。
- 倾向结论：**路线 B**。理由：core.md 既定原则 + sysfeat 已有 ConfigStore 单写者模式可复用文件原子写。评估表报 captain 裁定，本设计不直接实现。

### 3.3 TTL 数值
经验复验纪律：任何默认 TTL 数值（含 300s）属参数类经验，交付前必须在本机实测新闻/价格通道的真实新鲜度需求后标定，不照搬。

---

## 4. 派单与时间表（core-lead 只领导不亲自编码）

| 波次 | 内容 | 执行方式 | 预计 |
|---|---|---|---|
| wave-2a | C4 + C5-1..C5-5 + CircuitOpen 补值 + C6.1 默认 TTL | 每条独立 spawn 一次性自包含 prompt 的实施 subagent（prompt 含本设计对应章节+构建纪律+自检循环纪律传导）；C5-6 仅评估 | 待 captain 评审通过后排期 |
| wave-2b | C5-6 修复（依 captain 对两路线的裁决）+ C6.2 持久化层（依裁定） | 同上 | 依 wave-2a 验收 |

质量门（每条任务）：`dotnet clean` + `dotnet build Swdm2.sln -warnaserror` 0-0 → CoreTestsDriver 全绿（门=基线 110/0 或更高，CircuitOpen 补值后契约测自动+0）→ 回归四要素。

## 5. 跨域依赖声明
- CircuitOpen 补值后，steam-net 域 sn-news-impl 的临时映射 A 可移除（债务清除路径，由 steam-net 域 owner 执行，core-lead 只通知）。
- DL-2 backoff core 侧首消费默认值清单（另见对 captain 的回执）：SteamOptions 的 BackoffInitialMs=5000/BackoffMaxMs=90000/CircuitThreshold=5/CircuitCooldownMs=60000 与 DownloadOptions 的 ChunkTimeoutMs=5000 为 core 侧当前默认值，待与 dl-kernel-lead 联合对齐（经验复验纪律：标"待重标定"）。
