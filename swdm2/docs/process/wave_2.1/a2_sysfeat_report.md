# A2 sysfeat 装配补齐批次 · 交付报告（wave_2.1）

- 执行者：A2（sysfeat 域开发 subagent，parent=sysfeat-lead da9c6491）
- 开工：2026-10-11 ~01:30 · 终稿：2026-10-11 03:35（全门跑齐，0-0 树）
- 设计依据：`docs\process\wave_2.1\a2_sysfeat_design.md`（六节，captain 2026-10-11 00:2x 评审通过）

## ① 改动文件清单

| # | 文件 | 行号 | 性质 |
|---|---|---|---|
| 1 | `src\Swdm2.App\ViewModels\MainShellViewModel.cs` | 224-239（LoadBrowseRealAsync 改写）、241-261（ResolveBrowseAppId 新增）、263-287（CreateCommunityBrowseSource 新增）；文件 267→309 行 | 产品码（改动面①真改动+改动面④①哨兵显式化） |
| 2 | `tests\Swdm2.UiTests\Tests\Browse\CommunityWorkshopBrowseAssemblyTests.cs` | 新文件（全 190 行=6 测+4 桩+2 工具方法） | 新增守护/契约测（改动面①守护+④①） |
| 3 | `tests\Swdm2.UiTests\Tests\Community\CommunityCommentSourceTests.cs` | L149-156 / L164-171 / L193-198（3 处 ctor 显式 null 化）、L21-23（类级 remarks） | 测试侧（改动面③） |
| 4 | `src\Swdm2.App\Boot\AppHost.cs` 等 | 未改 | 改动面②只读复核=StoreSearchClient 装配确认在位（`MainShellViewModel.cs:206-213` gate/throttler/breaker 全具名注入）=零改动通过 |

未改文件（口径证据）：`CommunityWorkshopBrowseSource.cs`（蒸汽域禁改）、`LibraryPageViewModel.cs`/`WorkshopUpdateChecker.cs`（改动面4②缺口=未实现，按设计转下波）。

## ② 接口最终签名

```csharp
// src\Swdm2.App\ViewModels\MainShellViewModel.cs
internal static AppId ResolveBrowseAppId(DefaultGameService defaultGame);
// SN-W1①哨兵：Current=null 或 AppId<=0 → AppId(550)；绑定 >0 → 绑定值。不抛。

internal static CommunityWorkshopBrowseSource CreateCommunityBrowseSource(
    Swdm2.Steam.Web.IHttpClientFactory factory,
    Swdm2.Steam.Resilience.IThrottler throttler,
    Swdm2.Steam.Resilience.ICircuitBreaker breaker);
// 唯一生产装配点：cache:null（S1.3 分区缓存批次统一接，注释落码），
// throttler/breaker 具名注入，timeout/endpointOverride/cacheTtl 用类默认（[参数待重标定]不新造值）。

// 蒸汽域 ctor（未改，契约引用）CommunityWorkshopBrowseSource.cs:66-70
public CommunityWorkshopBrowseSource(IHttpClientFactory factory,
    IAsyncCache<string, WorkshopBrowsePage>? cache = null,
    IThrottler? throttler = null, ICircuitBreaker? breaker = null,
    TimeSpan? timeout = null, Func<string, string>? endpointOverride = null,
    TimeSpan? cacheTtl = null);
```

LoadBrowseRealAsync 现状（:224-239）：
```csharp
var app = ResolveBrowseAppId(defaultGame);
var source = CreateCommunityBrowseSource(AppHost.HttpFactory,
    AppHost.SharedThrottler, AppHost.SharedCircuitBreaker);
await vm.LoadFromSourceAsync(source, app).ConfigureAwait(false);
```

设计偏差（已即时报备口径）：故以两 internal helper 替代设计书的内联装配写法，
换取 internal 友元（`AssemblyInfo.cs:5` InternalsVisibleTo("Swdm2.UiTests")）守护测试
通路——设计 §一·验收判据 1 明示「internal 友元或反射断言」为准许路径；helper 同时
把 SN-W1①哨兵从内联兜底提取为可测契约。

## ③ 构建 0-0 证据 + 测试结果

- 适用门命令（sln 全量被 NU1900+DL-7 在途阻断，01:53 实测确立）：
  `dotnet build tests\Swdm2.UiTests\Swdm2.UiTests.csproj -warnaserror -p:NuGetAudit=false`
  =构建全闭包 Core/Steam/Downloads/App/UiTests 产品码。
- 交付末门：03:35 该命令 0-0（`build_a2.txt`「已成功生成。0 个警告 0 个错误」，
  时点=core 域 AsyncCache 闭合后、当前树状态）。
- 新守护测：`UiTestsDriver -- Swdm2.UiTests.Tests.Browse.CommunityWorkshopBrowseAssemblyTests`
  = **pass=6 fail=0 skip=0**（初跑 02:30 2481ms；终态复跑 03:28 2067ms，`out_a2_asm.txt`）：
  1. Assembly_Wires_Throttler_And_Breaker_Instances（反射断言 _throttler/_breaker=传入实例、_cache=null）
  2. Open_Breaker_Blocks_Fetch_Without_Http（CircuitOpen + 0 HTTP）
  3. Failure_Routes_Through_Community_Browse_Bucket（节流桶+熔断桶路由）
  4-6. ResolveBrowseAppId 未配置/AppId=0/绑定 4000 三例
- 全族回归门（03:26-03:29 跑齐，全绿，单文件 out_a2_*.txt）：

  | 族 | 过滤前缀 | 结果 |
  |---|---|---|
  | Community | `Swdm2.UiTests.Tests.Community` | pass=7 fail=0 |
  | ConfigStore | `Swdm2.UiTests.Tests.Configuration` | pass=6 fail=0 |
  | Redacting | `Swdm2.UiTests.Logging` | pass=4 fail=0 |
  | D9 | `Swdm2.UiTests.Tests.Browse.WorkshopBrowseD9Tests` | pass=5 fail=0 |
  | 新守护测 | `Swdm2.UiTests.Tests.Browse.CommunityWorkshopBrowseAssemblyTests` | pass=6 fail=0 |
  | Browse VM | `WorkshopBrowsePageViewModelTests` | pass=11 fail=0 |
  | Browse 虚拟化 | `WorkshopBrowsePageVirtualizationTests` | pass=5 fail=0 |
  | Browse 条目动作 | `WorkshopBrowseItemActionsTests` | pass=4 fail=0 |
  | **合计** | | **48 测 0 失败** |

- 夜间口径排除（既定白天窗口）：FlaUI 桌面族（BrowseItemActionsDesktopTests）
  与真实网络旅程族（BrowseRealSourceJourneyTests / WorkshopBrowseRealSourceVMTests）
  留 10-11 上午白天窗；本批改动点全部被上述夜间族覆盖（装配守护/错误映射/哨兵
  均为 stub，不经网络）。

## ④ 偏差与 discovered 缺口

1. **跨域阻断×2（非本域，均已闭合，处置符合 arbitration SOP）**：
   - gui 域 M-IA2 在制文件 `src\Swdm2.App\Ui\Pages\GameHubPage.xaml:48` 缺右花括号
     （`Foreground="{DynamicResource swdm-TextTertiaryBrush"/>`→应 `...Brush}"/>`），
     MC1000「Unexpected closing brace...」行 48 列 24；rmdir App bin/obj 重洗重现（=真
     语法缺陷非陈旧 obj 假阳性）；sysfeat 禁碰 gui 文件，上报后 gui 域 03:09:02 自修
     闭合（len 3091，一字符），bug 归属制兑现。
   - core 域 C6/S1.3 缓存批次在制编辑 `src\Swdm2.Core\Caching\IAsyncCache.cs`(03:10:30,
     GetOrAddAsync 签名变更）+`AsyncCache.cs`(03:12:42)：03:12 探得 CS0535（实现未跟
     签名）、03:19 探得 CS1061「TimeSpan 未包含 Value」(AsyncCache.cs:56,102)。core
     源码 sysfeat 禁碰，同 SOP 挂起等闭合；03:2x 自闭合（Community 族驱动门转绿）。
   - 判死线按 captain 顺延口径（gui 闭合+2h、core 闭合+2h）；A2 无责（两次均为他域
     在制未构建文件，非 sysfeat 改动），处置=停手不私改+定时重探+上报。
2. 改动面4②缺口确认未实现（只读核实）：`LibraryPageViewModel.cs:162-169`
   CheckForUpdatesAsync 将 result.Value 全部 Add 进 UpdateCandidates 不查 AppId；
   `:198-210` EnqueueAllUpdatesAsync 直接 `candidate.RemoteItem.AppId.Value.ToString()`
   + `new DownloadTask(..., candidate.RemoteItem.AppId, dest)` 无 AppId>0 过滤；
   `WorkshopUpdateChecker` 亦不过滤。按设计=缺口记录转下波（S1.x 候选阶段过滤批次），本批不实现。
3. NL1900/NU1900 环境阻断（团队共知）：api.nuget.org 漏洞审计在线查询被网络拒，
   sln 级 `-p:NuGetAudit=false` 不完全奏效；本批次门命令以 UiTests 单工程+
   `-p:NuGetAudit=false` 绕过（01:53 实测 0-0）。
4. CommunityWorkshopBrowseSource 无 connectivity 门参数（蒸汽域契约）：
   browse 侧「断链不再恒通」=熔断器开态拦截（真实场景证据=测 2）；S0.2 可达门
   （CommunityPageSource/CommunityCommentSource 等三客户端）已有 Unreachable 场景
   断言（CommunityCommentSourceTests L26-50）且全绿。

## ⑤ 终态工作树状态（未中断，全绿交付）

- A2 改动 4 文件全部落盘（①清单），两次跨域阻断（④）均已由归属域自闭合：
  gui GameHubPage.xaml 03:09:02 修复、core C6/S1.3 03:2x 闭合。
- **工作树终态=0-0 绿**：03:35 `dotnet build tests\Swdm2.UiTests\Swdm2.UiTests.csproj
  -warnaserror -p:NuGetAudit=false` = 0 警告 0 错误（`build_a2.txt`），时点在两次
  跨域闭合之后；全族驱动门 48 测 0 失败（③表）于 03:26-03:29 跑齐。
- 无未落盘改动、无半成品编译态；本批未 commit（版本管理归 captain）。
- 留白天窗的复验项（夜间口径排除，非阻断）：FlaUI 桌面族
  （BrowseItemActionsDesktopTests）与真实网络旅程族
  （BrowseRealSourceJourneyTests / WorkshopBrowseRealSourceVMTests）——本批改动点
  全部不经网络/不经桌面（装配守护/错误映射/哨兵均为 stub），夜间族已全覆盖。

## ⑥ captain 两附加条款落实证据

- **条款①（真实场景证据，非仅编译期非 null）**：
  `CommunityWorkshopBrowseAssemblyTests.Open_Breaker_Blocks_Fetch_Without_Http`
  ——旧装配 breaker=null 时 ResiliencePipeline（Throttler.cs:222-228 `breaker is not null`
  短路）永不熔断=「恒通」根因；装配后 AlwaysOpenBreaker 形态下 FetchAsync 直
  `SteamError.CircuitOpen` **且 0 HTTP**（ThrowingFactory.CreateClient 被调即抛=
  若 0 请求契约被越过测试显式失败）。PASS 证据=out_a2_asm.txt 02:30。
- **条款②（cache:null 注释+S1.3 引用落码）**：
  `MainShellViewModel.cs` CreateCommunityBrowseSource 签名行内
  `cache: null, // S1.3:AsyncCache TTL 归 core 域分区缓存批次统一接，本批不引`
  +方法级 /// 注释「cache **故意 null**...core C6/S1.3 分区缓存批次统一接（IA 重构
  S1.3 分区缓存+在途取消），本批引 cache=范围扩大风险」；并在测试侧以
  `Assert.Null(Field(source, "_cache"))` 把该决策钉成可执行断言。
