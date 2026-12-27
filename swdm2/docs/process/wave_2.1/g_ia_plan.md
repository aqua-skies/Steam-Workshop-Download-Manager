# G-IA 信息架构重构 · 实现计划

**任务代号**：G-IA（DEV_PLAN_2.1 §3.5 gui 域 G-IA 条目；支柱①）
**阶段**：纯计划，不写产品代码。本文档为唯一写盘产物。
**认可流**：本文档落盘 → gui-lead-v2 复核 → 报 captain 认可 → 认可后才允许进入实现。
**作者**：gui-ia-plan subagent（6a5ff50f）
**日期**：2026-10-10

## 0. 证据口径声明

本文档内容分两类，逐节标注：

- **【代码现状】**（证据等级 1，gui.md §0 口径）：直接来自当前 2.0.2 代码精读，含文件:行号，可复核。
- **【设计推断】**（证据等级 0，计划阶段推断）：IA 重构尚未编码，一切"IA 后"状态、文件落点、方法签名均为设计推断，需在实现期以代码+测试（等级 1/2）与读图（等级 3）复核确认。

引用现状基线：
- 导航服务 `src/Swdm2.App/Navigation/PageNavigationService.cs`（148 行，单栈 `_backStack=Stack<Func<PageBase>>`）
- 过场编排 `src/Swdm2.App/Navigation/PageTransitionOrchestrator.cs`（212 行，四相；`:191` SphereProfile 未接线 = 债#4）
- 壳 `src/Swdm2.App/MainWindow.xaml`（207 行，8 钮顶栏，`:132-135`「Mod 详情（示例）」= D-10 冲突点）+ `MainWindow.xaml.cs`（34 行，`Initialize<SphereHomePage>`）
- 壳 VM `src/Swdm2.App/ViewModels/MainShellViewModel.cs`（267 行，7 子 VM；`:224-239` `LoadBrowseRealAsync` = `new CommunityWorkshopBrowseSource(AppHost.HttpFactory)` @ `:232`）
- 装配 `src/Swdm2.App/Boot/AppHost.cs`（195 行，静态手工装配，无 DI）
- 页面基类 `src/Swdm2.App/Ui/Pages/PageBase.cs`（112 行，State DP + RunEnter/RunExit）
- 球体主页 `src/Swdm2.App/Ui/Pages/SphereHomePage.xaml.cs`（98 行，`OnGameTileClicked` → `StartForward(...IncomingPage=new GameSelectPage)` → 450ms → `SwapDirect`）
- 游戏选择页 `src/Swdm2.App/Views/GameSelectPage.xaml.cs`（42 行，回车/双击同入口）
- 会话原语 `src/Swdm2.Core/Domain/CurrentGameContext.cs`（30 行，C3 已交付：sealed record，全 get-only，Core 只定义契约不广播）
- 测试树 `tests/Swdm2.UiTests/Tests/`（19 目录；相关=DeadButton/GoBackDeadButtonTests、GameSelect/GameSelectPageViewModelTests、HomeSphere/SphereHomeTests、Smoke/GameSelectJourneySmokeTests、Transition/TransitionWiringTests、ZZNavigation/PageNavigationTests）

## 1. 目标与IA结构（抉择复盘）

**抉择 A**（gui.md §6.1）：单 `PageNavigationService` + GameId 参数化页。不引入嵌套 Frame。理由【代码现状】：`PageNavigationService` 已提供 `Navigate<T>(factory, keepInStack)` + `SwapDirect` + `Attach(ContentControl)`，球体→GameSelect 过场已通过"编排器 StartForward + SwapDirect 挂树"范式跑通（SphereHomePage.xaml.cs:32-72），无需新增 Frame 层。

**抉择 B**：游戏主页分区用 `ContentControl` + 分区按钮组（RadioButton 式切换），不用 TabControl。理由【设计推断】：TabControl 的 Item 模板与 PageBase 交错入场动画（PageBase.RunEnter stagger 25ms）冲突；ContentControl 沿用 PageHost 既有宿主范式（MainWindow.xaml `PageHost`），分区页仍是 PageBase 派生，动画链不断。

**抉择 C**：两级有效返回（游戏内回 GameHubPage 起始分区 → 再返回回球体）+ 球体常驻快捷键。

**层级**：
- L0 SphereHomePage（球体主页=游戏选择入口=软件"开始"；默认页 MainWindow.xaml.cs:20）
- L1 GameHubPage（新增，游戏主页；承载工坊/新闻/价格分区，ContentControl + 分区按钮组；GameId 参数化）
- 全局区：下载 / Mod 库 / 设置（顶栏常驻）
- 主路径：球体确认（1 步）→ 游戏主页（1 步）→ 分区切换（0 步）= **2 步达工坊**

**下载队列全局**：任务行带游戏名副标题；筛选默认全部【设计推断，行 VM 属 App 域，不改 core/downloads 契约】。

**结构同构 PCL2**：`PCL2_ref/Pages/PageDownload`（5 文件：Page + Comp 列表/详情/工具栏等）= 主页内分区同构范式——主页承载分区，分区内部自持列表/详情 Comp。SWDM 新增 GameHubPage 一个页面级文件，分区页各为 PageBase 派生（工坊复用现有 WorkshopBrowsePage 改参数化，新闻/价格为新增占位分区）。

## 2. 四架构契约落点

DEV_PLAN §1 四契约逐一落点（全部【设计推断】除标注外）：

### 2.1 返回栈区域语义
- **落点**：`src/Swdm2.App/Navigation/PageNavigationService.cs`
- **现状**【代码现状】：单 `_backStack`，`GoBack()` 出栈 → `PushContentDirect`，死钮修复路径②=GoBack 后 `CommandManager.InvalidateRequerySuggested()`。
- **设计**：拆为双栈 `_globalStack`（下载/库/设置/球体等区域级页）+ `_gameStack`（GameHub 起始的分区级页）。`GoBack()` 语义=游戏栈非空弹游戏栈；空则弹全局栈（=两级有效返回契约 C）。新增 `SwitchGame(AppId)`：清空 `_gameStack`（切换当前游戏=游戏区整体作废），全局栈保留。
- **向后兼容**【设计推断，关键风险消解】：无 GameId 参数的 `Navigate<T>` 调用默认入全局栈——现有 9 页导航全部签名兼容、零改动（增量策略见 §6.1）。
- **验证**：`tests/Swdm2.UiTests/Tests/ZZNavigation/PageNavigationTests.cs` 扩展：双栈弹序断言、SwitchGame 清栈断言、全局栈跨切换保留断言。UiTests 驱动门 + 构建 0-0 门（`-warnaserror`）。

### 2.2 分区缓存失效
- **落点**：分区页 VM（`WorkshopBrowsePageViewModel` 及新增新闻/价格分区 VM）+ GameHubPage 分区切换点
- **设计**【设计推断】：分区 VM 以构造或 `OnGameIdChanged` 接收 GameId；页面进入（PageBase.RunEnter 或 Loaded）时守卫：VM 持有 GameId ≠ 当前会话 GameId ⇒ 丢弃缓存并重载（PCL2 PageDownload 切实例即刷新的效应）。Core 侧 `CurrentGameContext` 不可变快照（C3 已交付），变更事件广播归 sysfeat（S1.3），gui 只订阅。
- **验证**：UiTests 断言——用过期 GameId 进入分区 ⇒ 触发重载、不渲染陈旧列表。

### 2.3 在途请求取消
- **落点**：分区 VM 的异步加载方法（`LoadAsync` 系）
- **现状**【代码现状】：搜索联想的在途取消（Interlocked token 模式）已在 GameSelectPageViewModel 付学费实现，gui.md §6.2 判"可直接映射"。
- **设计**【设计推断】：每个分区 VM 加载方法签名 `LoadAsync(AppId, CancellationToken)`；游戏切换/分区切出时 cancel 旧 token；回调写入前校验 token 与 GameId 双重守卫，过期结果不落 UI。
- **验证**：UiTests 断言——游戏 A 加载途中切到 B ⇒ A 的迟到结果不写入 B 的 UI。

### 2.4 NoSecondCurrentGame
- **落点**：全 App 域 VM/页面的 GameId 传递路径 + 守护测试
- **设计**【设计推断】：禁止 GUI 层自持第二份"当前游戏"状态。GameId 必须参数化传递（页构造 factory 闭包传入或 VM 方法参数）；统一当前游戏源=core 会话原语经 sysfeat 广播（CurrentGameContext 注释已明：广播+VM 重建+失效通知放 sysfeat）。现有 `DefaultGameService`（MainShellViewModel.cs:116 实例化，共享给 browse/sphere/settings）演进为该会话的 App 侧持有人，其他消费者一律改为只读订阅/参数接收。
- **验证**：守护断言测试（Tests/ 新增，如 `NoSecondCurrentGameGuardTests`）——扫 src/Swdm2.App：除授权单一持有人外，无其他 `*CurrentGame*`/`Current` 可变字段持有 AppId/CurrentGameContext；GameId 仅作为参数出现。编译期+grep 双保险。

## 3. 里程碑拆分

每里程碑=独立验收判据 + 验证方式（UiTests 驱动门 + 构建 0-0 门）。全部【设计推断】（实现期以等级 1/2/3 证据复核）。

### M-IA1 · 壳/导航骨架（双栈+GameId 参数化导航）
- 内容：`PageNavigationService` 双栈化（§2.1）；`Navigate` 重载带 GameId 参数（factory 闭包传递，不开新页基类）；`SwitchGame(AppId)`；现有 9 页调用点零改动。
- 验收：ZZNavigation 双栈弹序/清栈/保留三组断言绿；现有 PageNavigationTests + GoBackDeadButtonTests 全绿（死钮修复三路径不回归：InvalidateRequery 三处保留）；构建 0 警告 0 错误（`-warnaserror`，swdm2/build.txt 留证）。
- 增量安全：纯服务层，UI 零变。

### M-IA2 · GameSelectPage + SphereHomePage（L0 选择入口接线）
- 内容：球体贴面聚焦=预览态、确认=进入游戏主页（不加预览页）；`SphereHomePage.OnGameTileClicked` 的 `IncomingPage` 由 `new GameSelectPage` 改为 GameHubPage 工厂（复用 StartForward+SwapDirect 范式，过场参数 110/30ms 经验值待重标定——经验复验纪律，联动 R7/R8/R9）；GameSelect 确认流（回车/双击同入口）确认目标改为"进入 GameHubPage"（现状【代码现状】=确认后 `NavigateToModDetail`，MainShellViewModel `_gameSelect=navigateToDetail` callback）；空态引导（无游戏时引导选择/添加游戏）。
- 验收：HomeSphere/SphereHomeTests + GameSelect/GameSelectPageViewModelTests 更新后绿；Smoke/GameSelectJourneySmokeTests 更新新链；球体→主页过场截图读图复核（等级 3）+ 几何量化断言（等级 5）。
- 依赖：GameHubPage 骨架同里程碑落地（确认无落点则球体接线无处可去）。

### M-IA3 · 分区页 GameId 参数化
- 内容：GameHubPage 主体（ContentControl + 分区按钮组，抉择 B）；WorkshopBrowsePage 由 DefaultGameService 隐式读取改为 GameId 显式参数化（落点：构造 factory 与 VM Load 入口）；新闻/价格分区页占位（分区按钮组先挂占位，真内容属 G-新闻/G-价格任务）；分区缓存失效守卫（§2.2）。
- 验收：Browse 目录现有测试更新后绿（含 R4 SortCombo 后续工作不在此里程碑）；分区切换 0 步达工坊（读图+物理输入复核，等级 3/4）；Construction 校验：无 GameId 的分区页构造被拒（编译期/运行期断言）。
- 跨域对账：MainShellViewModel.cs:232 `new CommunityWorkshopBrowseSource(AppHost.HttpFactory)` —— SN-13 必填化收口后该 ctor 调用有 CS7036 风险，本里程碑触及该行须先看 SN-13 前提链（见 §5）。

### M-IA4 · 契约落地收口（返回栈区域语义/缓存失效/在途取消）
- 内容：§2.1/§2.2/§2.3 全部行为级测试落地（ZZNavigation 扩展 + 分区 VM 守卫测试 + 在途取消测试）；NoSecondCurrentGame 守护测试（§2.4）。
- 验收：四契约各至少一条失败-前/通过-后证据（红绿）；构建 0-0；全套旧测试不回归。

### M-IA5 · 全局区收敛 + 收尾
- 内容：下载队列任务行带游戏名副标题（App 域行 VM，筛选默认全部）；D-10「Mod 详情（示例）」常驻导航条处置（与 R16/D-10 同步收口，方案=移除或降级为非常驻次级入口——实现期定）；顶栏重组（全局区=下载/库/设置常驻；球体常驻快捷键=抉择 C 后半）；死钮全量 sweep（DeadButton 目录 + 按键有效性纪律：每个按键每个页面真实有效，真实鼠标/键盘实测，等级 4）。
- 验收：qa e2e 新主旅程串联草稿（§6.4）跑通；DeadButton/Sweep 全绿；R16/D-10 冲突消解证据。

## 4. R1-R16 接口表

v0.7 终判（gui.md §4）→ IA 影响。标注"IA 前/IA 后"状态变化。【代码现状】为现状判定，【设计推断】为 IA 后预测。

| R | v0.7 | IA 前 | IA 后 | 变化性质 |
|---|------|-------|-------|---------|
| R1 首绑引导 e2e | 部分 | 进→下载 mod→输入游戏名→确认→详情 | 确认目标改 GameHubPage（工坊分区） | **判定口径改变**（R1 链路重定向，M-IA2） |
| R2 ModListItem | 部分（零宿主） | ModListItem 待宿主 | 宿主仍在工坊分区页内（不变） | 继承（与 IA 正交） |
| R3 主题 | 已实现 | — | 不受影响 | 继承 |
| R4 SortCombo 空壳 | 部分（WorkshopBrowsePage.xaml:81-83 无项） | 用户无法切排序 | 分区化后口径不变 | 继承（G-IA 不修，独立 G-R04） |
| R5 快捷切游戏 | 部分 | 工坊页内切游戏→GameSelectPage | 新"回球体"链 + 全局栈语义 | **判定口径改变**（M-IA4 后复核） |
| R6 圆角 | 已实现 | — | 不受影响 | 继承 |
| R7/R8/R9 过场 | 部分 | PCL2 式过场验收 | 球体→主页过场复用 110/30ms（StartForward+SwapDirect），参数待重标定 | **联动**（经验复验纪律，DEV_PLAN §9 裁决=PCL2 式过场验收口径） |
| R10 按键映射 | 已实现 | — | 顶栏重组后需复审按键契约 | 待 M-IA5 复审 |
| R11 贴图 | 已实现 | — | 贴面聚焦=预览态语义（不加预览页） | **判定口径改变**（预览态=聚焦而非独立页） |
| R12 默认游戏卡 | 部分（六处 §2.9 偏差） | 球体内默认游戏卡 | 卡片"下载 mod"入口 → GameHubPage 工坊分区 | **联动**（R12/R15/R14 三条同向收口） |
| R13 圆角令牌 | 部分 | — | 不受影响（债#3 另立） | 继承 |
| R14 球体交互 | 部分 | 点击/悬停跳"该游戏 mod 选择页" | 跳转目标=GameHubPage | **判定口径改变** |
| R15 球后移虚化 | 未实现 | SphereProfile 未接线（PageTransitionOrchestrator.cs:191） | L0→L1 过场必须接线（债#4 同源） | **IA 驱动新增**（M-IA2 接线需求） |
| R16 D-10 示例入口 | 部分 | 常驻导航条冲突（visual_system_2.0.md:394） | 顶栏重组同步消解 | **IA 驱动收口**（M-IA5） |

## 5. 跨域对账点表（只列对账，不提改动）

| 对账点 | 位置/契约 | 触点 | 时点 |
|--------|----------|------|------|
| sysfeat VM 状态 | `MainShellViewModel.cs:232` `new CommunityWorkshopBrowseSource(AppHost.HttpFactory)` | M-IA3 触及该行时须核 SN-13 前提链（必填化 ctor 收口 CS7036）| M-IA3 |
| sysfeat S3.2 契约 | `INewsSource=Result<IReadOnlyList<NewsItem>,NewsError>` | 新闻分区 VM 消费签名对齐，别撞 | M-IA3 新闻占位 |
| core 会话原语 | `CurrentGameContext`（C3 已交付，不可变快照） | gui 只读订阅，广播归 sysfeat | M-IA1 起全程 |
| core AppId 守卫 | AppId ctor `value>0`（C5-1 已交付） | GameId 参数化传递的类型基座 | M-IA1 起 |
| sysfeat S1.1/S1.3 | VM 状态机 + 分区 VM 族（DEV_PLAN §6 DAG 边 G-IA→S1.1/S1.3） | 分区 VM 族形态对账 | M-IA3 |
| sysfeat S1.2 | 确认即 Bind（首绑引导） | R1 新链 GameSelect 确认点对账 | M-IA2 |
| downloads 域 | 下载队列全局性 + 任务行游戏名副标题 | 行 VM 属 App 域，不改 core/downloads 契约 | M-IA5 |
| gui 并行 M5 | gui-m5-complete(4dd27e88) 写 Ui/Controls 缓动类 + tests/Animation | PageTransitionOrchestrator 引用 Controls 命名空间——M5 若动命名空间需对账（低风险） | 全程 |

## 6. 风险与增量策略

### 6.1 增量交付（不破坏现有 9 页导航）
- M-IA1 纯服务层无 UI 改动；双栈对旧调用默认全局栈=行为不变。
- 死钮修复三路径（PageNavigationService 的 InvalidateRequerySuggested 三处）为回归红线：①enterTimer 末、②GoBack 后、③SwapDirect 路径；GoBackDeadButtonTests 为门。
- M-IA2 起每里程碑独立构建 0-0 门 + 相关 UiTests 子集绿，不攒大合并。

### 6.2 风险清单
- **休眠斩杀**：本机今日两次大规模会话斩杀（13:2x DSH 重启 + 15:07-20:20 休眠 5h）。对策=本文档分节增量落盘 + 继任者路径=读本文件续写（任务书指定路径）。
- **构建锁 XD5**：写盘前查 `swdm2/build_*.txt` 近 2 分钟时间戳，在飞则冻结。App 域不进 Core/Steam 构建闭包（白板 21:50 更新），可与 DL/蒸汽链并行，仍守全局串行锁纪律。
- **PS 重定向乱码**：PS `>` 写 UTF-16；用 cmd /c 或 pwsh 原生捕获读文件。
- **参数照搬风险**：110/30ms 过场为经验值，须实测重标定（经验复验纪律，DEV_PLAN §9 R7-R9=PCL2 式过场验收口径）。

## 7. qa 依赖声明（供 qa 重写 e2e 排期）

**结构性失效 e2e 路径**（【代码现状】现状链 → 【设计推断】断点）：
1. 球体→GameSelect→确认→**NavigateToModDetail** 链（SphereHomePage OnGameTileClicked → GameSelectPage 确认 → MainShellViewModel `_gameSelect=navigateToDetail`）：M-IA2 确认目标改 GameHubPage ⇒ 全链断。
2. 球体贴图点击的直接IncomingPage=GameSelectPage（SphereHomePage.xaml.cs `OnGameTileClicked`）：改 GameHubPage 工厂。
3. 工坊页入口（顶栏 BrowseButton 直达 WorkshopBrowsePage）：改经 GameHubPage 分区。
4. SwitchGame 命令链（MainShellViewModel `_browse` 构造 `switchGame→Navigate<GameSelectPage>`）：R5 链重定向。

**新主旅程草图**【设计推断】：
```
启动 → SphereHomePage(L0 球体)
  ├─ 贴图聚焦(预览态) → 确认(1步) → GameHubPage(L1 游戏主页, GameId 参数化)
  │     ├─ 分区切换(0步) → 工坊分区(WorkshopBrowsePage, GameId 参数化) → 条目 → 详情 → 入队
  │     ├─ 新闻分区(占位→G-新闻)
  │     └─ 价格分区(占位→G-价格)
  └─ 空态 → 选择/添加游戏
全局区(常驻): 下载队列(任务行带游戏名副标题, 筛选默认全部) / Mod 库 / 设置
返回: 游戏内返回 → GameHubPage 起始分区 → 再返回 → 球体; 球体常驻快捷键
```
主路径=选游戏 1 步→主页 1 步→分区 0 步=**2 步达工坊**。

Q-IA 红灯（DEV_PLAN §3.7）：IA 完成前 e2e 停手；本计划 M-IA2 起每里程碑输出可复测节点供 qa 分段接入。

---

## 附：实现期开工前置条件（captain 认可后）
1. M-IA1 开工令 + gui-m5-complete 作用域无冲突确认。
2. SN-13 前提链快照（若 M-IA3 前已收口）。
3. sysfeat S1.2/S1.3 排期对齐确认（DEV_PLAN §6 DAG 边）。
