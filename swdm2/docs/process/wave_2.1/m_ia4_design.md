# M-IA4 契约落地收口 · 测试设计（待 captain 复核）

作者：gui-lead-v3 · 2026-10-11 14:36
状态：**已提交复核（team-message-2af80a81-cf9d-4b58-8886-baed29b15f41），未批准前不写测试码**
依据：g_ia_plan §2/§3（已批准计划）+ 代码实读（等级 1 证据）

## 0. 现状结论（实读后与计划的差异）

| 契约 | 实现状态 | 测试现状 |
|---|---|---|
| §2.1 返回栈 | **M-IA1 已实现**（PageNavigationService.cs:29-30 双栈、:77 `Navigate<T>(AppId,...)`、:169 `SwitchGame`、:209 `SwapDirect(page,AppId,...)`、:153 GoBack 游戏栈优先） | 三组断言已在 M-IA1 落地（PageNavigationTests.cs:134-251），ZZNavigation=10/0 |
| §2.2 缓存失效 | **M-IA3 已实现**（WorkshopBrowsePageViewModel.cs:203-221 `EnsureSectionGame`） | 6 测已落地（GameHubSectionGuardTests.cs:51-115） |
| §2.3 在途取消 | **分区层未接线=真实缺口**：GameHubPage.xaml.cs:110 fire-and-forget 无 token；LoadFromSourceAsync 收 ct 但无人传；`if(IsLoading)return`(L229) 吞掉 B 的加载；结果写入（L244-251）无 token/GameId 双守卫 | 零测试 |
| §2.4 NoSecondCurrentGame | DefaultGameService=授权单一持有人（MainShellVM:119 单例，其余消费者只读订阅）；**真实违约=GameHubPage.GameId { get; set; }**（GameHubPage.xaml.cs:32，公开可变 AppId 属性，违背"GameId 仅作参数"） | 零守护测试 |

## 1. 四契约测试设计与红绿断点

### §2.1（ZZNavigation 扩展 + 变异红绿证据）
- 扩展一条真缺口测试 `AppId_NullGuards_Throw`：`Navigate<T>(null!)`/`SwitchGame(null!)`/`SwapDirect(page,null!)` 三处 ArgumentNullException（当前零覆盖）→ ZZNavigation 10→11。
- 红绿证据（实现已存在⇒变异法）：GoBack() 改单栈弹序 → 断言组 1/3 红；SwitchGame() 去掉 `_gameStack.Clear()` → 断言组 2 红；还原 → 绿。变异码仅截红，随即还原，不落盘。

### §2.2（Browse 族扩展 + 变异红绿证据）
- 补端到端重载行为测（当前测只到守卫方法，未串"过期 GameId⇒触发重载、不渲染陈旧列表"链）：假源（IWorkshopBrowseSource+TaskCompletionSource 确定性）——VM 持 A 数据 → `EnsureSectionGame(B)`=true → 断言 PageItems 空（不渲染陈旧列表）→ `LoadFromSourceAsync(fakeB,B)` 完成 → B 条目渲染。
- 变异红绿：`EnsureSectionGame` 去掉丢弃缓存分支 → 失效路径测红；还原绿。

### §2.3（新测，真实红）· 落点 `tests/Swdm2.UiTests/Tests/Browse/InFlightCancellationTests.cs`
- 测 A「迟到结果不写入 B 的 UI」：fakeA(TCS 未完成) → `EnsureSectionGame(A)`+`LoadFromSourceAsync(fakeA,A)` → 切 B：`EnsureSectionGame(B)`+`LoadFromSourceAsync(fakeB,B)` → **当前代码 fakeA 完成后 A 条目写入 SectionGameId=B 的 VM（真实红）+ B 的加载被 `IsLoading` 吞（B 永不加载，第二真实红）** → 实现后 A 被取消不写、B 加载并渲染。
- 测 B「同游戏在途幂等不重发」：同 appId 二次调用直接 return（D9.2 语义保留）。
- 实现（g_ia_plan §2.3 已批准设计文字内）：WorkshopBrowsePageViewModel.LoadFromSourceAsync 加 Interlocked/CTS 模式（范式=GameSelectPageViewModel.cs:101-103 付学费版）：加载入口取消旧 `_loadCts`；同游戏在途 return（幂等）；await 后写结果前校验 `token.IsCancellationRequested || _sectionGameId != appId` 双守卫；finally 仅当前 token 持有者置 IsLoading=false。签名不变（`LoadFromSourceAsync(source,appId,ct=default)` 保持 MainShellVM:237 启动路径兼容）；EnsureWorkshopSection 调用面不变。

### §2.4（新守护测试，真实红）· 落点 `tests/Swdm2.UiTests/Tests/Guard/NoSecondCurrentGameGuardTests.cs`
- G1 反射扫 Swdm2.App 全程序集：名字含 "Current" 且类型 ∈ {AppId±,CurrentGameContext±,BoundGame±,GameInfo±} 的实例成员 ⇒ **恰好= {DefaultGameService.Current}**（ThemeService.Current=SwdmTheme/ConnectivityStateService.Current=字典/ModDetailPageVM.CurrentId=PublishedFileId 均自然落网外）。
- G2 反射扫：公开 set（排除 init-only）的 AppId 属性/字段 ⇒ 禁止。**当前 GameHubPage.GameId 真实违约→真红**；改 `{ get; init; }` 后绿。
- G3 源码 grep 双保险：BaseDirectory 向上 walk 找 `src\Swdm2.App`（UiTests bin 与 driver bin 两布局均可达，driver bin 证实含 Swdm2.App.dll 副本）；正则扫 Current 游戏型声明（DefaultGameService.cs 白名单）+ public set AppId 声明。
- 编译期轴=既有类型系统不变量（CurrentGameContext sealed record 全 get-only=C3；AppId ctor>0=C5-1），测试文档注明为既有证据。

## 2. 落点文件清单（4 新/2 改）
- 新：PageNavigationTests.cs（+1 测）│ InFlightCancellationTests.cs │ NoSecondCurrentGameGuardTests.cs │ §2.2 端到端测并入 GameHubSectionGuardTests.cs
- 改：`src/Swdm2.App/ViewModels/WorkshopBrowsePageViewModel.cs`（§2.3 取消机制）│ `src/Swdm2.App/Ui/Pages/GameHubPage.xaml.cs`（GameId init 化，1 行）
- GameId→init 影响面已 grep 确认零改调用点：三处构造全对象初始化器（SphereHomePageViewModel.cs:89 / GameSelectPageViewModel.cs:223 / SphereHomePage.xaml.cs:68-70）；News/Price 分区页本就 get-only+ctor 赋值。

## 3. 证据与构建门
- 四契约红绿证据 8 份 `out_*.txt` 留盘 swdm2/；构建 0-0×2（App+UiTests，-warnaserror + `-p:NuGetAudit=false -nowarn:NU1900` 双保险）；driver 七族分批回归（基线 97/0：ZZNavigation 10/DeadButton 5/HomeSphere 16/GameSelect 8/Smoke 8/Transition 5/Browse 45）；族内全量串跑会挂起→分批纪律；新族识别须重建 driver 刷新 UiTests.dll 副本；写盘前全局串行锁探针（Get-Process dotnet + 近 2min 无新 build_*.txt）。

## 4. 待 captain 拍板
1. §2.3 VM 内 CTS 取消机制（产品码改动）在已批准 §2.3 设计文字内，gui-lead-v3 认为无需按"偏离"另批，请确认。
2. §2.4 GameId→init 化是守护测试驱动的最小实现后果，同请确认。

## 5. 执行顺序（复核准许后）
§2.3 新测截真红（最有价值）→ §2.4 守护测试+GameId init → §2.2 端到端测+变异红证 → §2.1 null-guard 测+变异红证 → 构建 0-0 门 + 七族回归 → 交付报告 m_ia4_impl.md（仿 m_ia3 七节）。
