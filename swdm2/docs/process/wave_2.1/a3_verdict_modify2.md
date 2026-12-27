# A3 修 2 裁决（sysfeat-lead，2026-10-11 03:57）

## 裁决=方案 A

`RaisePropertyChanged` 内加 guard：
```csharp
if (Application.Current?.Dispatcher.CheckAccess() == true)
    CommandManager.InvalidateRequerySuggested();
```
仅 UI 线程调用点刷新 requery，后台跳过。null-safe 防御。

## 裁决依据（sysfeat-lead 评审级核实，与 A3 实锤链一致）

1. BrowseVM LoadFromSourceAsync L202 `ConfigureAwait(false)` 续接后 L207/L212(Rebuild→L411-415)/L214/218/L231 全 SetProperty=后台调用点确证；MainShellVM LoadBrowseRealAsync L234 同链；BrowseVM.cs:388 Rebuild 自注释"UI 线程同步"与实现矛盾（9df149e 病族，记账）。
2. 修 1 已落地核实：RowVM L108 注释更新（下游=scheduler.ResumeAsync@DownloadScheduler.cs:78）+L114-115 OnResume=FireAndForget(async()=>await _scheduler.ResumeAsync(Id)) 照 L110 Retry 模式=判据 4 达成 0-0。
3. 对照侧安全：ModDetail LoadDetailAsync 全 ConfigureAwait(true)；GameSelect/Settings=DispatcherTimer；RowVM FireAndForget :184 续接行无 SetProperty。

## 方案 A 批准理由

- **零退化增量修复**：当前后台 RaisePropertyChanged 也不触发 requery（现状）；方案 A 在 UI 线程调用点新增刷新（修复族 2 主病根=NextPage/PrevPage/ResetFilters/Reload 用户命令路径全 UI 线程），后台路径维持现状→纯增量零退化。
- 守任务书域边界"本波零改 BrowseVM"。
- 方案 B 实测成本+不确定性（CommandManager 线程语义文档不明）不必要；方案 C 越界另波。
- 后台加载完成回灌缺口（IsLoading/filter setter 后台跳过 requery→CanExecute 延迟至下次 UI 交互）=保持现状，列未决项转 S1.x/BrowseVM 波（功能正确性不受影响，仅即时性）。

## 批准续跑

- 族 1 测试（ResumeDeadButtonTests.cs 真 scheduler 链断言，设计 §1.0 已更正口径：DownloadScheduler sealed 不可假，真 scheduler+内存队列+假 executor 精神等效且更强）。
- 族 2 测试形状（断"刷新发生"禁断 CanExecute 值=反假绿）。
- 修 2 落码后每步 0-0 原子化+命令记录。
- 判死线 07:0x 前完成族 1 测试+修 2+驱动门绿。

## 传递说明

send_message 到 A3 subagent 不可达（"active teammate not found"，平台事实：subagent 工具子代不经 send_message 寻址）。本文件=裁决落盘双通道之一（另一=a3_sysfeat_deadbutton.md 任务书 §二 注记）。A3 自检重探/默认任务书指示=方案 A（任务书"改条件触发"条款），/default 与本裁决一致，无阻塞风险。
