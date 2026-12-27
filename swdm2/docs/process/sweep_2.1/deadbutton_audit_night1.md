# 死钮两族逻辑层断言审计 · 夜间轮 1

- **域**：qa（按键有效性 FlaUI 族，夜间审计组）
- **leader**：qa-lead-v2
- **日期**：2026-10-11 02:35–03:00（夜间只读轮）
- **纪律**：全程只读，零产品代码、零构建、零测试运行。所有行号均为本次实读（read 工具/findstr）真实行号，无一处猜测。
- **交付物**：本文件 + 回复内路径摘要

## 0. 审计对象与基线

| # | 文件 | 行数 | 实读状态 |
|---|---|---|---|
| A | `src/Swdm2.App/ViewModels/DownloadTaskRowViewModel.cs` | 202 | 全文 |
| B | `tests/Swdm2.UiTests/Tests/DeadButton/GoBackDeadButtonTests.cs` | 75 | 全文 |
| C | `src/Swdm2.App/ViewModels/WorkshopBrowsePageViewModel.cs` | 436 | 全文 |
| D | `src/Swdm2.App/ViewModels/ViewModelBase.cs` | 26 | 全文 |
| E | `src/Swdm2.App/ViewModels/RelayCommand.cs` | 33 | 全文 |
| F | `src/Swdm2.Downloads/Queue/DownloadScheduler.cs` | — | findstr 定位 L12/L78 |
| G | `src/Swdm2.App/ViewModels/ModDetailPageViewModel.cs` | 443 | Reload 相关 L180–229 |
| H | `src/Swdm2.App/Views/DownloadsPage.xaml` | 67 | 行模板 L20–67 |
| I | `src/Swdm2.App/Ui/Pages/WorkshopBrowsePage.xaml` | 223 | 筛选/分页/条目模板区 |

基线引用：qa 域接手报告 `docs/process/takeover_2.1/qa.md`、DEV_PLAN_2.1（`docs/plan_2.1/DEV_PLAN_2.1.md` L85 S6、L202 Q-死钮族）、sysfeat_wave1_A 证据。

**两处引用误差更正（先声明，后文按更正口径写）**：

1. 任务书"qa.md §5.2 判定"实为 **§5.1**（qa.md L92–93）；§5.2 是价格模块测试策略。两族死钮判定原文在 §5.1「已知死钮风险族增测」条目。
2. qa.md L92 原文"状态机迁移 Pending→Downloading"，按状态机语义应为 **Paused→Downloading**——Resume 的 CanExecute 谓词（A:L85）仅 Paused 可用，Pending 行根本看不到可点的 Resume。

## 1. Resume 活死钮根因确认（判定成立）

### 1.1 根因实锤

`DownloadTaskRowViewModel.cs`（文件 A）：

```csharp
// A:L107  Pause —— 接了下游 provider
PauseCommand = new RelayCommand(() => FireAndForget(() => provider.PauseAsync(Id)), () => CanPause);
// A:L111  Resume —— 唯一不接下游的命令
ResumeCommand = new RelayCommand(OnResume, () => CanResume);
// A:L112  Retry —— 接了下游 scheduler
RetryCommand = new RelayCommand(() => FireAndForget(async () => await scheduler.RetryAsync(Id)), () => CanRetry);
// A:L113  Cancel —— 接了下游 provider
CancelCommand = new RelayCommand(() => FireAndForget(() => provider.CancelAsync(Id)), () => CanCancel);
```

```csharp
// A:L116-117  OnResume —— 全部命令体
private void OnResume()
    => StateText = "已暂停：恢复功能待下游接入（scheduler ResumeAsync，D3.6/D4）";
```

**下游方法确认存在**（文件 F，findstr 实证）：

- `DownloadScheduler.cs:78`：`public async ValueTask<bool> ResumeAsync(DownloadTaskId id, CancellationToken ct = default)`
- `DownloadScheduler.cs:12`（类注释）："暂停语义=D3.5 provider 职责（杀进程/挂起），本调度器只保证转移表入口（Paused→Downloading 由 ResumeAsync 触发再执行）"。
- 既有测试佐证：`tests/Swdm2.Downloads.Tests/Queue/DownloadStateMachineTests.cs:310`（`Assert.True(await scheduler.ResumeAsync(entry.Task.Id))`）与 `:331`（Queued 不可 resume=断言 false）。

**结论**：qa.md §5.1 判定**成立**。Resume 是四个行级命令中唯一 execute 体不接下游的（Pause/Retry/Cancel 全接通）；下游 `ResumeAsync` 已在 Downloads 域实现并有自己的状态机测试，缺口纯粹在 VM 接线层（A:L116-117）。代码注释自称"如实降级提示""t28 真旅程前下游补齐即点亮"——但下游其实已在，提示文本所述"待下游接入"与事实不符，属于**声明 vs 实现矛盾**（与 9df149e 同类病灶）。

### 1.2 死钮性质：与 t62 GoBack 相反方向

| 族 | 症状 | 机制 |
|---|---|---|
| t62 GoBack（已修） | 该亮不亮（停初始禁用） | CanExecute 值变了但 UI 不刷新 |
| **Resume 活死钮** | **亮着但点了没用**（enabled 无真实效果） | CanExecute 正常（A:L85），execute 体只改一个显示字符串 |

**假反馈二次核验（为什么"断言 StateText 变化"会假绿）**：

- `StateText` 的 setter（A:L41）走 `SetProperty` → `RaisePropertyChanged`（D:L20）——UI 文字**确实会变**。任何"点击后 StateText 发生变化"的断言都会通过，但状态机纹丝未动。
- `_state`（A:L22，私有）在 OnResume 中**不被赋值** → `CanResume`（A:L85）保持 true → **Resume 按钮不熄灭、可重复点击**；CanPause/CanRetry/CanCancel 全部不变。
- 提示文本生命周期漏洞：OnResume 写入的提示文本，只有等下一个 `ProgressSnapshot.State != null` 的快照（A:L123-128）才会被 `MapState` 覆盖；若后续快照 `State==null 且 Message 空白`（A:L129 条件不满足），**提示文本会无限残留**。

### 1.3 下载行状态机全梳理（A + F）

**七态映射**（A:L147-158 `MapState`）：Pending→待定 / Queued→排队中 / Preparing→准备中 / Downloading→下载中 / Paused→已暂停 / Cancelled→已取消 / Failed→失败 / Completed→完成。

**初始态**（A:L22-23）：`_state=null`、`StateText="排队中"`。注意：`_state==null` 时 CanPause/CanResume/CanRetry/CanCancel（A:L84-88）**全 false**——新构造行四个按钮全灭，必须等第一个 Apply 才点亮。

**唯一驱动入口**=`Apply(ProgressSnapshot)`（A:L120-143）：

| 快照字段 | 行为 | 行号 |
|---|---|---|
| `State != null` | `_state` 赋值；`StateText = MapState(State) + "：{Message}"（Message 空则不加）` | L123-128 |
| `State == null` 且 Message 非空 | 仅 `StateText = Message`，**`_state` 不变**（CanExecute 全不变） | L129-132 |
| `State == null` 且 Message 空 | 什么都不改（提示文本残留窗口） | L129 |
| 速度/ETA/分段/大小 | **每次必更新**（诚实 N/A 语义） | L134-139 |
| —— | `CommandManager.InvalidateRequerySuggested()`（启用态刷新） | **L142** |

**行级启用态谓词**（A:L84-88，纯状态机驱动）：

- `CanPause = _state is Preparing or Downloading`
- `CanResume = _state == Paused`
- `CanRetry = _state == Failed`
- `CanCancel = _state is Queued or Preparing or Downloading or Paused`（非终态）

**状态转移通路**（真实修复后应走的链）：`ResumeButton 点击 → scheduler.ResumeAsync(Id)（F:L78）→ 转移表 Paused→Downloading → 进度事件 ProgressSnapshot(State=Downloading) → Apply（A:L120）→ StateText="下载中" + SpeedText 非 N/A + L142 刷新 → CanResume=false / CanPause=true`。

**关键对比**：DownloadTaskRowViewModel **有**显式 InvalidateRequerySuggested（A:L142）；Browse 页**零处**（见 §2）。所以 Resume 族的病不在刷新机制，在 execute 体——与 9df149e 族病根相反（见 §2.4）。

### 1.4 "点击后状态真实变迁"可观测点清单

**逻辑层（X，夜间可写，抗假绿设计）**：

| # | 可观测点 | 断言 | 当前实现预期 |
|---|---|---|---|
| 1 | `CanResume`（A:L85，经 bool 属性间接观察私有 `_state`） | 点击前 true；**点击后仍 true** | 失败（死钮暴露点） |
| 2 | `CanPause`（A:L84） | 点击后翻 true | 当前 false（未翻） |
| 3 | mock `DownloadScheduler` 调用记录 | `ResumeAsync(Id)` 被调用一次 | **零调用**（A:L116-117 无引用） |
| 4 | `StateText`（A:L38-42） | 含"下载中"（MapState L152）；**不得含"恢复功能待下游接入"** | 当前必含提示文本（当场病态） |
| 5 | `SpeedText`（A:L44-48，L168-169 N/A 语义） | 从 "N/A" 变为速度值 | 不变 |
| 6 | `Apply(ProgressSnapshot)` 快照流 | 收到 `State=Downloading` 快照后全部上一致 | 无快照 |
| 7 | UI 线程 `CommandManager.InvalidateRequerySuggested` | apply 链路触发（A:L142 存在） | 机制在，无快照可刷 |

注：`_state`（A:L22）为私有字段，逻辑层测试只能经 1/2 的四个 bool 谓词观察——断言必须写在 Can* 层，不能写"_state=="。

**UI 层（FlaUI 白天专场，AutomationId 全部实读自 H）**：

- 行按钮：`DownloadsPage_TaskList_Item_ResumeButton`（H:L42-44, Content="Resume"）、`..._PauseButton`（H:L39-41）、`..._RetryButton`（H:L45-47）、`..._CancelButton`（H:L48-50）
- 文本锚点：`DownloadsPage_TaskList_Item_StateText`（H:L27-29）、`..._SpeedText`（H:L30-31）、`..._EtaText`（H:L32-33）、`..._SizeText`（H:L36-37）
- 容器链：`DownloadsPage_TaskList_Items`（H:L56-57, ListBox）→ `DownloadsPage_TaskList_Item`（H:L60-62, ListBoxItem AutomationId）

## 2. 9df149e 矛盾族三命令断言缺口（Browse 页）

### 2.0 机制层根因（两族同根，先机制后命令）

- `ViewModelBase.cs:24-25`：`RaisePropertyChanged` 只 `PropertyChanged?.Invoke(...)`，**不含** `CommandManager.InvalidateRequerySuggested`。本次实读全文 26 行，独立印证 sysfeat_wave1_A 的 git diff 证据（9df149e 对该文件只加了未用 `using System.Windows.Input;` D:L2，声明的"统一传播"未实现）。
- `RelayCommand.cs:28-32`：`CanExecuteChanged` 事件直接挂 `CommandManager.RequerySuggested`——启用态刷新**唯一通路**=显式 `InvalidateRequerySuggested` 或 WPF 自动 requery（焦点切换/键盘输入时机，不可靠、有延迟）。
- `WorkshopBrowsePageViewModel.cs`（文件 C）**全文 436 行零处** `CommandManager` / `InvalidateRequerySuggested`（实读确认）。
- 对照：DownloadTaskRowViewModel 有显式调用（A:L142，Apply 内）；DownloadsPageViewModel / GameSelect / SphereHome 亦有（sysfeat_wave1_A 清点）。**Browse 页与 ModDetail 是无刷新机制的暴露面**。

### 2.1 分页命令（NextPageCommand / PrevPageCommand）

代码（C:L300-301）：

```csharp
NextPageCommand = new RelayCommand(_ => GoPage(+1), _ => CurrentPage < TotalPages);
PrevPageCommand = new RelayCommand(_ => GoPage(-1), _ => CurrentPage > 1);
```

- canExecute 谓词**非恒定**：依赖 `CurrentPage`（C:L116-120）、`TotalPages`（C:L122-127）。
- 数据变化点全部在 `Rebuild()`（C:L389-423）：`FilteredCount`（L411）、`TotalPages`（L412-414）、`CurrentPage` clamp（L415）。三者经 `SetProperty`（D:L15-22）改值 → **只 raise PropertyChanged，不触发 requery**。
- `GoPage`（C:L378-386）：Clamp 到 `[1, max(1,TotalPages)]`，`page==CurrentPage` 时跳过 Rebuild（L381-385）。

**断言缺口**：

1. **筛选后即时刷新**：搜索词使结果缩到 ≤1 页（TotalPages→1，L412-414）后，NextPage 的 UI `IsEnabled` 是否**立即**变 false（不停初始态）。逻辑层 `CanExecute(null)` 永远"正确"——**单测断言 CanExecute 会假绿**，缺口在"数据变化→UI 可用性刷新"链路。
2. **分页边界自洽**：第 1 页 PrevPage 应禁用、末页 NextPage 应禁用；`PageSize=0`（全部，L412-414 强制 TotalPages=1）时两分页钮**皆应禁用**。
3. **clamp 后可用性**：CurrentPage 被 clamp 到 TotalPages（C:L415）时 NextPage 应即时禁用（当前只靠 WPF 自动 requery 兜底）。
4. UI 锚点：`WorkshopBrowsePage_PrevPage`（I:L209-212）、`WorkshopBrowsePage_NextPage`（I:L217-220）、`WorkshopBrowsePage_PageLabel`（I:L213-216，文本 `第 x / y 页`=C:L114）、`WorkshopBrowsePage_PageSizeCombo`（I:L97-104）。

### 2.2 筛选命令（六 setter + ResetFiltersCommand）

- 六个筛选属性每个 setter 触发 `Rebuild()`：`SearchText`（C:L33-37）、`TagFilter`（C:L39-45）、`AuthorFilter`（C:L47-52）、`SortKey`（C:L54-59）、`SortDescending`（C:L61-66）、`PageSize`（C:L68-74）。
- `ResetFiltersCommand`（C:L302-310）：**无 canExecute 谓词**——`RelayCommand` 第二参数省略，`CanExecute` 恒返回 true（E:L24 `_canExecute?.Invoke(parameter) ?? true`）。

**断言缺口**：

1. **恒 enabled 的"有依据"矛盾**：无任何筛选时，重置=全空操作（setter 的 SetProperty 相等检查 D:L17 直接返回 false，不 Rebuild）→ 按钮亮着但点击零效果——与 Resume 同型的"enabled 无效果"死钮。R16 三断言之"enabled 有依据"判据下需明确口径（要么加 canExecute 谓词，要么产品上接受"恒可用"并断言点击后回到缺省文本）。
2. **筛选→分页联动**（跨命令缺口，最实际）：输入搜索词（I:L75-77 SearchBox，`UpdateSourceTrigger=PropertyChanged, Delay=150`）→ `ItemCountText`（C:L111）刷新 → TotalPages 收缩 → 分页钮可用性是否即时跟随（见 2.1-1）。
3. **重置后回缺省**：点击重置（I:L89-91，**该 Button 无 AutomationId/x:Name——FlaUI 断言前需先补自动化标识**）→ ItemCountLabel/PageLabel/各筛选控件回到缺省。
4. 组合框桥：`SelectedTag`（C:L100-108，"全部"→null）、`SortKeyAsIndex`（C:L78-86）、`PageSizeAsIndex`（C:L89-97）TwoWay 绑定变更后 Rebuild 通路。

### 2.3 Reload（LoadFromSourceAsync / ModDetail ReloadCommand）

**Browse 侧**（C:L189-233）：

- 防重入：`if (IsLoading) return;`（C:L192）；`IsLoading` setter（C:L180-184）`SetProperty` **无 requery**。
- Browse 页的 Reload 入口在**页面代码层**（VM 内无 ReloadCommand 包装），意味着"加载中禁用 Reload 入口"需要 UI 层自己处理；VM 侧 IsLoading 变化不主动通知任何命令刷新。
- 加载完成 `finally { IsLoading = false; }`（C:L229-232）同样无 requery。

**同族原始成员**（任务书"Reload"的 qa 原文指向，G:L196-197）：

```csharp
ReloadCommand = new RelayCommand(async () => await LoadDetailAsync(), () => !IsLoading);
```

- **非恒定 canExecute（`!IsLoading`）**，`IsLoading` 赋值点 G:L209（true）与 finally（false，与 C:L231 同模式）——经 SetProperty 无 requery → 加载中 Reload 钮应禁用未禁用、完成后应恢复未刷新。这正是 qa.md §5.1 L93 判定的"ModDetail Reload 依赖 WPF 自动 requery"实锤。
- G:L362 注释确认语义："页面 Loaded 见 CurrentId 已加载则不重复请求（重试纽走 ReloadCommand）"。
- 既有测试 G 侧有 `ModDetailPageViewModelTests.cs:92`：`Assert.True(vm.ReloadCommand.CanExecute(null))`——只断言了 CanExecute 值（静态场景），**未覆盖 IsLoading 翻转期的刷新链路**。

**断言缺口**：

1. 加载期间 `ReloadCommand.CanExecute(null)==false`（逻辑层**当前就能断言且会过**——因为 CanExecute 是即时计算的；**但这正是假绿陷阱**：逻辑层正确不代表 UI 按钮跟着变）。
2. 真正缺口断言：`IsLoading` 翻转后 UI `IsEnabled` 即时刷新（需 requery 机制=S6 修复，或 UI 层 FlaUI 断言）。
3. Browse 侧：并发二次触发 Reload 的行为定义（C:L192 静默 return 是否也算"enabled 无效果"型死钮——重入期间入口亮着但第二次点击无任何可见反馈）。

### 2.4 两族病根对比（审计核心洞察）

| | Resume 族 | 9df149e 族 |
|---|---|---|
| CanExecute 谓词 | 正确（状态机驱动 A:L84-88） | 正确（即时计算，C:L300-301/G:L196-197） |
| 刷新机制 | **有**（A:L142 显式 InvalidateRequerySuggested） | **无**（C 全文零处；D:L24-25 无传播） |
| execute 体 | **假的**（A:L116-117 只改显示字符串） | 真的 |
| 死钮方向 | 亮着没用（假反馈） | 值变了按钮不刷（停初始态/停旧态） |
| 逻辑层单测会不会假绿 | 需"状态变迁"形状才不假绿（断言 CanExecute 值**也会过**） | **一定假绿**（断言 CanExecute 值永远过） |

→ 两族测试形状必须不同：Resume 族断"execute 后真实变迁"（§1.4 清单）；9df149e 族断"数据变化后**刷新发生**"（InvalidateRequerySuggested 调用 / UI IsEnabled），**不能只断 CanExecute 值**。

## 3. 现有死钮测试覆盖口径与两族缺口（文件 B）

**覆盖口径**：仅 GoBack 一族（导航族 t62 回归），共 2 测（与 qa.md §2 基线 `ui_deadbutton 2/0/0` 一致）。

**断言形状**（B 全文实读）：

- `Navigate_Enables_GoBack_Command_Logic`（B:L32-52）：`PageNavigationService` 推栈后断言 `cmd.CanExecute(null)` 由 false→true（L47/51）。
- `GoBack_After_Navigate_Pops_And_Disables`（B:L55-74）：弹栈后 `BackStackDepth==0`（L71）→ `CanExecute(null)==false`（L73，禁用自洽）。
- 技术细节：`[WPFFact]`；宿主 `ContentControl` 合并 `Common.xaml` 资源字典（B:L38-41、L61-64）；自建 `RelayCommand` 直接断逻辑布尔值（B:L46、L72）。
- 文件头自述（B:L11-22）：根因=计时器式切页结束不触发 RequerySuggested；修复=`PageNavigationService.PushContentDirect`/`Navigate` enterTimer 结束处加 InvalidateRequerySuggested + ViewModelBase 统一传播（**后者即 9df149e 未兑现部分**）；夜间只钉逻辑层不变量，真实鼠标点击不路由→白天桌面复跑（B:L21-22）。

**两族缺口**：

| 族 | 现有覆盖 | 缺口 |
|---|---|---|
| Resume 活死钮 | **零**（DeadButton 目录无任何 DownloadTaskRowViewModel 测试） | 全部缺：execute 真实变迁、scheduler 调用、CanExecute 翻转、UI IsEnabled、点击反馈、截图 |
| 9df149e 矛盾族 | **零**（无 Browse/ModDetail 可用性刷新测试） | 全部缺：刷新机制断言（假绿陷阱意味着照 B 的"断 CanExecute 值"形状写**无效**）、筛选后/分页边界/Reload 后的即时刷新 |
| 形状层面 | B 的形状=逻辑层 CanExecute 布尔 | 对两族都不充分：Resume 族该形状会假绿（§1.2）；9df149e 族该形状一定假绿（§2.4） |
| R16 三断言 | 无（B 无 UI 层、无截图、无点击反馈） | R16 要求的"真实有效+反馈+截图"三断言在死钮域完全没有先例模板——白天 FlaUI 场需新建 |

## 4. 白天 FlaUI 场断言设计草案（每族三断言）

执行前提（qa.md §5.3.1 口径）：用户在场桌面会话 + 真鼠标键盘 + 多重跑取稳定轮（驱动级硬崩 EXIT=-1 间歇性）；截图归档 `docs/process/sweep_2.1/`；读图优先于文本定位；每帧点击前后各一截图。

### 4.1 Resume 活死钮族（下载页）

**前置**：构造一行真实 Paused 任务（或测试驱动注入行+快照），使 `StateText=="已暂停"`（A:L153）。

1. **enabled 合理性**：`DownloadsPage_TaskList_Item_ResumeButton`（H:L42）`IsEnabled==true` 当且仅当同行 `..._StateText`=="已暂停"；同行 Pause/Retry/CancelButton 互斥禁用（A:L84-88 谓词逐条对账）。
2. **点击真实反馈**（抗假绿强断言）：
   - 点击后（等快照回流，超时判 failure）：`..._StateText`=="下载中"（A:L152）；**且不得含"恢复功能待下游接入"字样**（当前实现必含→当场暴露死钮，作为旧态回归锚点）。
   - `..._SpeedText`（H:L30）由 "N/A" 变为速度值（A:L168-169）。
   - `..._ResumeButton.IsEnabled==false`、`..._PauseButton.IsEnabled==true`（A:L85/L84 翻转的 UI 反映）。
   - 逻辑层伴随（X 同批可写）：mock scheduler 记录 `ResumeAsync(Id)` 恰一次；`CanResume`/`CanPause` 翻转。
3. **截图**：点击前/后各一帧（行特写 + 整页），归档 `docs/process/sweep_2.1/resume_paused_*.png`。

**节点链**：`DownloadsPage_TaskList_Items`（H:L56 ListBox）→ `DownloadsPage_TaskList_Item`（H:L60 ListBoxItem）→ 四按钮 + 五文本锚点。

### 4.2 9df149e 矛盾族（Browse 页）

1. **enabled 合理性**：
   - `WorkshopBrowsePage_NextPage`（I:L217）Enabled ⟺ `CurrentPage < TotalPages`；`..._PrevPage`（I:L209）Enabled ⟺ `CurrentPage > 1`——以 `WorkshopBrowsePage_PageLabel`（I:L213，文本"第 x / y 页"=C:L114）作可读对照锚点。
   - 重置钮（I:L89-91）当前**无 AutomationId 无 x:Name**——先补标识（产品代码小改，属 sysfeat/gui 域，qa 只报缺口），再断言其点击后所有筛选控件回缺省 + `..._ItemCountLabel`（I:L105）回 `筛选 N / 共 M 项` 缺省数 + PageLabel 回第 1 页。
2. **点击真实反馈 + 即时刷新**（核心，直击 9df149e 病根）：
   - **筛选收缩**：`WorkshopBrowsePage_SearchBox`（I:L75）输入高频词 → `..._ItemCountLabel`（I:L105）文本变化 → 若结果 ≤1 页，`..._NextPage` **立即** `IsEnabled==false`（不靠焦点切换/键盘后续触发；"立即"=文本变化同帧或下一 UI 帧内）。
   - **分页边界**：翻到末页 → NextPage 禁用、PrevPage 可用；翻回第 1 页 → PrevPage 禁用；`PageSizeCombo`（I:L97）切"全部"（PageSize=0，C:L412-414 强制 TotalPages=1）→ 两分页钮**皆禁用**。
   - **Reload 态**（Browse 侧重载触发后）：加载期间分页/筛选命令不应卡死或永久禁用；加载完成即时恢复可用（C:L192 防重人口径）。ModDetail 侧同场补 `ReloadCommand`（G:L196）：加载中 UI 禁用、完成后即时恢复。
   - 逻辑层守护测试（S6 修复落地后，X 夜间可写）：`Rebuild()`/`IsLoading` 翻转时 `InvalidateRequerySuggested` 被触发（或 `ViewModelBase.RaisePropertyChanged` 含传播的直接单测——S6 修复验收门）。
3. **截图**：每场景（筛选收缩/末页边界/PageSize 全部/Reload 前后）点击前后各一帧，归档 `docs/process/sweep_2.1/browse_*.png`。

**节点链**：筛选条 SearchBox/TagCombo（I:L75-80）/SortCombo（I:L81-83）/AuthorBox（I:L86-88）/重置钮（I:L89-91）→ ItemCountLabel（I:L105）/PageSizeCombo（I:L97）→ 列表（Item 模板含 `WorkshopBrowsePage_Item_DownloadButton` I:L195-200）→ 分页栏 PrevPage/PageLabel/NextPage（I:L208-220）。

## 5. 审计佐证行号汇总（全部实读）

| 结论 | 文件:行号 | 证据 |
|---|---|---|
| OnResume 只改 StateText | A:116-117 | `=> StateText = "已暂停：恢复功能待下游接入..."` |
| 三个兄弟命令全接下游 | A:107 / A:112 / A:113 | provider.PauseAsync / scheduler.RetryAsync / provider.CancelAsync |
| ResumeCommand 挂 OnResume | A:111 | `new RelayCommand(OnResume, () => CanResume)` |
| 下游 ResumeAsync 已存在 | F:78 | `public async ValueTask<bool> ResumeAsync(...)` |
| 转移表语义 | F:12 | "Paused→Downloading 由 ResumeAsync 触发再执行" |
| 行启用态谓词 | A:84-88 | CanPause/CanResume/CanRetry/CanCancel |
| 唯一刷新调用点（行 VM） | A:142 | `CommandManager.InvalidateRequerySuggested()` |
| 七态映射 | A:147-158 | MapState |
| 快照字段三条分支 | A:123-132 | State!=null / State==null+Message / 皆空残留 |
| ViewModelBase 无传播 | D:24-25 | RaisePropertyChanged 只 invoke PropertyChanged |
| 未用 using 残留 | D:2 | `using System.Windows.Input;`（文件内无 ICommand 引用） |
| RelayCommand 挂 RequerySuggested | E:28-32 | CanExecuteChanged add/remove |
| 恒真 CanExecute 语义 | E:24 | `_canExecute?.Invoke(parameter) ?? true` |
| 分页命令谓词 | C:300-301 | CurrentPage<TotalPages / CurrentPage>1 |
| Rebuild 改 TotalPages/CurrentPage | C:411-415 | FilteredCount/TotalPages/clamp |
| 六筛选 setter→Rebuild | C:36/44/51/58/65/73 | if SetProperty → Rebuild() |
| ResetFiltersCommand 无谓词 | C:302-310 | 构造只传 execute |
| Browse 无 CommandManager | C 全文 436 行 | 零匹配（实读） |
| IsLoading 防重入 | C:192 / C:180-184 | if(IsLoading) return / SetProperty 无 requery |
| ModDetail ReloadCommand 谓词 | G:196-197 | `() => !IsLoading` |
| 死钮现有测试形状 | B:47/51/73 | Assert.False/True(cmd.CanExecute(null)) |
| Resume 按钮 AutomationId | H:42-44 | DownloadsPage_TaskList_Item_ResumeButton |
| 状态文本锚点 | H:27-29 | DownloadsPage_TaskList_Item_StateText |
| 分页钮锚点 | I:209-220 | PrevPage/PageLabel/NextPage |
| 搜索/计数锚点 | I:75-77 / I:105-108 | SearchBox / ItemCountLabel |
| 重置钮无自动化标识 | I:89-91 | Button Content="重置" 仅 Command 绑定 |
| committed 既有断言盲点 | tests/.../ModDetailPageViewModelTests.cs:92 | 只断 CanExecute 静态值 |

## 6. 未做事项与转交

- 未做（只读纪律）：未跑任何构建/测试/截图；未读 ModDetailPageViewModel 全文（仅 L180-229 Reload 相关）；未自行 git verify 9df149e diff（sysfeat_wave1_A.md L233 已存 git 证据，本审计以实读 ViewModelBase 现状独立印证）。
- 转交（按 bug 归属制，qa 不修代码）：
  - Resume 接线（A:L116-117 → F:L78）与 ViewModelBase 传播补齐（S6）属 sysfeat/gui 域；qa 域守断言（本报告 §1.4、§4.1、§4.2 即断言设计）。
  - 重置钮 AutomationId 缺失（I:L89-91）需 gui 域补标识后 FlaUI 才可寻址。
- 后续：白天 FlaUI 专场按 §4 执行；S6 修复落地后逻辑层守护测试可夜间先写（断刷新发生，勿断 CanExecute 值——假绿陷阱见 §2.4）。
