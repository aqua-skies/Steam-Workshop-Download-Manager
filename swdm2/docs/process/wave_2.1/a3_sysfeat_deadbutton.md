# A3 任务书 · 死钮两族合并修复（sysfeat 域，App VM 层）

- **来源**：qa-lead-v2 转交（bug 归属制，2026-10-11 02:5x team-message-c2fa7ed2/d3ffc3a5）
- **证据**：docs/process/sweep_2.1/deadbutton_audit_night1.md（290 行，行号全实读）
- **状态**：任务书+设计，报 captain 评审批准后 subagent 方可动产品码（计划先行门）

## 一、背景（为什么修）

两族死钮均违反"按键与设计有效性纪律"（每个按键必须真实有效，死钮禁止交付）+R1/R16：

**族 1 Resume 活死钮**：DownloadTaskRowViewModel.cs:116-117 `OnResume()` 只改 StateText 显示字符串，未接下游；兄弟命令 Pause(L107)/Retry(L112)/Cancel(L113) 全接下游，唯一不接的 Resume。按钮 CanResume(L85) 正常亮→点击零效果=活死钮。L108-110 注释"当前下游未提供"**已过时**：下游 DownloadScheduler.ResumeAsync 已存在（src/Swdm2.Downloads/Queue/DownloadScheduler.cs:78，`public async ValueTask<bool> ResumeAsync(DownloadTaskId id, CancellationToken ct = default)`，Paused→Downloading，Downloads 域既有测试 DownloadStateMachineTests.cs:310/:331 佐证）。

**族 2 requery 刷新缺口**：ViewModelBase.cs:24-25 `RaisePropertyChanged` 无 `CommandManager.InvalidateRequerySuggested`；RelayCommand(RelayCommand.cs:28-32) 挂 RequerySuggested→CanExecute 刷新唯一通路=显式触发或不可靠的 WPF 自动 requery。受影响三命令（WorkshopBrowsePageViewModel 436 行零处 CommandManager）：分页 NextPage/PrevPage（谓词依赖 CurrentPage/TotalPages，Rebuild 改值无 requery）/筛选 ResetFiltersCommand（无谓词恒真=enabled 无效果型）/Reload（LoadFromSourceAsync 防重入无 requery）；同族原始成员 ModDetailPageViewModel ReloadCommand。

## 二、改动面（最小侵入，两修同域同波省锁期）

**修 1 Resume 活死钮**（DownloadTaskRowViewModel.cs）：
- L108-110 过时注释删除（声明 vs 实现矛盾，与 9df149e 同类病灶）
- L116-117 OnResume 改为照 L112 RetryCommand 模式接下游：
  ```csharp
  ResumeCommand = new RelayCommand(() => FireAndForget(async () => await scheduler.ResumeAsync(Id)), () => CanResume);
  ```
  （直接改 ctor 内联或保留 OnResume 私有方法改体，二选一，实现者自决；StateText 由 Apply(ProgressSnapshot) L120-143 快照驱动而非提示文本）
- **设计决策（照 Retry 模式保持族内一致）**：ResumeAsync 返回 ValueTask<bool> 的 true/false 在本波最小修中被 FireAndForget 吞（与 RetryCommand L112 对 RetryAsync 的处理一致）；若 captain 要求 Result 化显式错误传播=另波统一改造行级四命令族，本波不做

**修 2 requery 刷新缺口**（ViewModelBase.cs:24-25）：
- RaisePropertyChanged 加 CommandManager.InvalidateRequerySuggested：
  ```csharp
  protected void RaisePropertyChanged([CallerMemberName] string? propertyName = null)
  {
      PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
      CommandManager.InvalidateRequerySuggested();
  }
  ```
- **设计前提声明**：本修改假定 RaisePropertyChanged 调用方均在 UI 线程（现有约定；RowVM Apply 注释"UI 线程调用"，MainShellVM/BrowseVM 属性变更均为 UI 线程）。若实现者发现后台线程调用 RaisePropertyChanged 的点（CommandManager 必须 UI 线程否则抛 InvalidOperationException）=**停手上报**，需先 marshal 或改条件触发，不得强写
- **【裁决】2026-10-11 03:57(sysfeat-lead，A3 判据 5 停手条款触发的响应）**:后台线程调用点确证（BrowseVM LoadFromSourceAsync L202 ConfigureAwait(false) 续接后 L207/212/214/218/231 全 SetProperty;MainShellVM L234 同链；对照 ModDetail/GameSelect/Settings 安全）=**方案 A 生效**：RaisePropertyChanged 内改为
  ```csharp
  if (Application.Current?.Dispatcher.CheckAccess() == true)
      CommandManager.InvalidateRequerySuggested();
  ```
  （仅 UI 线程刷新，后台跳过；null-safe 防御；零退化增量修复——后台路径维持现状，UI 线程调用点新增刷新=族 2 主病根 NextPage/PrevPage/ResetFilters/Reload 用户命令路径全 UI 线程）。BrowseVM 后台加载完成回灌缺口=保持现状列未决项转 S1.x/BrowseVM 波。完整裁决=a3_verdict_modify2.md。
- RowVM Apply L141-142 已有局部 CommandManager.InvalidateRequerySuggested() 调用=基类加后重复调用无害（InvalidateRequerySuggested 是合并式），保留不动

## 三、验收判据（qa 白天 FlaUI+逻辑层，两族测试形状必须不同）

**族 1 Resume（断 execute 后状态真实变迁）**：
- 逻辑层：构造 RowVM(Paused)+RecordingScheduler 假（记录 ResumeAsync 调用），执行 ResumeCommand，断言假 scheduler.ResumeAsync(Id) 被调用；假绿陷阱=**不得断言 StateText 变化**（L41 setter 真 raise，UI 文字确实会变但状态机纹丝未动）
- qa 白天 FlaUI 三断言：①enabled 对账 CanResume 谓词 ②点击后任务状态真实变迁（Paused→Downloading，调度器调用可观测）③截图归档
- UI 锚点：DownloadsPage_TaskList_Item_ResumeButton

**族 2 requery（断"刷新发生"非断 CanExecute 值）**：
- 逻辑层：SetProperty 改 CurrentPage/TotalPages 后，命令 CanExecuteChanged 事件被触发（RelayCommand.CanExecuteChanged 挂 RequerySuggested）；CanExecute 值本身正确→断值**一定假绿**，必须断刷新发生
- qa 白天 FlaUI：筛选后/分页边界/Reload 后命令 IsEnabled 即时翻转+截图

## 四、跨域依赖与开工时序（captain 评审修正条款，覆盖原口径）

- **A3 开工时点=A2 终门绿回执三条件齐后**：①a2_sysfeat_report.md 落盘（终稿含全族数字）②最终 0-0（Swdm2.sln -warnaserror）③驱动门 6/6 全绿。**不是"互斥解除信号出现"即可开工**——GameHubPage 闭合（03:09:02）只解除 A2 挂起，A2 终门前 A3 只能写 docs/测试设计产物（不得动产品码），否则与 A2 自动续跑撞同 csproj 互斥（首例教训）
- **依赖域在制阻断 SOP（dependence-domain block,captain 模式入库）**:受阻断域停手等依赖域闭合（源 mtime 稳定≥5min+树 0-0）后自检自动续跑+判死线以依赖域闭合重基（不催依赖域，其自检 timer 会报）。实例=A2 全量构建被 core C6 AsyncCache.cs 在制半成品阻断（CS0535+CS1061,2026-10-11 03:1x）=core 闭合后 A2 自续，A2 判死线=core 闭合后 2h
- 修 1 涉及 DownloadScheduler（Downloads 域类型）=只读引用（ctor 已持有 scheduler，L97/101），零 Downloads 域改动
- 构建纪律：全局串行锁（.buildtmp 父级）+NU1900 双保险 `-p:NuGetAudit=false -nowarn:NU1900`+P0 原子化（每步编辑后 0-0）+禁 --no-build+pwsh 原生捕获（`& dotnet 2>&1 | Out-String`+`Set-Content -Encoding Unicode`+绝对路径，cmd /c 重定向三连丢输出）
- CS0246 假阳性第一嫌疑=wpftmp/bin/obj 陈旧=rmdir 重建而非改代码；先注释声明后类落地的引用顺序

## 五、域边界

可改：swdm2/src/Swdm2.App/ViewModels/{DownloadTaskRowViewModel.cs,ViewModelBase.cs}+tests/Swdm2.UiTests/ 死钮族测试新增。
禁碰：App/Ui 与 App/Views（gui 域）=DownloadsPage.xaml 只读引用；Swdm2.Downloads/Swdm2.Seam/Swdm2.Core；死钮族其他文件（ModDetailPageViewModel/WorkshopBrowsePageViewModel 本波**零改**，基类 1 处覆盖全族；若基类修改不足点亮某命令=停手上报，见二·设计前提声明）。

## 六、死亡交接与自检循环

- 交接无损：本任务书+deadbutton_audit_night1.md 证据链（7 条逻辑层可观测点全列其中）行号全实读
- 自检循环：每 15-20 分钟一次确认请求（bash sleep job 900-1200s 完成通知唤醒，唤醒即声明"存活+一句话进度/卡点"并重新挂 timer）
- 死亡判定：判死线=A2 互斥解除后 3.5h（Sysfeat-lead 定）；零交付+零专属痕迹才判死；判死须穷尽全部痕迹（B3 教训=swdm2 根目录 vs 工作区根目录 MSB1009 上级误判，bin/.dtmp/tmp 临时产物 30-90min 窗不算交付但也算存活证据）
- 工作目录=swdm2（非工作区根"steam mod program"，首步必须 Set-Location；MSB1009 教训）
- cmd 陷阱：PS5.1 `>` 重定向=UTF-16（read 判 binary）→输出写进 .bat 内部或 pwsh 原生捕获；`&&`/裸 `&` 非法须 cmd /c 包装；findstr /s 中文根路径空返回→PS Get-ChildItem|Select-String
- 密钥纪律：任何 key/secret/token 不得出现在任何文件（ITAD key 存 %LOCALAPPDATA%\SWDM\itad.key，禁入代码库）

## 交付物

swdm2/docs/process/wave_2.1/a3_sysfeat_deadbutton_report.md 六节：
①改动面逐条（含实际 diff 行号）②验证证据（构建 0-0+驱动门 pass/fail 全量）③假绿陷阱对照（Resume 不断 StateText/requery 不断 CanExecute 值的测试形状落码）④设计前提核实结果（后台线程 RaisePropertyChanged 调用点有无=停手上报或确认安全）⑤未决项⑥交接（本任务书引用+死亡点+教训）

## 验收六判据（Sysfeat-lead 评审级）

1. 双门：Swdm2.sln -warnaserror 0 alert 0 error+UiTestsDriver 全族（现有全部+新增死钮测试）pass/fail 全量
2. 族 1 逻辑层：RecordingScheduler 假断言 ResumeAsync 被调用（非 StateText 变化）
3. 族 2 逻辑层：CanExecuteChanged 事件触发断言（非 CanExecute 值）
4. 过时注释清除（L108-110 删除）
5. 基类修改安全声明（UI 线程前提核实）
6. 禁碰边界零违反（git status 核对）
