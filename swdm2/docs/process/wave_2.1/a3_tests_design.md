# A3 死钮两族 · 测试设计（wave_2.1，sysfeat 域 App VM 层）

- 执行者：A3（sysfeat 域开发 subagent，parent=sysfeat-lead da9c6491）
- 任务书：`docs/process/wave_2.1/a3_sysfeat_deadbutton.md`（六节+验收六判据，captain 评审已通过）
- 证据链：`docs/process/sweep_2.1/deadbutton_audit_night1.md`（290 行，qa-lead-v2 行号全实读）
- 性质：**测试设计产物**（A2 终门等待期允许的 docs 产物；A2 终门三条件实读已齐=报告 `a2_sysfeat_report.md`@03:37:57+`build_a2.txt`@03:35 0-0+6/6 新守护+全族 48/0）
- 本文件落盘时间：2026-10-11 03:4x。所有签名/行号=本次实读，无猜测。

## 0. 设计前提核实结果（判据 5，**先于测试设计**——影响修 2 方案）

**发现后台线程 RaisePropertyChanged 调用路径 → 任务书 §二设计前提声明触发"停手上报"条款。**

### 0.1 危险点实读（BrowseVM 真源加载链）

`WorkshopBrowsePageViewModel.LoadFromSourceAsync`（`src/Swdm2.App/ViewModels/WorkshopBrowsePageViewModel.cs:189-233`）：

- L202 `var result = await source.FetchAsync(query, ct).ConfigureAwait(false);` ← **非 UI 续接点**
- 续接（threadpool）后 SetProperty→RaisePropertyChanged 调用：
  - L207 `SourceCount = items.Count;`
  - L212 `Rebuild();` —— 内部 L411 `FilteredCount=`、L412-414 `TotalPages=`、L415 `CurrentPage=` 全走 `SetProperty`（ViewModelBase.cs:15-22 → RaisePropertyChanged）
  - L214 / L218 `ErrorMessage = ...`
  - L231 `finally { IsLoading = false; }`
- 调用方同样不回 UI：`MainShellViewModel.LoadBrowseRealAsync`（`MainShellViewModel.cs:226-240`）L234 `await vm.LoadFromSourceAsync(source, app).ConfigureAwait(false);`
- **契约自证**：BrowseVM.cs:388 Rebuild 注释"**UI 线程同步；无异步=即时反馈 A9**"=该方法被 LoadFromSourceAsync 后台调用违反自身契约（既有"声明 vs 实现矛盾"病灶，与 9df149e 同族）。

### 0.2 安全侧对照（同为实读）

- `ModDetailPageViewModel.LoadDetailAsync`（ModDetailPageViewModel.cs:202-250）：`await _api.GetPublishedFileDetailsAsync(pubId).ConfigureAwait(true)`（L217）、`await _community.EnrichDetailAsync(pubId).ConfigureAwait(true)`（L229）——**全部 ConfigureAwait(true)=回 UI 上下文**，其内 ErrorMessage/Item 等 SetProperty 在 UI 线程，安全。
- GameSelect/Settings 防抖=`DispatcherTimer`（GameSelectPageViewModel.cs:34/87；SettingsPageViewModel.cs:52/287）——回调在 UI 线程，安全。
- RowVM `FireAndForget`（DownloadTaskRowViewModel.cs:180-191）`ConfigureAwait(false)`（L184）——续接行**无任何 SetProperty**（只 await），安全。
- `WorkshopBrowsePageViewModel.cs:373` `Application.Current?.Dispatcher.Invoke(...)` = 显式 marshal，安全。

### 0.3 结论与方案（报 sysfeat-lead/captain 裁决；修 2 依裁决执行，修 1 不受影响先做）

任务书前提="CommandManager 必须 UI 线程否则抛 InvalidOperationException"。BrowseVM 后台加载路径确证存在 → **修 2 不得强写无条件 `CommandManager.InvalidateRequerySuggested()`**。

- **方案 A（推荐；任务书"改条件触发"指示）**：RaisePropertyChanged 内 `Application.Current?.Dispatcher.CheckAccess()==true` 才调；后台跳过（不抛、不退化）。覆盖**用户交互主路径**（筛选 setter/分页 GoPage 全在 UI 线程=族 2 主病根）；后台加载完成回灌的刷新缺口=保持现状（WPF 自动 requery 兜底），列未决项。
- **方案 B（需实测后定）**：实测后台线程调 `CommandManager.InvalidateRequerySuggested()` 是否抛（WeakEvent marshal 假设下可能不抛）；若不抛则无条件调用全覆盖。实测=待裁实验。[判据 5 报告里需写明实测结果或明确未实测]
- **方案 C（超本波）**：改 BrowseVM 加载链 ConfigureAwait(true)/Dispatcher marshal —— 违反任务书"ModDetail/Browse 本波零改"约束，另波。
- **修 1（Resume 接线）零 CommandManager，独立于本条款 → 不受停手影响，先行实施。**

## 1. 族 1 Resume 活死钮 · 逻辑层测试设计

### 1.0 任务书设计更正：RecordingScheduler 假不可行

- 任务书 §三"RecordingScheduler 假（记录 ResumeAsync 调用）"**不可行**：`DownloadScheduler` 是 `public sealed class`（`src/Swdm2.Downloads/Queue/DownloadScheduler.cs:15`），无法子类化；且 ctor（同文件 L38-53）L52 `_loop = Task.Run(() => RunAsync(_cts.Token))` 启动真实消费循环，即使能继承也会引入无关线程模型。
- **更正方案=真 scheduler + 内存 DownloadQueue + 假 executor**，照 Downloads 域既有正典 setup：`DownloadStateMachineTests.cs:287-313`（`Resume_Paused_Task_Reruns_To_Completed`，`new DownloadQueue()`+假 executor+`new DownloadScheduler(queue, Executor, maxConcurrent: 1)`+`queue.EnqueueAsync(task)`+`SpinWaitFor`）。
- 断言强度**高于** mock 调用记录：真实状态机变迁（Paused→Downloading→Completed）+ executor 调用计数；同样满足"非 StateText"反假绿形状。判据 2 精神（"ResumeAsync 被调用、非 StateText 变化"）由"下游 entry 真实变迁+二次执行"等效且更强地满足。

### 1.1 setup 构造清单（签名全实读）

| 对象 | 构造 | 源 |
|---|---|---|
| DownloadTask | `new DownloadTask(new DownloadTaskId(Guid.NewGuid()), item, new AppId(4000), @"C:\swdm\test")` | DownloadTask.cs:43 |
| WorkshopItem | `new WorkshopItem(id: new PublishedFileId((ulong)n), appId: new AppId(4000), title: "测试物品 n")` | DownloadStateMachineTests.cs:22-27 NewTask 模式 |
| 假 IDownloadProvider | 接口三方法（IDownloadProvider.cs:18/21/24）：`ExecuteAsync`/`PauseAsync`/`CancelAsync`；假实现 Pause/Cancel=`Task.CompletedTask` | 自建 |
| 队列 | `await using var queue = new DownloadQueue();` | DownloadStateMachineTests.cs:290 |
| 假 executor | 1 次：`e.TransitionTo(Paused); return false;`；2 次：`return true;` | 同上 :292-302 |
| scheduler | `await using var scheduler = new DownloadScheduler(queue, Executor, maxConcurrent: 1);` | 同上 :304 |
| entry | `var entry = await queue.EnqueueAsync(task);` | 同上 :305 |
| RowVM | `new DownloadTaskRowViewModel(task, fakeProvider, scheduler)` | DownloadTaskRowViewModel.cs:97 |
| Paused 快照 | `new ProgressSnapshot(task.Id, DownloadState.Paused, 0, null, 0, null, null, null)` → `row.Apply(snap)` | ProgressSnapshot.cs:33-38 单值 ctor；RowVM.cs:120 Apply |

Apply 后 `_state=Paused`（RowVM.cs:125）→ `CanResume==true`（L85），`CanPause/CanRetry/CanCancel==false`（L84/86/87）。

### 1.2 用例骨架（反假绿形状落码）

```csharp
[WpfFact]
public async Task Resume_Command_Drives_Real_State_Transition_Not_Text()
{
    // setup 见 1.1；等 entry 到 Paused（照 DownloadStateMachineTests :307-308 SpinWaitFor）
    Assert.True(row.CanResume);              // 前置=按钮点亮态（A:L85）
    Assert.False(row.CanPause);              // 族内互斥基线（A:L84）

    row.ResumeCommand.Execute(null);         // 点击（WPF 真按钮路由同一入口）

    // 主断言=下游真实变迁（Downloads 域 Resume 契约：重执行+完成）
    Assert.True(SpinWaitFor(() => entry.State == DownloadState.Downloading
        || entry.State == DownloadState.Completed, TimeSpan.FromSeconds(5)));
    Assert.True(SpinWaitFor(() => calls >= 2, TimeSpan.FromSeconds(3))); // resume=重新执行
    // 假绿陷阱对照（禁断 StateText 变化作通过条件：A:L41 setter 真 raise=假绿）：
    //   旧实现 OnResume 同步写"恢复功能待下游接入"→本断言=守门锚点
    Assert.DoesNotContain("恢复功能待下游接入", row.StateText);
}
```

- 附断言（可选文档性）：`Assert.Equal(2, calls)` 精确化（照 :312）。
- **不断言**：`row.StateText` 变"下载中"——RowVM 不订阅总线（订阅在 DownloadsPageViewModel，gui 域），逻辑层无回流路径；状态回流属白天 FlaUI 真旅程（锚点 `DownloadsPage_TaskList_Item_ResumeButton`，DownloadsPage.xaml:42-44）。
- SpinWaitFor helper 照 DownloadStateMachineTests.cs:339-348。

### 1.3 边界用例（同文件可加）

- Resume 按钮在非 Paused 态 Execute 零副作用：Apply(Queued 快照)→Execute→entry 保持 Queued（对应 DownloadStateMachineTests.cs:317-337 语义）。
- 族内一致性：RetryCommand 同形状断言（scheduler.RetryAsync）作对照回归（可选）。

## 2. 族 2 requery 刷新缺口 · 逻辑层测试设计

### 2.0 机制链与断言形状

修复后链（方案 A）：`SetProperty`（ViewModelBase.cs:15-22）→ `RaisePropertyChanged`（L24-25，加 CheckAccess 守卫的 InvalidateRequerySuggested）→ `CommandManager.RequerySuggested` → `RelayCommand.CanExecuteChanged`（RelayCommand.cs:28-32 直接挂 RequerySuggested）。

- **断言对象=CanExecuteChanged 事件被触发**（判据 3）。
- **禁止**仅断 `CanExecute(null)` 值=假绿（谓词即时计算永远"正确"；审计 §2.4 表："断言 CanExecute 值一定假绿"）。

### 2.1 基类最小用例（判据 3 最小充分覆盖，不依赖 BrowseVM 构造）

```csharp
private sealed class MiniVm : ViewModelBase
{
    private int _p;
    public int P { get => _p; set => SetProperty(ref _p, value); }
    public ICommand Cmd { get; } = new RelayCommand(_ => { }, _ => false /* 非恒定谓词 */);
}

[WpfFact]
public async Task Property_Change_Raises_Command_CanExecuteChanged()
{
    var vm = new MiniVm();
    var hits = 0;
    vm.Cmd.CanExecuteChanged += (s, e) => Interlocked.Increment(ref hits);
    vm.P = 42;                       // SetProperty→RaisePropertyChanged→Invalidate(守卫通过)→RequerySuggested
    await WaitForRequeryAsync();     // RequerySuggested=DispatcherPriority.Background 异步派发，须让帧
    Assert.True(hits > 0, "属性变更必须触发命令刷新（非 CanExecute 值）");
}
```

- 异步让帧：`await Task.Delay(...)` 或 DispatcherFrame 推进；确切手段写实现时标定（WpfFact 同步框架下 RequerySuggested 派发时机需实测，写第一版时用 Delay(200) 兜底+注释 TODO 标定）。

### 2.2 BrowseVM 集成用例（真实病根覆盖；单参 ctor 可测）

```csharp
[WpfFact]
public async Task Filter_Shrink_Raises_CanExecuteChanged_On_NextPage()
{
    var vm = new WorkshopBrowsePageViewModel(WorkshopBrowseItem.SampleData(150)); // ctor=BrowseVM.cs:266
    vm.PageSize = 50;               // →TotalPages=3（BrowseVM.cs:412-414）
    var hits = 0;
    vm.NextPageCommand.CanExecuteChanged += (s, e) => Interlocked.Increment(ref hits);

    vm.SearchText = SampleData 里的高频词; // setter(L36)→Rebuild→TotalPages 1→3 收缩→SetProperty→刷新

    await WaitForRequeryAsync();
    Assert.True(hits > 0);          // 刷新发生=判据 3
    // 假绿陷阱对照（禁作通过条件）：Assert.False(vm.NextPageCommand.CanExecute(null));
}
```

- 边界用例二：末页翻页（`vm.NextPageCommand.Execute(null)`→GoPage(+1)（BrowseVM.cs:378-386）→CurrentPage→TotalPages=末页→NextPage 谓词翻 false→应触发 CanExecuteChanged）。
- Skip 恒真命令（ResetFilters，BrowseVM.cs:302-310 无谓词）——其 IsEnabled 不变，断言无意义（审计 §2.2-1 口径）；"enabled 有依据"口径留白天 FlaUI。
- **注意 BrowseVM 单参 ctor=示例数据态（isSampleData:true，BrowseVM.cs:266-270）**，Rebuild 路径完整真实，满足测试需要。
- WorkshopBrowseItem.SampleData 已被 WorkshopBrowseD9Tests.cs:35/58 使用，N=150 时需确认 SampleData 支持任意 N（实现时核对 SampleData 签名；若只支持固定档则取 100+PageSize 50）。

### 2.3 假绿陷阱对照表（报告 §③ 材料，落码注释）

| 族 | ❌ 假绿断言 | ✓ 真断言 |
|---|---|---|
| Resume | StateText 变化（L41 setter 真 raise） | scheduler entry 真实变迁+executor 计数 |
| requery | CanExecute(null) 值（即时计算恒正确） | CanExecuteChanged 事件触发计数 |

## 3. 测试文件与运行计划

- 新文件：`tests/Swdm2.UiTests/Tests/DeadButton/ResumeDeadButtonTests.cs`（族 1）；`tests/Swdm2.UiTests/Tests/DeadButton/RequeryDeadButtonTests.cs`（族 2，含 MiniVm+BrowseVM 用例）。
- trait 对齐：照 GoBackDeadButtonTests.cs（同目录）`[WpfFact]`；`namespace Swdm2.UiTests.Tests.DeadButton`。
- 驱动：`dotnet run --project tests/UiTestsDriver -- Swdm2.UiTests.Tests.DeadButton.ResumeDeadButtonTests`（+Requery...）→ 全量回归照 A2 口径（sln 适用门 `dotnet build tests/Swdm2.UiTests/Swdm2.UiTests.csproj -warnaserror -p:NuGetAudit=false` 0-0+UiTestsDriver 全族）。
- TestScratch.NewDir 强制（SP-3 口径）；env SWDM2_TEST_TMP→工作区 .dtmp\ui-scratch；禁裸系统 %TEMP%。
- 跑测试前 idx：全局串行锁查空档（.buildtmp 父级）；NU1900 双保险已入构建命令。

## 4. 开工顺序（A2 已闭合后的执行序）

1. 修 1（独立、零判据 5 风险）：删 DownloadTaskRowViewModel.cs:108-110 过时注释；L116-117 OnResume 改照 L112 RetryCommand 模式 `FireAndForget(async () => await scheduler.ResumeAsync(Id))`（ctor 内联或保留 OnResume 改体，二选一，实现时定；ValueTask<bool> 被吞照 Retry 族内一致）。每步 0-0。
2. 族 1 测试落码+驱动门。
3. 修 2：**等 §0.3 方案裁决**（默认方案 A 条件触发）；裁决前不动 ViewModelBase.cs。
4. 族 2 测试落码+驱动门+全量回归。
5. 报告 `a3_sysfeat_deadbutton_report.md` 六节（判据 5 写 §0 核实结果与裁决记录）。

## 5. 未决项（上报项）

- 判据 5 停手条款触发（§0.1 后台路径实锤）→ 等 sysfeat-lead/captain 裁决修 2 方案 A/B/C。
- BrowseVM 后台加载完成回灌的 requery 缺口（方案 A 下不覆盖）=既有病，列另波。
- RequerySuggested 异步让帧手段与 SampleData(150) 支持性=实现时标定。
- 白天 FlaUI 场（两族三断言+截图）属 qa 域本报告只引审计 §4 设计，不在 A3 交付范围。
