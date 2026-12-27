# A3 死钮两族合并修复·终门报告（sysfeat 域）

2026-10-11 05:00 · subagent A3 · parent=sysfeat-lead da9c6491
任务书=swdm2\docs\process\wave_2.1\a3_sysfeat_deadbutton.md（六节+验收六判据）
裁决书=a3_verdict_modify2.md（修 2 方案 A）；FAIL 根因笔记=a3_requery_fail_note.md（含终态补录）

## ① 改动面逐条（diff 行号）

产品码（2 文件，均在可改域 src/Swdm2.App/ViewModels/）：

**修 1 Resume 活死钮 — DownloadTaskRowViewModel.cs**
- L108-110：三行过时注释（"恢复功能待下游接入"等）删除 → 1 行准确注释
  `// Resume 下游=scheduler.ResumeAsync（Paused→Downloading 再执行；下游已在 DownloadScheduler.cs:78）。`
- L114-115 OnResume 改体（照 L110 RetryCommand 模式）：
  ```csharp
  private void OnResume()
      => FireAndForget(async () => await _scheduler.ResumeAsync(Id));
  ```
  旧体=同步写"恢复功能待下游接入"占位 StateText（假动作）。ValueTask<bool> 返回值被 FireAndForget 吞=族内一致（Retry/Cancel/Pause 同模式；行级失败经总线状态回显）。
- ctor 已持有 _scheduler（:97/:101），零新增依赖。

**修 2 requery 刷新缺口基类覆盖 — ViewModelBase.cs**
- using +3 `using System.Windows;`
- L24-40 RaisePropertyChanged（旧=单表达式 :24-25）：
  ```csharp
  protected void RaisePropertyChanged([CallerMemberName] string? propertyName = null)
  {
      PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
      if (Application.Current?.Dispatcher.CheckAccess() == true)
          CommandManager.InvalidateRequerySuggested();
  }
  ```
  基类 1 处覆盖全族 ViewModel（Browse/ModDetail/GameSelect/Settings/RowVM/Shell）。

测试码（2 新文件，tests/Swdm2.UiTests/Tests/DeadButton/，[WpfFact] 单一模式 SP-2 纪律）：
- ResumeDeadButtonTests.cs（族 1，1 测）：真 DownloadScheduler+内存 DownloadQueue+可控 executor（DownloadStateMachineTests.cs:287-313 正典）；假绿守门锚点=Assert.DoesNotContain("恢复功能待下游接入", row.StateText)。
- RequeryDeadButtonTests.cs（族 2，2 测）：MiniVm(ViewModelBase)+RelayCommand 恒 false 谓词；ctor 守卫 `if (Application.Current is null) new Application();`（同 ThemeServiceTests.cs:20-23 先例）；UI 线程测=Invoke(Background) 同步泵队列（RequeryDeadButtonTests.cs:49-50）。

## ② 验证证据（双门）

- **门 1 构建**：build_a3_sln.txt（Swdm2.sln -warnaserror -p:NuGetAudit=false -nowarn:NU1900）= **0 警告 0 错误 exit=0**（全树 src+tests）。
- **门 2 驱动门**（UiTestsDriver，SWDM2_TEST_TMP→.dtmp\ui-scratch，TestScratch.NewDir 强制）：
  - A2 口径八族+死钮族 out_a3_families.txt = **pass=53 fail=0 skip=0**：
    Community 7/0 · Configuration 6/0 · Logging 4/0 · BrowseD9 5/0 · CommunityWorkshopBrowseAssembly 6/0 · WorkshopBrowsePageViewModel 11/0 · WorkshopBrowsePageVirtualization 5/0 · WorkshopBrowseItemActions 4/0 · **DeadButton 5/0（GoBack 2 既有+Resume 1+Requery 2 新增）**。
    （A2 基线=八族 48/0，本波=48+5，全绿零退化。）
  - 族 1 单跑 out_a3_t1.txt=pass=1 fail=0（2055ms）；族 2 单跑 out_a3_t2.txt=pass=2 fail=0（1936ms）。
- 口径声明：未跑无过滤 UiTests 全量（含在线/E2E 族，25min 无输出已 job_kill）；回归口径=A2 终门族集+死钮族，与 A2 48/0 可比。

## ③ 假绿陷阱对照（qa 洞察兑现）

| 陷阱 | 规避 |
|---|---|
| 族 1 断 StateText 变化=假绿（RowVM.cs:41 setter 真 raise PropertyChanged，改文本即"通过"） | 主断言=calls>=2（executor 二次真实执行）+entry.State==Completed（状态机真变迁，DownloadStateMachineTests 正典）；StateText 仅作旧占位文本守门（DoesNotContain） |
| 族 2 断 CanExecute 值=假绿（谓词维度与事件维度独立） | 断 CanExecuteChanged 事件 hits>0；谓词恒 false（值不变），事件触发后再断 CanExecute 仍 false=反绿对照 |
| 族 2 让帧=Task.Delay 无效（UiTestsDriver STA 不泵 Dispatcher 帧，Program.cs:13-14 自述） | 显式 `Application.Current.Dispatcher.Invoke(DispatcherPriority.Background, ...)` 同步泵空队列（同 SP-ia1 坑族；根因笔记 a3_requery_fail_note.md 终态补录） |
| 修 2 无守卫=后台线程抛 InvalidOperationException | guard Application.Current?.Dispatcher.CheckAccess()==true；后台测=Task.Run SetProperty 不抛（实测 PASS） |

## ④ 设计前提核实结果（判据 5，停手→裁决→落码全过程）

- **后台调用点实锤**（全行号实读）：WorkshopBrowsePageViewModel.LoadFromSourceAsync :202 `await source.FetchAsync(query,ct).ConfigureAwait(false)` 非UI续接 → 续接 SetProperty 链 :207 SourceCount / :212 Rebuild（内 :411-415 FilteredCount/TotalPages/CurrentPage）/ :214 :218 ErrorMessage / :231 finally IsLoading；调用方 MainShellViewModel.LoadBrowseRealAsync :234 同 ConfigureAwait(false)。BrowseVM.cs:388 Rebuild 自注释"UI 线程同步"与实现矛盾（9df149e 病族，记账）。
- **安全侧对照**：ModDetail LoadDetailAsync 全 ConfigureAwait(true)(:217/:229)；GameSelect(:34/:87)/Settings(:52/:287)=DispatcherTimer；RowVM FireAndForget :182 续接行无 SetProperty；BrowseVM :373 Dispatcher.Invoke 显式 marshal。
- **裁决=方案 A**（sysfeat-lead 03:57，a3_verdict_modify2.md）：guard 条件触发=零退化增量（后台维持现状，UI 线程新增刷新；族 2 主病根=NextPage/PrevPage/ResetFilters/Reload 用户命令路径全 UI 线程）；守"本波零改 BrowseVM"边界。
- **实测声明**：方案 A guard 行为经族 2 双测试实测（UI 线程触发✓/后台不抛✓）；方案 B（后台是否抛）未实测（裁决不必要）；BrowseVM 加载链零改。

## ⑤ 未决项（转后续波次）

1. **后台 requery 回灌即时性缺口**（方案 A 现状）：BrowseVM 后台加载完成后的 SetProperty 不触发 requery → CanExecute 刷新延迟至下次 UI 交互。功能正确性不受影响（仅即时性）。转 S1.x / BrowseVM 波（裁决书已列）。
2. RowVM 状态回流=gui 域（DownloadsPageViewModel 订阅总线）；族 1 逻辑层无 StateText 回流预期——UI 端到端（钮点亮→状态文本更新）验证属 gui 域用户端测试（用户级"按键有效性纪律"）。
3. ValueTask<bool> 吞返回=族内既有模式（Retry 同），报错路径=总线 Failed 快照；若需 Resume 失败 UI Hint，另波。
4. 版本管理：5 文件未 commit（captain 归属）；本报告+设计+裁决+根因笔记=docs/process/wave_2.1/。
5. 无过滤 UiTests 全量（在线族）未跑（口径见②）。

## ⑥ 交接

- 改动文件清单：src/Swdm2.App/ViewModels/{DownloadTaskRowViewModel.cs(M),ViewModelBase.cs(M)}；tests/Swdm2.UiTests/Tests/DeadButton/{ResumeDeadButtonTests.cs(新),RequeryDeadButtonTests.cs(新)}；docs/process/wave_2.1/{a3_tests_design.md,a3_verdict_modify2.md(leader 落盘),a3_requery_fail_note.md,本报告}。
- 证据文件：build_a3_sln.txt、build_a3_m1/m2.txt、out_a3_t1/t2.txt、out_a3_families.txt（swdm2 根）。
- 时序合规：A2 终门三条件齐（03:27-03:52 实读）后动产品码；每步编辑后 0-0（修 1 build_a3_m1、修 2 build_a3_m2、sln build_a3_sln）。
- 判死线 07:0x 前完成全部六判据；判据 5 停手条款触发→leader 裁决→方案 A 落码闭环。
- 域边界零违反（git status 核对）：本会话仅动可改域 2 产品文件+2 测试文件+docs；禁碰域文件（App/Ui+Views、Downloads/Steam/Core、BrowseVM、ModDetail）零改动（BrowseVM/MainShellVM 的 M 为 A2/gui 域交付物，时间戳+账本佐证）。
