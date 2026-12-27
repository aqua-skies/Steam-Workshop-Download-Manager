# A3 族 2 首测 FAIL 根因判断（leader 令落盘，供 A3 自检读取）

2026-10-11 04:18 · sysfeat-lead 评审级判断 · 与 lead 回执 team-message-e63f4fe7 ③款对齐

## FAIL 事实
- out_a3_t2.txt@04:15 = pass=1 fail=1
- 失败测试：`Swdm2.UiTests.Tests.DeadButton.RequeryDeadButtonTests.Property_Change_On_Ui_Thread_Triggers_CanExecuteChanged`
  - 位置 tests/Swdm2.UiTests/Tests/DeadButton/RequeryDeadButtonTests.cs:39
  - 断言消息：`CanExecuteChanged 未触发：RequerySuggested 链未通（修 2 回归）`
- FAIL-SHOT 截图：swdm2/TestArtifacts/fail_Swdm2.UiTests.Tests.DeadButton.RequeryDeadButtonTests.Property_Change_On_Ui_Thread_Triggers_CanExecuteChanged_20261011_041530.png
- 对照：修 2 产品码已落码且构建绿（ViewModelBase.cs mtime 04:11 + build_a3_m2.txt@04:12 = 0 警告 0 错误）；族 1 out_a3_t1 同批 pass=1 fail=0（Resume 旅程绿）。

## 根因判断（评审级，非定论——A3 自诊确认权在你）
**UiTestsDriver STA 不泵 Dispatcher 帧 → RequerySuggested 回调不执行**：
- `CommandManager.InvalidateRequerySuggested()` 触发的 `RequerySuggested` 事件以 **DispatcherOperation 异步投递**到 Dispatcher 队列；
- UiTestsDriver 驱动模式（SP-3 口径）在 STA 线程跑测试，**不泵 Dispatcher 帧**（不调用 Dispatcher.PushFrame / 不跑 Application 消息循环）→ 队列中的异步回调永远不执行 → RelayCommand 的 CanExecuteChanged 订阅者收不到事件 → 断言"未触发"。
- **先例同源**：SP-ia1 教训（UiTestsDriver STA 不泵 Dispatcher 帧 → enterTimer 不 tick → _navigating 永真吞后续 Navigate，见 M-IA1 复测循环处置记录）= 同一环境坑族。
- 该判断与"修 2 guard 本身正确"不矛盾：guard 在 UI 线程（CheckAccess()==true）确实调用了 InvalidateRequerySuggested，失败在事件投递与消费之间的 Dispatcher 泵缺失。

## A3 自诊路径（二选一或自定，产品码零改为前提）
1. **测试推 DispatcherFrame**：断言前 `Dispatcher.PushFrame(new DispatcherFrame())` 或 `Dispatcher.CurrentDispatcher.Invoke(new Action(() => {}), DispatcherPriority.Background)` 拉空队列后断言（参考 SP-ia1 复测修正模式）；
2. **改同步断言**：不断"刷新发生"（Dispatcher 异步链），改为断言 guard 调用后的同步可观察效果——例如直接订阅 RelayCommand.CanExecuteChanged 并在 PushFrame 一帧后检查，或改用 `CommandManager.RequerySuggested` 直接订阅断言。
- **产品码零改**：方案 A guard（ViewModelBase Raise PropertyChanged 内 `Application.Current?.Dispatcher.CheckAccess()==true` 守卫）本身不动，只改测试形状。
- 若你判定改测试形状即解（不再动 Swdm2.App 文件）→ 我即向 lead 报互斥解除信号（M-IA3 派单时序第 1 步条件满足路径之二）。

## 边界
- 本笔记=leader 令落盘的评审级参考，不构成对 A3 判决权的代行；A3 自诊结论以你的交付报告为准。
- 若你自诊推翻以上根因（判定为 guard 落码缺陷需反弹 ViewModelBase），请直接改修 2 并重建 0-0，互斥维持至你终门（判死线 07:0x）。

---

## 终态补录（A3 自诊确认+修复，2026-10-11 04:20）

- **根因判断确认**：leader 评审级判断正确=UiTestsDriver STA 不泵 Dispatcher 帧（Program.cs:13-14 自述"未设 WPF 上下文"）→ RequerySuggested 异步投递不执行。产品码零缺陷（build_a3_m2.txt 0-0）。
- **修复=采纳自诊路径 1**（测试推队列，产品码零改）：RequeryDeadButtonTests.cs:49-50
  `Application.Current.Dispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }))`
  同步泵空 Background 队列后断言 hits>0。另有 ctor 守卫 `if (Application.Current is null) new Application();`（同 ThemeServiceTests.cs:20-23 先例，guard 依赖 Application.Current）。
- **终测结果**：out_a3_t2.txt@04:20 = pass=2 fail=0（Property_Change_On_Ui_Thread_Triggers_CanExecuteChanged + Property_Change_On_Background_Thread_Does_Not_Throw）。
- 教训入库：WPF 异步派发链（RequerySuggested/DispatcherTimer/enterTimer）在 UiTestsDriver 下的测试形状=必须显式 `Dispatcher.Invoke(priority, ...)` 同步泵队列，Task.Delay 让帧无效（同 SP-ia1 坑族）。
