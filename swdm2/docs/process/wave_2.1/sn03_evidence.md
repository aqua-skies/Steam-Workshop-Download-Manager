# SN-3 契约证据：四客户端韧性接线现状 + ctor 可选依赖清单

> 执行者：sn-workshop-dev（steamnet-lead-v2 派单）· 快照时间 2026-10-10 02:10 · **只读核查，未改任何代码**
> 依据：任务书 wave A #1；takeover_2.1/steam-net.md §2.6+§6 SN-3/SN-13 行；sysfeat B2 交付报告 b2_sysfeat_s01_s02.md §三/§四

## 一、结论先行

1. **装配缺口已消除**：steam-net.md §2.6:174 / sysfeat.md:110 记录的「AppHost#112-114 与 MainShellViewModel#206 未注入」是**修复前快照**。当前代码四客户端**全部已注入**（sysfeat B2 波次 S0.2，见 b2_sysfeat_s01_s02.md §三；StoreSearchClient 的 A2 方案也已落地到 MainShellViewModel.cs:208-211）。旧报告相关行应标注「已被 sysfeat S0.2 取代」，防再误用。
2. **SharedCircuitBreaker / SharedThrottler：四客户端 100% 注入**。
3. **SharedConnectivityGate：仅 Web 两客户端直接注入**；Community 两源注入的是 `connectivity: _connectivity`（`ConnectivityStateService`，即 `IConnectivityState` 数据源），其等价门=Community 端点门（`IsCommunityReachable` Direct/ViaProxy 放行），不是 `SharedConnectivityGate` 实例（`SteamWebApiClient.StateConnectivityGate` 只校验 Api 端点）。这是端点粒度差异，非缺陷（b2 §三·可达门语义已确认）。
4. **残留缺口=SN-13 契约侧**：五个客户端 ctor 的韧性依赖**全部可选 null**，编译期无法防止再次断链。
5. **扩展发现（第五客户端）**：`CommunityWorkshopBrowseSource` 同模式断链**尚未修复**——装配点 `MainShellViewModel.cs:232 new CommunityWorkshopBrowseSource(AppHost.HttpFactory)` 只传 factory，throttler/breaker=null（无节流无熔断直发），且 ctor **无任何可达门参数**。

## 二、证据表：四客户端 ctor 签名 × 装配现状

| 客户端 | ctor 位置 | ctor 韧性签名（当前） | 生产装配点 | 注入现状 |
|---|---|---|---|---|
| `SteamWebApiClient` | `src/Swdm2.Steam/Web/SteamWebApiClient.cs:43-45` | `factory` 必填；**`IConnectivityGate? gate=null`、`IThrottler? throttler=null`、`ICircuitBreaker? breaker=null`**、`timeout?`、`endpointOverride?` 全可选 | `src/Swdm2.App/Boot/AppHost.cs:153-154` | ✅ `gate:_gate, throttler, breaker`（=AppHost.Shared* 三件同源实例） |
| `CommunityPageSource` | `src/Swdm2.Steam/Community/CommunityPageSource.cs:35-41` | `factory` 必填；**`IConnectivityState? connectivity=null`**、`proxyMode`、**`throttler=null`、`breaker=null`**、`browseCache?`、`detailCache?` 全可选 | `AppHost.cs:155-156` | ✅ `connectivity:_connectivity, throttler, breaker`（⚠️注入的是 `IConnectivityState` 而非 gate；`SharedConnectivityGate` 未直接消费） |
| `CommunityCommentSource` | **`src/Swdm2.App/Community/CommunityCommentSource.cs:35-38`（⚠️类文件在 App 项目= sysfeat 域）** | `factory` 必填；**`connectivity=null`、`throttler=null`、`breaker=null`** 全可选 | `AppHost.cs:157-158` | ✅ 同 CommunityPageSource（`connectivity:_connectivity`） |
| `StoreSearchClient` | `src/Swdm2.Steam/Web/StoreSearchClient.cs:35-37` | `factory` 必填；**`gate=null`、`throttler=null`、`breaker=null`**、`timeout?`、`endpointOverride?` 全可选 | `src/Swdm2.App/ViewModels/MainShellViewModel.cs:208-211` | ✅ `gate:AppHost.SharedConnectivityGate, throttler:AppHost.SharedThrottler, breaker:AppHost.SharedCircuitBreaker`（A2 已落地，与 b2 §四方案逐字一致） |

AppHost 侧三共享件装配（`AppHost.Start`）：
- `_gate = new SteamWebApiClient.StateConnectivityGate(_connectivity)`（AppHost.cs:111；嵌套类，裸引用会 CS0246——b2 §三踩坑记录）
- `_breaker = new CircuitBreaker(SystemTimeProvider.Instance, steam.CircuitThreshold, steam.CircuitCooldownMs)`（AppHost.cs:114-115；与 SteamCmdDeployer/SteamCmdProvider 同一实例=全 App 单熔断器分桶计数）
- `_throttler = new Throttler(SystemTimeProvider.Instance)`（AppHost.cs:116；默认间隔 DefaultIntervals；Api 100ms/Store 250ms ⚠️待重标定）

## 三、静默失效机制（null 旁路，为何"可选"= 编译期漏洞）

- `ResiliencePipeline.ExecuteAsync`（`src/Swdm2.Steam/Resilience/Throttler.cs:209-231`）：`breaker==null`→跳过开态检查（:217/:222）+ 跳过结果计熔断（:225-229）；`throttler==null`→跳过 `AcquireAsync`（:219）。**null=直通且无日志**。
- `CommunityPageSource.IsCommunityReachable`（CommunityPageSource.cs:147-155）：`_connectivity==null`→`return true` 恒通（违背接口「未可达 0 请求」契约）；`CommunityCommentSource` 同构（:51）。
- 结论：四客户端装配虽已修，**ctor 全 null 的契约漏洞使任何新装配点/重构都可能无声回退**——SN-13 的必要性成立。

## 四、扩展发现：CommunityWorkshopBrowseSource（第五客户端）

- ctor（`src/Swdm2.Steam/Workshop/CommunityWorkshopBrowseSource.cs:52-56`）：`factory` 必填；`cache?`、**`throttler=null`、`breaker=null`**、`timeout?`、`endpointOverride?`、`cacheTtl?` 全可选，**且无 connectivity/gate 参数**（与 Community 两源不同构）。
- 装配点 `MainShellViewModel.cs:232`：`new CommunityWorkshopBrowseSource(AppHost.HttpFactory)` → throttler/breaker=null，走 `ThrottleBuckets.CommunityBrowse`（="browse" 桶，Throttler.cs:57）但**节流桶从未被消费**。
- 该类的 429 学费防护四件套注释（:23-27：指纹头/节流桶/熔断/缓存深拷贝）与装配事实矛盾——同 S0.2 修复前的「注释声称共享而实现未接线」模式。
- 建议：**S0.2 修复范围扩大**（sysfeat 装配点 #232 补 `throttler: AppHost.SharedThrottler, breaker: AppHost.SharedCircuitBreaker`）+ SN-13 收紧范围纳入本类；是否补可达门参数（对齐 Community 两源）归 leader 裁决。

## 五、SN-13 收紧对象与跨域边界

| ctor（收紧=gate/connectivity/throttler/breaker 可选→必填） | 归属 | 调用点（全部在 App/ 域=sysfeat，本域禁碰） |
|---|---|---|
| `SteamWebApiClient` Web/SteamWebApiClient.cs:43 | **本域可改 ctor** | AppHost.cs:153（已传齐，收紧后零改动） |
| `StoreSearchClient` Web/StoreSearchClient.cs:35 | **本域可改 ctor** | MainShellViewModel.cs:208（已传齐） |
| `CommunityPageSource` Community/CommunityPageSource.cs:35 | **本域可改 ctor** | AppHost.cs:155（已传齐） |
| `CommunityWorkshopBrowseSource` Workshop/CommunityWorkshopBrowseSource.cs:52 | **本域可改 ctor**（throttler/breaker） | MainShellViewModel.cs:232（**未传 throttler/breaker**，sysfeat 需同步改一行） |
| `CommunityCommentSource` **App/Community/CommunityCommentSource.cs:35** | ⚠️**类文件在 App 项目=sysfeat 域** | AppHost.cs:157（已传齐） |

**测试影响面**（收紧后必须同步补参数的 ctor 调用点）：
- `tests/Swdm2.Steam.Tests/`：StoreSearchClientTests.cs:30/45/62、SteamWebApiOnlineTests.cs:34/69、SteamWebApiClientTests.cs:177/229/277/293、ResilienceTests.cs:316/335/366（SteamWebApiClient）、CommunitySourceTests.cs:90/108/125/137/147/163/190/214（CommunityPageSource）
- `tests/Swdm2.UiTests/`：Community/CommunityCommentSourceTests.cs:31/44/58/75/149/163/184（该文件 sysfeat 域所写，b2 §一已记录）
- 合计约 22 处测试调用点 + 5 个 ctor 签名。`timeout`/`endpointOverride`/`cache`/`proxyMode` 保持可选（测试注入语义）。

## 六、零信任核对（读到的原始锚点，可复查）

- AppHost.cs:60-89（Shared* getter）、:91-174（Start 装配链，四客户端 :153-158）
- MainShellViewModel.cs:198-216（SettingsPageVM+StoreSearchClient 注入）、:224-239（LoadBrowseRealAsync=Browse 源装配）
- IConnectivityGate 定义 `Web/ISteamWebApiClient.cs:33-36`（仅 `IsApiUnreachable`）；IConnectivityState 定义 `Connectivity/IEndpointProbe.cs:21-27`（快照+Changed 事件）
- ThrottleBuckets 四桶 `Resilience/Throttler.cs:51-64`；DefaultIntervals :78-84
- 1.x 参数化先例：`legacy/swdm/core/steam_api.py:758-764`（`actualsort=browsesort=sort` 参数化，SN-1 映射表参考）
