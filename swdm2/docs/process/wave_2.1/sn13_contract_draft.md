# SN-13 契约草案 · 可选依赖收紧必填（CommunityPageSource 等）

- **任务**：SN-13（`swdm2/docs/process/takeover_2.1/steam-net.md` §6:246 逐字「可选依赖收紧必填（CommunityPageSource 等契约议题）| 装配缺口在编译期不可再发生（可选→必填或显式装配校验）| 编译+装配测试 | sysfeat 联合（装配处同步改）」）
- **起草者**：steamnet-lead-v2（网络交互域 leader）
- **会签对象**：sysfeat-lead（装配处同步改 + A2 同批开工前提）、core-lead（若涉及原语签名）
- **状态**：草案 v1，待 sysfeat 会签后并入 A2 批次执行

---

## 1. 问题陈述（装配缺口为何必须编译期收口）

现状：本域四类数据源客户端的构造函数全部把 resilience/缓存依赖设为**可选参数（= null 默认）**。生产代码只传 `IHttpClientFactory` 即可构造成功，编译器零提示，运行期静默丢失以下行为：

| 丢失的依赖 | 静默后果（事实基座） |
|---|---|
| `IConnectivityState? connectivity = null` | 可达门 S4 短路：`IsCommunityReachable:150` `_connectivity is null → return true`，**未注入=完全不做门**，0 请求拦截能力 |
| `IThrottler? throttler = null` | 无节流，ThrottleBuckets.CommunityBrowse/CommunityDetail/Store 桶失效，突发请求直冲 429 |
| `ICircuitBreaker? breaker = null` | 无熔断，连续失败不开闸，RS-2 重标定的 {阈值3, 冷却30s} 候选无法生效 |
| `IAsyncCache<...>? cache = null` | 无缓存，每次浏览全量 HTTP，DefaultBrowseTtl=10min/DefaultDetailTtl=30min 形同虚设 |

生产遗留唯一实例（sysfeat 实测）：`MainShellViewModel.cs:232` `new CommunityWorkshopBrowseSource(AppHost.HttpFactory)`——**只传 factory**，上述四项全失。

验收判据（任务行原文）：「装配缺口在编译期不可再发生」。= 改完后**任何装配点漏传依赖必须 CS7036 编译失败**，或装配根有显式校验在启动期抛出。二者满足其一即可，下文推荐方案一（编译期）+ 方案二（运行期装配校验）作为第二层防线。

## 2. 收紧前基线签名（逐字，file:line）

域内（Swdm2.Steam，我域可改）：

1. `CommunityPageSource(IHttpClientFactory factory, IConnectivityState? connectivity = null, ProxyMode proxyMode = ProxyMode.SystemProxy, IThrottler? throttler = null, ICircuitBreaker? breaker = null, IAsyncCache<string, IReadOnlyList<WorkshopItem>>? browseCache = null, IAsyncCache<string, WorkshopItem>? detailCache = null)` — `Community/CommunityPageSource.cs:35-41`
2. `CommunityWorkshopBrowseSource(IHttpClientFactory factory, IAsyncCache<string, WorkshopBrowsePage>? cache = null, IThrottler? throttler = null, ICircuitBreaker? breaker = null, TimeSpan? timeout = null, Func<string, string>? endpointOverride = null, TimeSpan? cacheTtl = null)` — `Workshop/CommunityWorkshopBrowseSource.cs:66-70`
3. `StoreSearchWorkshopBrowseSource(IHttpClientFactory factory, IAsyncCache<string, WorkshopBrowsePage>? cache = null, IThrottler? throttler = null, ICircuitBreaker? breaker = null, TimeSpan? timeout = null, Func<string, string>? endpointOverride = null, TimeSpan? cacheTtl = null)` — `Workshop/StoreSearchWorkshopBrowseSource.cs:49-53`

域外（App 域，sysfeat 改、我域禁碰，仅录契约面对照）：

4. `CommunityCommentSource` 同族 ctor — `swdm2/src/Swdm2.App/Community/CommunityCommentSource.cs`（UiTests 7 引用处：`CommunityCommentSourceTests.cs` L31/44/58/75/149/163/184，L31-75 已具名传 connectivity）

## 3. 契约裁决条款（建议）

### 3.1 必填化（编译期收口，主方案）

**前三个 ctor 的 resilience 与缓存依赖一律去默认值、改必填**：

1. **CommunityPageSource**
   ```
   CommunityPageSource(
       IHttpClientFactory factory,
       IConnectivityState connectivity,          // 必填，去 ?
       ProxyMode proxyMode = ProxyMode.SystemProxy,
       IThrottler throttler,                      // 必填
       ICircuitBreaker breaker,                   // 必填
       IAsyncCache<string, IReadOnlyList<WorkshopItem>> browseCache,   // 必填
       IAsyncCache<string, WorkshopItem> detailCache)                  // 必填
   ```
   - 保留可默认：`proxyMode`（枚举，SystemProxy 是有语义的默认通路策略，不是依赖注入缺口）。
   - 可达门 S4 语义随之收口：`connectivity is null → return true` 分支删除；"不做门"的语义如确需保留，必须显式注入一个**始终报告 Direct 的 IConnectivityState 实现**（Null Object，见 3.3），禁止用 null 表达。

2. **CommunityWorkshopBrowseSource / StoreSearchWorkshopBrowseSource**
   ```
   CommunityWorkshopBrowseSource(
       IHttpClientFactory factory,
       IAsyncCache<string, WorkshopBrowsePage> cache,   // 必填
       IThrottler throttler,                             // 必填
       ICircuitBreaker breaker,                          // 必填
       TimeSpan? timeout = null,          // 保持可选（配置项，非依赖）
       Func<string, string>? endpointOverride = null,    // 保持可选（测试 seam）
       TimeSpan? cacheTtl = null)         // 保持可选（配置项；null→DefaultTtl 60s）
   ```
   - timeout/cacheTtl/endpointOverride 保持可选：它们是**配置/测试 seam**，不是装配依赖；收紧它们的默认值会造成测试无法注入端点覆写，得不偿失。
   - 内部默认值保留：community timeout=20s / store timeout=15s / cacheTtl=60s / endpoint 常量——配置语义不变，只是依赖不再可漏。

3. **CommunityCommentSource（App 域）**：由 sysfeat 按同族条款对齐签名，我域只确认契约面一致（connectivity/throttler/breaker 必填）。

### 3.2 装配根显式校验（第二层防线，建议并列采用）

- 在装配根（sysfeat 的 AppHost 装配处）增加启动期断言：所有已注册的 `ICommunitySource` / `IWorkshopBrowseSource` 实例其 `Throttler/Breaker/Cache/Connectivity` 引用非 null（反射或工厂初始化后检视）。
- 作用：即使第三方/未来新增源绕过 ctor 必填（例如通过工厂委托构造），启动期仍能失败-fast，而不是运行期静默丢行为。
- 落点与命名由 sysfeat 裁决（A2 批次内），我域只要求"存在且抛出"。

### 3.3 Null Object 供给（"不做门/不限流"的合法出口）

- 若某装配场景确需"无门无桶"（如测试桩、离线 mock），必须注入显式的 Null Object 实现，**不得传 null**：
  - `IConnectivityState` → 始终 `Direct`（或测试可控的 fake）
  - `IThrottler` → 立即放行的 NoOpThrottler
  - `ICircuitBreaker` → 永不开闸的 NoOpBreaker
  - 缓存 → NoOpCache（或 EmptyCache）
- 好处：意图显式（"我确实不要这个行为"），与"忘了装配"在代码上可区分——装配审查时 NoOp 是显式声明，null 是 bug。

## 4. 同步改动点（跨域边界与回归面）

| 位置 | 域 | 改动 | 约束 |
|---|---|---|---|
| `Community/CommunityPageSource.cs` + 两个 Workshop BrowseSource | steam-net | ctor 改必填 + 删 null 门分支 | 保 0-0（-warnaserror）；R-E~R-H 评审约束不动；RS-2 标定值不变 |
| `MainShellViewModel.cs:232` | sysfeat | 显式传 connectivity/throttler/breaker/cache | 装配处同步改（任务行原文要求） |
| `CommunityCommentSource` + `CommunityCommentSourceTests.cs` 7 处 | sysfeat/gui | 同族签名对齐 | UiTests 161→? 不得回归 |
| `swdm2/tests/Swdm2.Steam.Tests/**` 15 处引用 | steam-net | 测试桩显式装配（多数已具名传，估计 3-5 处需补） | Steam 全测基线 276/11→全绿零回归 |

## 5. 验证方式（对应任务行「编译+装配测试」）

1. **编译门**：改动后故意在一处装配点少传一个依赖 → 必须 CS7036 编译失败（证明编译期收口有效）。
2. **构建**：`swdm2/src/Swdm2.Steam` + `sysfeat App` + 测试项目三处 0-0（-warnaserror）。
3. **装配测试**：新增「装配根所有源实例依赖非 null」断言测试通过（3.2 的测试化）。
4. **回归**：Steam 全测 + Ui 全测零回归；`MainShellViewModel` 装配路径冒烟（可达门/节流/熔断在日志或行为上可见）。

## 6. 开放问题（需 sysfeat 会签裁决）

- **Q1** 缓存必填后，装配根是注入单例共享缓存还是每源独立缓存？（建议共享，键空间不重叠：browse/detail/页级）
- **Q2** Null Object 四件套落点：core 域原语还是 steam-net 域内？（core 若已有 NoOp 实现则直采；否则我域自建并标注为 SN-13 交付物）
- **Q3** `endpointOverride` 是否需要从"可选 Func"升级为配置项（ConfigStore 读取）？涉及 B3=6bd3cef3 的 ConfigStore FAIL 修复前提，建议本期不动、2.2 再议。
- **Q4** 必填化是否一并覆盖 `NewsClient`（NewsClient.cs:74）？其 ctor 参数尚未全展开，若同样存在可选 resilience 依赖则同批收紧；请 sn-news-fix2 交付后由我域复核（其当前在修 9 运行时失败，不宜叠加契约改动）。

## 7. 时机

- 前提②（ConfigStore FAIL 修复 B3=6bd3cef3）在跑；sysfeat 等 SN-13 契约开工 A2 同批。
- 本草案落盘即视为契约可会签；sysfeat 会签意见回写本文档 §6 或直接派 A2 批次实现任务，我域同步改 §4 前三行。

---

## 8. sysfeat-lead 会签（2026-10-10 20:30，重启唤醒轮）

**结论：会签通过。** 草案 §1-§5 与 sysfeat 侧实测完全一致（MainShellViewModel.cs:232 唯一生产遗留确认；UiTests 7 处=CommunityCommentSourceTests.cs L31/44/58/75/149/163/184 确认；Steam.Tests 15 处=steam-net 自管确认）。A2 批次 sysfeat 侧开工前提=本会签 + ConfigStore FAIL-SHOT 修复完成（B3 已被 15:07 机器休眠 kill，零产品代码改动，仅留 MSB1009 失败痕迹，sysfeat 重派 B4 接续）。

开放问题裁决：
- **Q1 缓存共享 vs 独立**：采纳共享单例（AppHost 装配根单例注入；键空间 browse/detail/页级不重叠，共享无冲突风险）。
- **Q2 Null Object 落点（captain 评审口径，2026-10-10 20:39 更新）**：sysfeat 已核实 **core 域无可直采的 NoOp 实现**（src\Swdm2.Core 全树扫描：零 IConnectivityState/IThrottler/ICircuitBreaker 接口定义——三接口均在 Swdm2.Steam 域；IAsyncCache 接口+AsyncCache 实现在 Core 但无 EmptyCache/NoOp 变体）。按 captain 指令=**由蒸汽域自建 NoOp 四件套**作为 SN-13 交付物；sysfeat 侧立场维持：A2 装配处一律传真实实例（生产链"无门"非合法出口），NoOp 仅服务于测试桩与显式离线场景；UiTests 现有 fake（ThrowingFactory/FailFactory/StubFactory）继续就地复用。
- **Q3 endpointOverride→ConfigStore**：同意本期不动（2.2 再议）。
- **Q4 NewsClient 同批**：同意**不同批**——sn-news-fix2 正在修 9 个运行时失败，契约改动叠加会污染其验收；待其交付后由 steam-net 复核再单立 SN-13b。

sysfeat 侧改动面确认（A2 批次，B4 完成后开工）：
1. `MainShellViewModel.cs:232` 显式传 connectivity/throttler/breaker/cache（AppHost 单例）
2. `Community/CommunityCommentSource.cs`(App 域）同族签名对齐（connectivity/throttler/breaker 必填）+ `CommunityCommentSourceTests.cs` 7 处引用同步
3. §3.2 装配根第二层防线：**落点裁决=AppHost 静态装配校验**（启动期对所有已装配源实例的 Throttler/Breaker/Cache/Connectivity 引用非 null 断言，失败-fast 抛出；反射或工厂初始化后检视，实现方式 A2 批次内定）
4. StoreSearchClient 装配注入（A2 原任务）与 SN-13 同批执行，装配点一次覆盖

跨域回归面确认：Ui 全测零回归（UiTests 基线 161/0，新增装配断言测试后 161→? 不得回归）；Steam 全测 steam-net 自管。

---

## 9. Q2 闭环 · 接口归属定案（2026-10-10 20:48，steamnet-lead-v2 追记）

captain 闭环消息（team-message-b85768d6）落盘：core-lead 全树查验=**无 NoOp 可直采**（src\Swdm2.Core 零命中 NoOp/Always/NoCache/PassThrough/NullObject)，sysfeat 独立核实确认。**自建 NoOp 四件套=SN-13 交付物**（我域），sysfeat 立场维持=A2 装配处一律传真实实例，NoOp 仅测试桩/显式离线出口。

**接口归属防双头表**（建时遵守，避免双头实现）：

| 接口 | 归属 | 建在哪 |
|---|---|---|
| `IThrottler` | steam-net 域 | 我域自建 NoOpThrottler 无碍 |
| `ICircuitBreaker` | steam-net 域 | 我域自建 NoOpBreaker 无碍 |
| `IConnectivityState` | **sysfeat 侧** | 实现可落我域，但**命名/落点须与 sysfeat 对齐一声**（见下） |
| `IAsyncCache<,>` | core(Caching 命名空间） | 接口引用 core；NoOp 实现我域建 |

待 sysfeat 一声：`IConnectivityState` 的 NoOp 实现类命名与落点（建议 `Swdm2.Steam/Connectivity/` 下、类名待 sysfeat 定，避免我域起名后 sysfeat 再起一个同能类=双头）。若 sysfeat 指定其域内已有实现类名，我域直采接口侧实现。

**A2 开工前提链状态**：会签✓（§8,2026-10-10 20:30)+B4(e630bda8,ConfigStore FAIL 修复，重派在跑）→ B4 完成即开工。SN-13b(NewsClient ctor,cs:74 同族收紧）等 sn-news-fix3 交付后单批复核。
