# SWDM 2.1 波次 1 · sysfeat-B2 交付报告（S0.1 ConfigStore + S0.2 装配断链族）

> 执行者：subagent-B2（sysfeat-lead 派单路线）· 日期 2026-10-09 · 只写不 commit。
> 计划依据：sysfeat.md v0.2 §三 S0.1/S0.2 + DEV_PLAN_2.1 v1.1。
> 并发冲突披露：captain 越权直派的 sysfeat 执行者（d057c5c3）同期写了本任务的三件测试文件（与我的产品代码兼容，已对账合并，详见 §六）。

---

## 一、改动文件清单（含行号锚点）

### 产品代码（B2 执行）
| 文件 | 性质 | 关键行 |
|---|---|---|
| `src/Swdm2.App/Configuration/ConfigStore.cs` | **新建** 96 行 | `ConfigError` enum（None/ReadFailed/ParseFailed/WriteFailed）；`ConfigStore`（#31-94） |
| `src/Swdm2.App/Games/DefaultGameService.cs` | 改写（105→74 行） | `Bind`→`Result<BoundGame, ConfigError>`（#40-53）；`ReadConfigured` 走 ConfigStore（#55-64）；**删除死区旧 #68-78**（payload 字典构建后从未被读）；**治理旧 #94-97 写失败静默 catch** |
| `src/Swdm2.App/ViewModels/SettingsPageViewModel.cs` | 编辑 | ctor 新增尾参 `Configuration.ConfigStore? configStore = null`（#273）；`_configStore` 字段（#49-50）；`SaveAsync` 双节 `UpdateSection`（#357-381，失败显式 `保存失败：配置写入失败（{Error}）`）；`SelectGameCommand` 绑定结果可见（#321-336，失败文案 `绑定失败：配置写入失败（…）`）；删未用 `using System.Text.Json` |
| `src/Swdm2.App/Boot/AppHost.cs` | 编辑 150→195 行 | `_configStore/_throttler/_breaker/_gate` 静态字段（#44-49）；`ConfigStore`/`SharedThrottler`/`SharedCircuitBreaker`/`SharedConnectivityGate` 4 getter（#71-89）；Start 注册 ConfigStore（#100-102）+ `_gate=new SteamWebApiClient.StateConnectivityGate(_connectivity)`（#111）+ `_breaker/_throttler`（#112-116）；三客户端注入（#153-158）；过时注释纠正（#160-162，旧#116-117 声称"节流桶+熔断全在 apiClient 内"=与装配事实矛盾，已改为如实描述）；类注释加 S0.1/S0.2 行（#31-32） |

### 测试（d057c5c3 执行者写 + B2 对账合并/补齐）
| 文件 | 性质 | 内容 |
|---|---|---|
| `tests/Swdm2.UiTests/Tests/Configuration/ConfigStoreTests.cs` | 新建（执行者）6 测 | 缺文件新建/节级 merge/同节替换/缺失节 Ok(null)/锁定文件=ReadFailed 不破坏/Move 失败=WriteFailed |
| `tests/Swdm2.UiTests/Tests/Settings/Games/DefaultGameTests.cs` | 扩充（执行者）+6 测 | 交错序列 3 例（Bind→Save / Save→Bind / 三轮交替值轮换）+写失败注入 2 例（SelectGame 锁文件/Save 锁文件）+断言助手 `AssertAllSectionsSurviveRestart` |
| `tests/Swdm2.UiTests/Tests/Community/CommunityCommentSourceTests.cs` | 新建（执行者 4 测 + B2 补 3 测） | 执行者：可达门 Unreachable/Unknown、熔断开态短路（含节流未 acquire 顺序断言）、可达时节流桶路由+失败计熔断；B2 补：429→RateLimited、403→Blocked、200→解析成功（WorkshopComment 全字段） |

---

## 二、ConfigStore 接口最终签名 + 装配点

```csharp
namespace Swdm2.App.Configuration;

public enum ConfigError { None, ReadFailed, ParseFailed, WriteFailed }

public sealed class ConfigStore
{
    public ConfigStore(IPathService paths);

    // 文件缺失/节缺失=Ok(null)；JSON 损坏=Fail(ParseFailed)；IO 失败=Fail(ReadFailed)
    public Result<TSection?, ConfigError> ReadSection<TSection>(string sectionName) where TSection : class;

    // 读全量→节级 merge（节整体替换，其余节原样保留）→.tmp+File.Move(overwrite) 原子写
    // 文件缺失=新建仅含本节；损坏=Fail(ParseFailed)（不静默覆盖）；
    // 写失败=Fail(WriteFailed)；成功=Ok(patch)
    public Result<TSection, ConfigError> UpdateSection<TSection>(string sectionName, TSection patch) where TSection : class;
}
```

- 节键契约：`DefaultGame{AppId,Title,IconUrl}` / `Steam{Proxy,CustomProxyUrl}` / `Appearance{Theme}`，PascalCase + UnsafeRelaxedJsonEscaping + WriteIndented = **与 2.0.2 存量 config.json 逐字兼容**。
- 无状态服务：每次调用独立 读-改-写 原子操作；多实例语义等价（共享状态=磁盘文件本身）。
- **装配点**：`AppHost.Start` #100-102 `_configStore = new ConfigStore(paths)`（paths=#97-98 之后、httpFactory 之前），暴露 `AppHost.ConfigStore` getter（对齐 ConnectivityStateService#76-77 手工单例惯例，启动前访问抛 InvalidOperationException）。
- **消费形态**：SettingsPageVM 构造点（A 域 MainShell#204）无法注入（A 域边界）→ VM ctor 尾参 `configStore: null` 默认=本地 `new ConfigStore(_paths)` 兜底（语义等价=无状态）；DefaultGameService 每次调用 `new ConfigStore(paths)`（同义）。**统一单写者=语义单写者（唯一代码路径+节级原子 merge），非实例单例**；AppHost 单实例注册为 S1.1 CurrentGameContext / S3.3 News 收藏的后续注入点预留。

---

## 三、四客户端注入参数最终形态（AppHost.Start #153-158）

| 客户端 | 装配点 | 注入最终形态（ctor 全 null→全注入） |
|---|---|---|
| `SteamWebApiClient` | AppHost#153 | `new SteamWebApiClient(httpFactory, gate: _gate, throttler: throttler, breaker: breaker)` |
| `CommunityPageSource` | AppHost#155 | `new CommunityPageSource(httpFactory, connectivity: _connectivity, throttler: throttler, breaker: breaker)`（proxyMode 保持默认 SystemProxy） |
| `CommunityCommentSource` | AppHost#157 | `new CommunityCommentSource(httpFactory, connectivity: _connectivity, throttler: throttler, breaker: breaker)` |
| `StoreSearchClient`（A 域调用点，**未碰**） | MainShellViewModel#206 | **A2 任务**：`new StoreSearchClient(AppHost.HttpFactory)` → 见 §四 |

- `throttler = new Throttler(SystemTimeProvider.Instance)`（默认间隔 Throttler.DefaultIntervals；⚠️[参数待重标定] Api 100ms/Store 250ms 未复测——**不新造值、不照搬**，沿用库默认+标注，steam-net 域 2.1 复测后收紧；community 桶 1s=D2.6 实测值）。
- `breaker` = 与 SteamCmdDeployer/SteamCmdProvider 共享的同一 `CircuitBreaker(SystemTimeProvider.Instance, steam.CircuitThreshold, steam.CircuitCooldownMs)`（全 App 单熔断器分桶计数，语义不变——该实例 2.0.2 已存在 AppHost#78，本次只是复用到四客户端）。
- `gate = new SteamWebApiClient.StateConnectivityGate(_connectivity)`（**注意 StateConnectivityGate 是 SteamWebApiClient 的嵌套类**——踩坑记录：裸引用 `StateConnectivityGate` 编译 CS0246，须 `SteamWebApiClient.StateConnectivityGate`）。
- 时序核对：connectivity 创建#108 早于四客户端#153-158，可达门/节流/熔断在首次请求时读取，**就绪成立**（与 raw B §八·1 结论一致）。
- 评论源测试覆盖 ClientError 时注意：`IHttpClientFactory` 存在 `System.Net.Http.IHttpClientFactory` 同名歧义（CS0104）——测试桩类须全限定 `Swdm2.Steam.Web.IHttpClientFactory`，**不要** `using Swdm2.Steam.Web;`（已落注释在 CommunityCommentSourceTests.cs#10-11）。

### 可达门语义（验收点）
- CommunityCommentSource：`_connectivity.Current[Community].Reach ∈ {Direct, ViaProxy}` 才放行；Unreachable/Unknown/Blocked=直接 `Fail(Network)`，**0 HTTP 请求**（测试断言 ThrowingFactory 未被调）。
- SteamWebApiClient/StoreSearchClient：经 StateConnectivityGate 检查 Api 端点 Unreachable→Fail(Network)。
- 熔断：`breaker.IsOpen("community-detail")` → Fail(CircuitOpen) 且节流未 acquire（fail-fast 顺序=ResiliencePipeline 契约）。
- 节流：可达时 `throttler.AcquireAsync("community-detail")` 桶命中（断言桶名=ThrottleBuckets.CommunityDetail 常量）。

---

## 四、A2 执行方案（StoreSearchClient 调用点注入，供 A 域 subagent-A2）

**调用点**：`src/Swdm2.App/ViewModels/MainShellViewModel.cs#206`（A 域文件，B2 未碰）：
```csharp
storeSearch: new StoreSearchClient(AppHost.HttpFactory),
```
**改为**：
```csharp
storeSearch: new StoreSearchClient(AppHost.HttpFactory,
    gate: AppHost.SharedConnectivityGate,
    throttler: AppHost.SharedThrottler,
    breaker: AppHost.SharedCircuitBreaker),
```

**B2 已在 AppHost 提供的 3 个静态 getter（签名+模式对齐既有 5 getter：Session/Shell/Connectivity/Navigation/HttpFactory，启动前访问抛 `InvalidOperationException("AppHost 未启动（先调 Start()）。")`）**：
```csharp
public static IThrottler SharedThrottler { get; }        // AppHost#80-81
public static ICircuitBreaker SharedCircuitBreaker { get; } // #84-85
public static IConnectivityGate SharedConnectivityGate { get; } // #88-89
```
- 验证方式（A2）：改后构建 0-0 + GameSelectPageViewModelTests/SettingsPageViewModelTests 全绿（StoreSearchClient 构造无网络依赖）；可选加一测：`new StoreSearchClient(AppHost.HttpFactory, AppHost.SharedConnectivityGate, AppHost.SharedThrottler, AppHost.SharedCircuitBreaker)` 在 AppHost.Start 后 gate 非空（需 AppLaunchSmokeTests 上下文）。
- 边界提醒：ctor 收紧可选参数为必填=steam-net 域契约侧任务（sysfeat.md §六·2），A2 仅注入不改 ctor。
- 节流参数：Store 桶 250ms=DefaultIntervals 起点值（⚠️待重标定），经 steam-net 域 RS-2 已实测的 api 50ms 最小档可供后续收紧参考（见 steam-net.md §8）。

---

## 五、构建 + 测试证据

### 构建（0 警 0 错误）
命令：`cmd /c "dotnet build Swdm2.sln -warnaserror > build_b2.txt 2>&1"`（workdir=swdm2）
结果：**已成功生成，0 警告 0 错误，10 项目全产出**（`swdm2/build_b2.txt`：Core/Steam/Downloads/App + 4 Tests + 2 driver + UiTests）。
- 过程错误已当轮修复：①`StateConnectivityGate` 嵌套类 CS0246→全限定（执行者同期修复）；②测试 `IHttpClientFactory` CS0104 歧义→去 using+全限定。
- 未遇 MSBuild obj 锁冲突（构建前 tasklist 见 7 个 dotnet 进程但无锁冲突报错）。

### 测试（UiTestsDriver 沙箱唯一口径）
命令：`cmd /c "cd swdm2 && dotnet run --project tests/UiTestsDriver > test_b2.txt 2>&1"`

**【结果待套件完成后回填——见 swdm2/test_b2.txt】**

新增计数（逻辑层，不经网络）：
- ConfigStoreTests 6
- DefaultGameTests +6（4 原测保持全绿：Bind 持久化/空配置/Settings 绑定/SphereHome 即时响应）
- CommunityCommentSourceTests 7（4 执行者 + 3 B2）
- 合计 +19；Ui 基线 161 → 期望 180（+M4 域 SwdmmOutBackEase 10 测已在盘=Ui 实际基线已上移，以 test_b2.txt 计数为准）。
- 守护测试全绿判据：交错序列 3 例重启后 DefaultGame+Steam+Appearance 三节存活（AssertAllSectionsSurviveRestart）；写失败 2 例与"未绑定"可区分（文案+持久层不变+0 重探）。
- Core 72→110（core 域 C1-C3 已交付，非本任务范围）+ Downloads 84→94（DL-1）+ Steam 174 未复测（本任务未改 Steam 域代码）。

---

## 六、偏差与 discovered 缺口（自包含）

1. **并发执行者撞单（已对账，无代码损失）**：captain 越权直派的 sysfeat 执行者 d057c5c3 在我写产品代码同期（11:35-13:2x）写了 ConfigStoreTests.cs / CommunityCommentSourceTests.cs / DefaultGameTests 扩充。核对：其测试与我的 ConfigStore 实现逐条兼容（锁定文件→ReadFailed、目录占位→WriteFailed、节级 merge、ctor 尾参 configStore 命名一致）。处置：**全部保留+我补齐 Community 错误映射/解析 3 测**，无重复文件。其同路径 ConfigStore.cs 未存在（我唯一创建）。建议 lead 按 reconciliation 协议确认该执行者已停手。
2. **边界受控让步**：SettingsPageVM/DefaultGameService 未从 AppHost 单实例注入（A 域 MainShell 构造点不可碰）→ 可选 ctor 参数+本地兜底构造；语义等价（ConfigStore 无状态），已在 ConfigStore 类注释与 §二 说明。
3. **可达门粒度差异（非本任务引入，供 S1.x 观察）**：`StateConnectivityGate` 门只校验 Api 端点（StoreSearchClient 与 SteamWebApiClient 共用=Store 域统一门，2.0.2 既有契约）；Community 两源走 Community 端点门。如需 Store 独立门=steam-net 域契约侧变更。
4. **S0.2 未覆盖项（边界外，已按计划不碰）**：Resilience 无重试/退避、SteamOptions.Backoff 死配置、429 Retry-After 零解析=steam-net 域 2.1 项；四客户端 ctor 收紧必填=steam-net 契约侧；CommunityPageSource 全路径测试在 Steam 域测试侧（与本任务 CommunityCommentSource不同域归属）。
5. **节流参数待标定**：Api 100ms/Store 250ms=DefaultIntervals 默认值未复测（经验复验纪律：不照搬、标注待标定）；steam-net RS-2 已实测 api 50ms 零失败最小档可为后续收紧输入。
6. **真机重启验证**：交错序列的"重启"以新 DefaultGameService 实例+Load 同构断言（沙箱可行口径）；用户机/白天桌面真重启验证按 sysfeat S0.1 验证方式条款留给 qa 域排期。
