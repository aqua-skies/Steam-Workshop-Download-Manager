# M-IA5 设计单 · 全局区收敛 + 收尾

**任务代号**：M-IA5（G-IA 信息架构重构里程碑 5；g_ia_plan §3）
**队长开工令**：team-message-89048120（2026-10-11 21:03，用户裁定=发布路径第一线）
**阶段**：纯计划，不写产品代码。本文档为唯一写盘产物。
**认可流**：本文档落盘 → captain 批准 → 任命 dev-ia5（唯一实现 owner）→ 实现期。
**作者**：gui-lead-v3
**日期**：2026-10-11 21:25

## 0. 证据口径声明

- **【代码现状】**（等级 1）：直接实读当前代码，含文件:行号，可复核。本轮实读清单：`MainWindow.xaml`(207 行）、`MainWindow.xaml.cs`(34 行）、`PageBase.cs`(112 行）、`DownloadsPageViewModel.cs`(229 行）、`DownloadTaskRowViewModel.cs`(200 行）、`MainShellViewModel.cs`(308 行）、`GameHubPage.xaml.cs`(119 行）、`g_ia_plan.md`(175 行）。
- **【设计推断】**（等级 0）：IA 后状态、新签名、红绿断点均为设计，实现期以代码+测试（等级 1/2）与 GUI 几何量化/用户端读图（等级 5/4）复核确认。
- 引用基线（M-IA4 终验后）：构建 0-0；Ui 七族 102/0（ZZ 11/DeadButton 5/HomeSphere 16/GameSelect 8/Smoke 8/Transition 5/Browse 49）；core 124/0、Steam 360/0、Downloads 131/0。HEAD=925d0d9，约 66 文件未 commit（commit 归 captain 统一窗口，本里程碑不 commit)。

## 1. 五项目标

### 1.1 下载队列任务行游戏名副标题

- **目标**【设计推断行=队长令，口径 g_ia_plan §1 line 42】：下载队列每个任务行显示其游戏名副标题；类别筛选默认全部。
- **涉及文件**【代码现状锚点】：
  - `src/Swdm2.App/ViewModels/DownloadTaskRowViewModel.cs`（行 VM 属 App 域；现状只有 `AppId` get-only @:35，`FileName` @:33——**无游戏名字段**）
  - `src/Swdm2.App/Views/DownloadsPage.xaml`（行模板，需加副标题 TextBlock）
  - `src/Swdm2.App/ViewModels/DownloadsPageViewModel.cs`（`RebuildCategories` @:113-131 已用 `GameAliasTable.KnownGames` 解析游戏名 fallback `$"AppId {id}"` @:119-120——同一数据源复用，行内解析与类别树同源=不造第二名）
  - `GameAliasTable`（App 域静态别名表=现有数据源，不改 core/downloads 契约）
- **API 契约**【设计推断】：
  - 行 VM 加只读属性 `string GameNameText { get; }`：ctor 解析 `GameAliasTable.KnownGames.FirstOrDefault(g => g.Id == task.AppId)?.Name ?? $"AppId {task.AppId.Value}"`（fallback 与 `RebuildCategories` @:120 同口径）。
  - `DownloadTask`（core/downloads 契约）零改动——游戏名纯 App 域展示派生量。
  - XAML 行模板加 `TextBlock AutomationProperties.AutomationId="Downloads_TaskList_Item_GameName"`（断言锚点，t3 §3.2 保留表风格）。
- **验收判据**：
  1. 注册行后 `GameNameText` = 已知别名或 `AppId {id}` fallback（覆盖：已知游戏/AppId 兜底两例）；
  2. 默认筛选=全部：`SelectedCategory == null` ⇒ `FilteredRows` 序列与 `Rows` 全量相等（现状 `ApplyFilter` @:101-110 category null 即全量【代码现状】，加行为级断言锁死）；
  3. 副标题与类别树节点文本**同源**（同一 `GameAliasTable` 解析行与节点，文本一致断言）。
- **验证方式**：UiTests 新 `Tests/Downloads/DownloadRowSubtitleTests`（WpfFact，driver 反射跑）：三断言各一测；几何量化（行模板两行文本不溢出/不重叠=ActualHeight/DesiredSize 断言或读图，读图失效转日间门用户端复测）；变异红截证后立即还原零残留。
- **变异红点**（实现期截红后逐字还原）：
  - 去别名解析（GameNameText 恒返常量）→ 断言 1 红；
  - 去 fallback 分支 → AppId 未知游戏断言 1 红；
  - 默认筛选改非空种子 → 断言 2 红。

### 1.2 D-10「Mod 详情（示例）」常驻导航条处置

- **目标**【队长令+g_ia_plan §3 line 97】：常驻导航条的示例入口消解（与 R16 同步收口；方案=移除或降级为非常驻次级入口——实现期定）。
- **涉及文件**【代码现状锚点】：
  - `src/Swdm2.App/MainWindow.xaml` @:132-135（`MainShell_Nav_ModDetailButton` Content="Mod 详情（示例）" Command=`NavigateModDetailCommand`=D-10 冲突点）
  - `src/Swdm2.App/ViewModels/MainShellViewModel.cs`（`NavigateModDetailCommand` @:71 声明、@:157-159 实现 `Navigate<ModDetailPage>` 无参数=示例直达）
  - 真实详情入口【代码现状】：`NavigateToModDetail(PublishedFileId id)` @:297-302（Browse 条目点击→真实物品 id 加载）+ `NavigateToModDetail()` @:288-290（旅程 2 兜底）
- **API 契约**【设计推断，两方案】：**推荐方案 A**（精简原则=yonghu 纪律"非必要不添加"）：顶栏移除 ModDetailButton；`NavigateModDetailCommand` 一并删（常驻入口消解=命令消解；`NavigateToModDetail` 方法保留=详情页仍由 Browse 条目/旅程链到达）。方案 B（降级）：收进次级菜单/工具栏溢出区，非常驻。两方案共 contractual 后果：契约 id `MainShell_Nav_ModDetailButton` 从保留表移除→R10 按键映射复审+死钮 sweep 重覆盖。
- **验收判据**：
  1. 顶栏按钮集=零示例入口（枚举无 "Mod 详情（示例）"，方案 A/B 同判）；
  2. 详情页仍可达：Browse 条目点击 → ModDetail 加载真实 id（`NavigateToModDetail(PublishedFileId)` 链不断）；
  3. R16/D-10 冲突消解证据=常驻条零冲突钮+详情链存活。
- **验证方式**：UiTests 顶栏按钮集枚举测（见 1.3 顶栏断言共用）+ 详情可达性复测（Browse 条目→ModDetail 断言）；变异红=去 `NavigateToModDetail(PublishedFileId)` 的 TryLoadAsync 调用→红。
- **变异红点**：方案 A 落地后，重挂一个空壳 ModDetailButton 无 Command → 死钮 sweep 红（1.4 覆盖）。

### 1.3 顶栏重组（全局区常驻）

- **目标**【g_ia_plan §3 line 97 + §1 层级 line 39】：全局区=下载 / Mod 库 / 设置常驻；球体常驻快捷键（抉择 C 后半="主页"钮=球体主页）；主路径 2 步达工坊不变（Browse 经游戏主页分区，GameSelect=球体内选择）。
- **涉及文件**【代码现状锚点】：
  - `src/Swdm2.App/MainWindow.xaml` @:105-140（顶栏 StackPanel 8 钮=Back/Home/Downloads/Browse/GameSelect/Library/ModDetail/Settings）
  - `src/Swdm2.App/MainWindow.xaml.cs` @:25-28（默认页=`SphereHomePage`，D5.15 用户亲定）
  - `src/Swdm2.App/ViewModels/MainShellViewModel.cs` @:71-79（8 个 Navigate*/GoBack 命令声明）
  - `src/Swdm2.App/Navigation/PageNavigationService.cs`（Browse/GameSelect 顶栏导航的全局栈语义不变【代码现状 M-IA1】：无 GameId 重载入全局栈）
- **API 契约**【设计推断，逐钮处置表】：
  | 顶栏钮 | 处置 | 依据 |
  |---|---|---|
  | Back ‹ 返回 | 常驻 | GoBackDeadButton 契约 |
  | 主页 | 常驻=球体快捷键 | 抉择 C 后半 |
  | ⬇ 下载 | 常驻 | 全局区 |
  | Mod 库 | 常驻 | 全局区 |
  | 设置 | 常驻 | 全局区 |
  | 浏览工坊 | **移除常驻** | Browse 经 GameHubPage 工坊分区（主路径 2 步）【推断，队长批后定】 |
  | 选择游戏 | **移除常驻**（球体贴图/默认游戏卡/设置页=选择入口） | 抉择 A 球体=选择入口 |
  | Mod 详情（示例） | 移除 | D-10 §1.2 |
  - 契约 id 集变化：`MainShell_Nav_BrowseButton`/`_GameSelectButton`/`_ModDetailButton` 从顶栏保留表移除（R10 按键映射复审同步）；保留页内入口的 AutomationId 不变。
  - Browse 顶栏移除后，`NavigateBrowseCommand`（MainShellViewModel.cs:165-167）保留命令但顶栏无钮？或删命令改走 GameHub 分区？**设计推断=删顶栏钮+留命令是死命令（无 UI 纽带=违反按键有效性纪律）**→ 一并删 `NavigateBrowseCommand`，Browse 唯一入口=GameHubPage 分区 + ModDetail 回链。`NavigateGameSelectCommand` 同理删（GameSelect 入口=球体贴图/默认卡/设置页）。最终顶栏 5 钮（Back/主页/下载/库/设置），命令集同步 5+GoBack。
- **验收判据**：
  1. 顶栏按钮 AutomationId 枚举=精确集合 `{MainShell_Nav_BackButton, _HomeButton, _DownloadsButton, _LibraryButton, _SettingsButton}`（WpfFact 反射 MainWindow 实例或 XAML 树断言）；
  2. 常驻五钮各有效：单击导航目标正确（Navigation/goBack 断言）= 死钮 sweep 覆盖；
  3. R10 按键映射复审清单产出（每钮契约+去留裁决表落交付报告）。
- **验证方式**：UiTests 顶栏枚举测+五钮导航断言（driver）；GUI 外观=几何量化（顶栏钮间距/中文不截断）+用户端复测（读图失效→日间门）。
- **变异红点**：顶栏增/删任一钮→枚举集断言红；任一钮去 Command→死钮 sweep 红。

### 1.4 死钮全量 sweep

- **目标**【队长令+g_ia_plan §3 line 97】：DeadButton 口径从现状 5 测（sysfeat A3 `GoBackDeadButtonTests`/`ResumeDeadButtonTests`/`RequeryDeadButtonTests` 三文件）扩展到**全页面全按钮有效性**。
- **涉及文件**【代码现状锚点】：
  - `tests/Swdm2.UiTests/Tests/DeadButton/`（三现有文件）
  - 被扫页面按钮集【代码现状清单】：顶栏 5 钮（1.3 后）；球体磁贴/开始/下载钮（SphereHomePage）；GameHub 分区三钮+GameId 区域；Browse 条目钮/排序/搜索；Downloads 工具栏四命令+类别树；ModDetail 下载/返回；Library 更新检查；Settings 代理/绑定；状态栏刷新/配代理（MainWindow.xaml:193-203)。
- **API 契约**【设计推断】：每个 UI 按钮必须有 `Command` 绑定 + CanExecute 状态机驱动 + 单击真实效果（命令执行断言 one of：导航发生/VM 状态变化/对话框开启）；无 Command 的装饰性按钮禁止（非必要不添加）。
- **验收判据**：
  1. sweep 测试全绿（每钮一条断言；考虑 driver 分批跑防挂起）；
  2. 无效/死钮清单=空（交付报告落扫描结果清单）；
  3. **真实鼠标/键盘实测等级 4**（用户端=yonghu 纪律）样本=夜间可列清单+几何量化兜底，用户在场转用户端验证，不强求今夜（队长令口径）。
- **验证方式**：UiTests 新 `Tests/DeadButton/DeadButtonSweepTests`（或 Sweep 目录分文件），driver 反射分批跑；外观/悬停类项入日间门。
- **变异红点**：任一被覆盖钮去 Command/去 CanExecute→对应 sweep 测红。

### 1.5 RunExit 级取消并入

- **目标**【队长令新增项=M-IA4 隔出范围】：切页与分区切出时，在途请求统一级取消（M-IA4 §2.3 只做了 VM 入口级 CTS；RunExit 级=分区切出/页切时旧 VM 的在途加载被取消，迟到结果不落已切走的 UI）。
- **涉及文件**【代码现状锚点】：
  - `src/Swdm2.App/Ui/Pages/PageBase.cs` @:70-88（`RunExit` 现状=纯退出动画；切页时序由 PageNavigationService 驱动=StopPreviousAnimations→RunExit→+110ms 替换 @:11-13 注释）
  - `src/Swdm2.App/ViewModels/WorkshopBrowsePageViewModel.cs`（M-IA4 §2.3 CTS 基础设施已落地：`_loadCts` / `LoadFromSourceAsync` 双守卫 token.IsCancellationRequested||_sectionGameId!=appId / finally 仅当前 token 持有者置 IsLoading=false）
  - `src/Swdm2.App/Ui/Pages/GameHubPage.xaml.cs` @:77-92（`ShowSection`——**ContentControl 内容替换不经 PageBase.RunExit**，分区切出必须显式触发）
- **API 契约**【设计推断】：
  - App 域新接口 `IInFlightCancellation { void CancelInFlight(); }`（落 `Ui/Pages/PageBase.cs` 同文件或 `ViewModels` 命名空间，实现期定——倾向 PageBase.cs 同文件，PageBase 直接可见）。
  - `PageBase.RunExit()` 末尾增取消调用：`if (DataContext is IInFlightCancellation vm) vm.CancelInFlight();`（页切路径=PageNavigationService 已调 RunExit，自动覆盖）。
  - `GameHubPage.ShowSection` 替换分区前对旧分区页显式调同入口（统一经 PageBase 公共方法 `CancelInFlight()` 或直接接口判定——实现期定）：`oldSection?.CancelInFlight()`（分区切出路径）。
  - `WorkshopBrowsePageViewModel.CancelInFlight()` 实现=`_loadCts?.Cancel()`（幂等，复用 M-IA4 CTS；同游戏在途幂等 return 不破坏——token 取消后旧 load 的双守卫直接丢弃）。
  - 契约不变量：取消后迟到结果不写 UI（M-IA4 §2.3 双守卫延伸=RunExit 级同一守卫族）。
- **验收判据**：
  1. 页切路径红绿：Browse 在途加载中切页（PageNavigationService.GoBack/Navigate)→延迟源完成→旧页 VM 无写入（PageItems 不变+IsLoading 复位）；
  2. 分区切出路径红绿：工坊在途→切新闻分区→延迟源完成→Browse VM 无写入；
  3. 行为级红先于实现：未接 RunExit 钩子前两路径红（迟到结果写入陈旧 UI/IsLoading 卡死），接后绿。
- **验证方式**：UiTests 新 `Tests/Browse/RunExitCancellationTests`（DeferredSource 范式=M-IA4 InFlightCancellationTests 私有源，TaskCompletionSource 控制完成+ct.Register）；driver 反射跑（注意 STA 无 Dispatcher 帧=SwapDirect 同步路径范式 M-IA4 教训）。
- **变异红点**：去 RunExit 接口调用→页切红；去 ShowSection 显式调用→分区切出红；去 VM CancelInFlight 主体→两路径红。

## 2. 任务拆分（dev-ia5 建议，队长批后生效）

| T | 内容 | 红绿锚点 | 验收 |
|---|---|---|---|
| T1 | 1.1 任务行副标题（行 VM+XAML+三断言测+几何量化） | 行 VM 变异红（常量/fallback）| 3/0+几何 |
| T2 | 1.2 D-10 方案 A/B 落地（随 1.3 一体，合并构建） | 死钮 sweep 红覆盖 | 常驻条零示例 |
| T3 | 1.3 顶栏重组（5 钮+命令集同步+枚举测+五钮断言） | 枚举集变异红 | 枚举 5 钮全绿+R10 表 |
| T4 | 1.4 死钮 sweep 全量（分批跑+无效清单） | 逐钮去 Command 红 | 全绿+清单空 |
| T5 | 1.5 RunExit 级取消（接口+RunExit 钩子+ShowSection+VM 实现+两路径红绿） | 双路径红→绿 | 2 路径各 ≥1 失败前/通过后 |
| T6 | driver 重建+七族回归 102/0（90 或新族含 IA5 新测分批）+Construction 7/7 | 0-0 | 零回归 |
| T7 | 清 bin+obj 全量构建 0-0×2 + 变异零残留 grep | - | 0-0×2 |
| T8 | 报告 `m_ia5_impl.md`（七节，§1 归属表+审核签名行）+状态文件全档+日间门清单（R14/R15 等遗留对接） | - | 队长抽查一致性 |

溯源通道=`swdm2/m_ia5_dev_status.md`（每任务行：T号|时间戳|证据名|pass/fail|卡点，同 M-IA4 范式）。

## 3. 验收门（照 M-IA4 量级）

1. 设计单队长批准（本文件）→ 任 dev-ia5（唯一实现 owner，两级 leader 制规则原文写入 spawn 提示词，禁再 spawn 需先报批准）；
2. 五项各 ≥1 条"失败-前/通过-后"红绿证据（行为级红先于实现，变异红截真后立即还原零残留）；
3. 构建 0-0×2（清 bin+obj 全量 `-warnaserror -p:NuGetAudit=false -nowarn:NU1900`);
4. driver 重建刷 UiTests.dll 副本后七族回归 102/0 零回归（族内串跑挂起→分批跑，状态行登记每批加总）+Construction 7/7;core 124/0、Steam 360/0、Downloads 131/0 不得回归（非本域门，抽查口径）；
5. gui e2e 新主旅程串联草稿（g_ia_plan §7)跑通+DeadButton/Sweep 全绿+R16/D-10 冲突消解证据（§1.2 判据 3）；
6. GUI 外观项=几何量化+用户端复测兜底（读图引擎本机失效，ERR_DLOPEN+modlens key invalid）；悬停/外观项入日间门清单（用户今晚在场可转用户端，不强求今夜）；
7. 测试断言-vs-契约 30 秒自审（M-IA4 三处教训入库 rule)；白名单不许私扩；
8. 代码不 commit（归 captain 统一窗口，当前约 66 文件待提交）；
9. qa Q-IA 红灯=M-IA5 收口后解除（IA 完成前 e2e 停手）。

## 4. 跨域对账点（只列对账）

| 对账点 | 契约 | 时点 |
|---|---|---|
| downloads 域 | 行 VM 属 App 域，不改 core/downloads 契约（§1.1 明示）；任务行副标题=App 域展示派生量 | T1 |
| sysfeat S1.3 | §2.2 广播侧（CurrentGameContext 变更事件）归 sysfeat 未实现，记账不动（M-IA4 遗留口径） | 全程 |
| gui M5 | PageTransitionOrchestrator 引 Ui/Controls 命名空间——本里程碑 PageBase 改动同程序集无跨域风险 | T5 |
| R10 | 顶栏重组后按键契约复审（§1.3 判据 3） | T3 |
| R12/R14/R16 | 顶栏消解 Browse/GameSelect/ModDetail 钮与 R12 默认卡指向、R14 球体交互、R16 D-10 同向收口 | T2/T3 |

## 5. 风险与增量策略

- **休眠斩杀**（g_ia_plan §6.2，今日已两次）：本文件分节落盘已成立（单文件 5 节）；继任者=读 g_ia_plan+m_ia4_impl.md+本文件续写。
- **构建锁 XD5**：写盘/构建前查 `swdm2/build_*.txt` 近 2 分钟时间戳+cmdline 不含 nodeReuse 的 dotnet 进程（nodeReuse 常驻节点假阳性教训）；App 域不进 Core/Steam 构建闭包，仍守全局串行锁。
- **STA 无 Dispatcher 帧**（driver 教训）：NavigateCore enterTimer 不 tick=_navigating 锁死，双栈/切页测用 SwapDirect 同步路径；T5 页切测同理避免 DispatcherTimer 依赖。
- **族内串跑挂起**：DeadButton sweep 全量=按钮集分批跑（M-IA4 Browse 49/10 批教训）。
- **GUI 外观夜间不可读图**：几何量化+用户端复测兜底；外观项全部入日间门清单，不强求今夜。
- **增量安全**：§1.1 纯行 VM+模板（下载页内）；§1.2/1.3 顶栏（导航层）；§1.4 纯测试；§1.5 PageBase+一个 VM+GameHub 分区切换点。无 core/downloads/steam 域改动，构建闭包=App+UiTests+Driver 三件。
