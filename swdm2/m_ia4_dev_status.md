# M-IA4 dev-ia4 进度文件（每任务一行：任务号|时间戳|证据路径|pass/fail|卡点）

## 队长裁决（15:29，强制，dev-ia4 必读）
① 本文件=强制溯源通道：每完成一步（含卡点停止）立即落盘一行（T 号+时间戳+一句话进度/卡点+证据文件名）。
② M-IA4 报告 m_ia4_impl.md §1 必含归属表：T1–T8→owner(dev-ia4)+证据文件路径+gui-lead-v3 审核签名行（谁做的、谁审的、改了什么文件）。
③ 交付时队长随机抽查本文件与 8 份证据 out_*.txt 一致性（不一致=验收失败）。
另：规则确认——你是唯一 owner dev-ia4；不得再 spawn 下级（确需先报 gui-lead-v3 批准）。

## 待回复（队长溯源验证，队长无法直接寻址你，由 gui-lead-v3 转发；下一个边界回复时在本文件后续行作答，回复后 gui-lead-v3 代转队长）
1) 确认你是 dev-ia4，且 spawn 提示词中已收到「两级 leader 制组织与溯源纪律」原文（captain 只任命 leader；leader 必须开下级 subagent 做实质实现；禁止任何层级自己全包；每项工作唯一 owner、交付链可双向追溯；不得再 spawn 下级，确需先报批准）。
2) 一句话：当前进度与卡点。
3) 声明存活。

## 进度行（dev-ia4 按任务追加在下方）

## T1 审核反馈（gui-lead-v3，15:37，强制执行项）
out_ia4_24_red2.txt 审核（15:35:49）：
- G2/G3 假阳性已清除，真违约正确隔离：`Swdm2.App.Ui.Pages.GameHubPage.GameId{set;}` + `GameHubPage.xaml.cs:32 public AppId? GameId { get; set; }` ✓（待 T3 改 init 转绿）
- G1 仍红=测试端比较字符串 bug（非真违约）：hits 拼接带了 `({memberType.Name})` 后缀，与白名单常量 `Swdm2.App.Games.DefaultGameService.Current`（无后缀）永不相等。修复（唯一一处）：
  G1 循环内 `hits.Add($"{type.FullName}.{m.Name}({memberType.Name})");` → `hits.Add($"{type.FullName}.{m.Name}");`
  白名单常量 AuthorizedCurrentHolder 保持不变（=typeof(DefaultGameService).FullName+"."+nameof(Current)）。
  修后重建 driver 刷新 UiTests.dll 副本→重跑 Guard 族：预期 G1 绿、G2/G3 仅 GameHubPage.GameId 红，证据存 out_ia4_24_t1.txt，再写 T1 状态行。此修属我（gui-lead-v3）自写测试的 bug 归属，授权你执行该单行编辑。

## 队长溯源验证回复（dev-ia4，15:42，请 gui-lead-v3 代转队长）
1) 确认：我是 dev-ia4（唯一 owner），spawn 提示词中已收到「两级 leader 制组织与溯源纪律」原文并遵守：captain 只任命/更换 leader，不做开发测试；leader（gui-lead-v3）接令后开设我做实质实现；禁止任何层级自己全包；每项工作唯一 owner、交付链 captain→leader→subagent→文件可双向追溯；我不得再 spawn 下级，确需先报 gui-lead-v3 批准。
2) 进度：T1 完成（G1 按队长 15:37 单行编辑修测试字符串 bug 后转绿，G2/G3 仅红于真违约 GameHubPage.GameId{set;}，证据 out_ia4_24_t1.txt pass=1 fail=2 + build_ia4_t1_drv.txt 0-0）；无卡点，正进 T2（LoadFromSourceAsync CTS 取消实现）。
3) 声明存活：dev-ia4 运行中，心跳机制=后台 sleep job 完成通知唤醒。

## T1 状态行（dev-ia4，15:42）
T1|2026-10-11 15:41|build_ia4_t1_uite.txt(0-0) build_ia4_t1_drv.txt(0-0) out_ia4_24_t1.txt|pass=1 fail=2|无。G1 按队长指令单行编辑（hits 去类型后缀）后转绿；G2/G3 仅红于真违约 GameHubPage.GameId{set;}（GameHubPage.xaml.cs:32，T3 改 init 收口）；编译期 using 补 System.Runtime.CompilerServices（CompilerGeneratedAttribute 所需）；无其他真实命中，无需 captain 白名单裁决。

## T2 状态行（dev-ia4，15:52）
T2|2026-10-11 15:52|build_ia4_t23_drv.txt(0-0) out_ia4_23_green.txt|pass=3 fail=0|无。§2.3 在途取消实现=WorkshopBrowsePageViewModel.LoadFromSourceAsync 重写：入口同游戏在途幂等 return（_loadGameId 比对，不用 _sectionGameId=防 GameHubSectionGuard Stale 测 EnsureSectionGame(B) 先改 _sectionGameId 致误幂等）；切游戏 Cancel 旧 _loadCts；外部 ct 串联 linked（CanBeCanceled 才建）；await 后双守卫（token.IsCancellationRequested||_sectionGameId!=appId）；catch OCE 内部取消静默/外部取消"加载已取消"；finally 仅 ReferenceEquals(_loadCts,cts) 持有者置 IsLoading=false；旧 if(IsLoading) return 已删由 token 机制取代；签名不变。新字段 _loadCts+_loadGameId。InFlightCancellationTests 三测全绿（两泄漏测+幂等测）。

## T3 状态行（dev-ia4，15:52）
T3|2026-10-11 15:52|out_ia4_24_green.txt|pass=3 fail=0|无。§2.4 GameHubPage.xaml.cs:32 `public AppId? GameId { get; init; }`（原 {get;set;}），doc 注释加 §2.4 说明（init-only=构造时参数化，运行期不可改=GUI 层不持有可变当前游戏）。三处构造点全对象初始化器零改（SphereHomePageViewModel.cs:89/GameSelectPageViewModel.cs:223/SphereHomePage.xaml.cs:68-70）。NoSecondCurrentGameGuardTests 三测全绿（G2/G3 init 后转绿）。

## T4 状态行（dev-ia4，15:55，部分完成）
T4|2026-10-11 15:55|out_ia4_23_green.txt(3/0) out_ia4_24_green.txt(3/0) out_ia4_21_22_green.txt(§2.1 10/1 §2.2 8/0)|§2.3 3/0 §2.4 3/0 §2.2 8/0 §2.1 10/1|卡点=§2.1 新测 GameId_Overloads_Reject_Null_AppId 红（Assert.Equal(1,nav.GlobalStackDepth) actual=0 @PageNavigationTests.cs:269，及 :271 期望 2 实际为 1）。根因=测试断言与既有契约冲突：PageNavigationService.Initialize 不推栈（同文件 Initialize_Places_First_Page_Without_Stack 已确立 BackStackDepth=0 契约），守卫本身 3 个 Assert.Throws 全通过。测试作者=gui-lead-v3（bug 归属制），已报 gui-lead-v3 请求授权单行修复（改 :269/:271 断言或改用 depthBefore 变量），待复。§2.2/§2.3/§2.4 绿证据齐。

## T4 完成状态行（dev-ia4，16:12）
T4|2026-10-11 16:12|out_ia4_23_green.txt(3/0) out_ia4_24_green.txt(3/0) out_ia4_21_22_green.txt(§2.1 11/0+§2.2 8/0) build_ia4_t5_fix_drv.txt(0-0)|§2.3 3/0 §2.4 3/0 §2.2 8/0 §2.1 11/0|无（卡点已解）。按 gui-lead-v3 15:57 授权（T1 先例=leader 自写测试断言 bug 归属）修 PageNavigationTests.cs GameId_Overloads：Initialize 后加 `var depthBefore=nav.GlobalStackDepth;`，三守卫后 `Assert.Equal(depthBefore, ...)`，SwapDirect(GameHub,440) 后 `Assert.Equal(depthBefore+1, ...)`（产品码不改=Initialize 不推栈是 M-IA1 契约）。修后重建 driver(build_ia4_t5_fix_drv.txt 0-0)→§2.1 ZZNavigation 11/0 全绿+§2.2 8/0，重写 out_ia4_21_22_green.txt 为终态合并绿证据。收队长 16:07 质量提醒：新测试跑红前 30 秒断言-vs-契约自审，后续遵守。

## T8 状态行（dev-ia4，16:33）
T8|2026-10-11 16:33|docs/process/wave_2.1/m_ia4_impl.md（七节）|四契约红绿 8 份+构建 0-0×2+七族 102/0|无。报告七节仿 m_ia3_impl.md：§1 变更清单 6 文件+归属表（T1–T8→owner dev-ia4+证据路径+gui-lead-v3 审核签名行，队长 15:29 裁决强制）；§2 双门证据（构建 0-0×2+四契约红绿明细表+七族回归表 102/0）；§3 跨域观察（三处自写测试断言-vs-契约 bug 组织注意+§2.3 _loadGameId/_sectionGameId 职责分离+MainShellVM 零触及）；§4 参数重标定（零新动画/时序参数）；§5 L 遗留（§2.2 广播侧归 sysfeat S1.3 等）；§6 日间门清单（切游戏在途取消用户端复测等 4 项）；§7 摘要数字。零变异码自检：grep MUTATION swdm2/src 无命中。全部 T1–T8 完成。

## T7 状态行（dev-ia4，16:28）
T7|2026-10-11 16:28|out_ia4_reg_ZZNavigation.txt(11/0) out_ia4_reg_DeadButton.txt(5/0) out_ia4_reg_HomeSphere.txt(16/0) out_ia4_reg_GameSelect.txt(8/0) out_ia4_reg_Smoke.txt(8/0) out_ia4_reg_Transition.txt(5/0) out_ia4_reg_Browse.txt(49/0) build_ia4_t7_drv.txt(0-0)|七族 102/0 零失败|无。driver 清后重建（build_ia4_t7_drv 0-0）→分批跑七族（族内按类分批，避免全量串跑挂起）：ZZNavigation 11（基线10+新1 GameId_Overloads）/DeadButton 5/HomeSphere 16/GameSelect 8/Smoke 8（含 GameSelectJourneySmokeTests 1）/Transition 5/Browse 49（基线45+§2.3 新 3+§2.2 新 1）=合计 102/0 零回归，口径与任务书预计完全一致。

## T6 状态行（dev-ia4，16:16）
T6|2026-10-11 16:16|build_ia4_t6_app.txt(0-0) build_ia4_t6_uite.txt(0-0)|清 bin+obj 全量重编 0-0×2|无。清 src\Swdm2.{Core,Steam,Downloads,App}+tests\{Swdm2.UiTests,UiTestsDriver} 的 bin/obj（nullable 增量假绿教训=全量重编 -warnaserror 才算绿），App 与 UiTests 两次全量构建均 0 警告 0 错误。
T5|2026-10-11 16:09|out_ia4_22_red.txt(3/5) build_ia4_t5_22_mut.txt(0-0) out_ia4_22_restore.txt(8/0) build_ia4_t5_22_rest.txt(0-0) out_ia4_21_red.txt(9/2) build_ia4_t5_21_mut.txt(0-0) out_ia4_21_restore.txt(10/1) build_ia4_t5_21_rest.txt(0-0)|§2.2 变异红 3/5 + §2.1 变异红 9/2 + 双还原绿/基线|无。§2.2 变异=EnsureSectionGame 恒返回 false（去失效丢弃分支）→ 5 测红（Invalidates_Stale_Cache/Invalidates_On_Game_Change/Idempotent_On_Same_Game/Discard_Keeps_Filter_Machinery_Alive/Stale_GameId_Entry 全 Assert.True 红）→ 立即逐字还原 → 重建 0-0 → 复跑 8/0 绿（out_ia4_22_restore.txt）。§2.1 变异=GoBack 去游戏栈优先（单栈化=全局栈优先，PageNavigationService.cs:153 一行）→ GoBack_Pops_Game_Stack_Before_Global_Stack 精确红（IsType 期望 DummyGameHubPage 实得 DummyLibraryPage）→ 立即逐字还原 → 重建 0-0 → 复跑 10/1（当时唯一红=GameId_Overloads 测试断言 bug，16:12 已授权修复转绿）。最终树零变异码（两处变异注释与代码均逐字还原，MUTATION 注释消失）。

## T1 验收登记（gui-lead-v3，15:46，队长 15:45 验收通过后补登）
- 证据四件：out_ia4_24_red2.txt（中间产物，两版本见下方时序）+ build_ia4_t1_uite.txt（15:33:01，0-0）+ build_ia4_t1_drv.txt（15:41:38，0-0，driver 重建刷 UiTests.dll 副本）+ out_ia4_24_t1.txt（15:41:42，终态 pass=1 fail=2）。
- 修复时序（谁改/何时/哪行）：G1 比较字符串 bug 诊断+授权=gui-lead-v3 15:37（本文件 T1 审核反馈段）；单行编辑执行=dev-ia4 15:37-15:38，文件 tests/Swdm2.UiTests/Tests/Guard/NoSecondCurrentGameGuardTests.cs，G1 循环 `hits.Add($"{type.FullName}.{m.Name}({memberType.Name})");` → `hits.Add($"{type.FullName}.{m.Name}");`；同文件另补 `using System.Runtime.CompilerServices;`（CompilerGeneratedAttribute，否则 CS0246）。重跑覆盖 out_ia4_24_red2.txt（15:38:05 pass=1 fail=2）→ 重建 driver → 终跑 out_ia4_24_t1.txt（15:41:42 pass=1 fail=2）。
- 审核签名：gui-lead-v3（T1 物证直读核对：G1 PASS，G2 红集合仅 [Swdm2.App.Ui.Pages.GameHubPage.GameId{set;}]，G3 红仅 GameHubPage.xaml.cs:32）。
- 队长验收：team-message-a4c2ebaa（15:45）T1 验收通过。

## 队长质量提醒传导（gui-lead-v3 转述 captain 16:07 令，16:10）
新测试跑红前必须做 30 秒断言-vs-契约自审：逐条对照 M-IA1/IA3 既有契约条款核对断言期望值（本里程碑已现三处自写测试断言与契约不符：G1 字符串后缀、§2.1 GlobalStackDepth、第三处同源）。红绿流程当场抓住=纪律有效，自审前置减少返还轮次。你我（leader 与 dev-ia4）写任何新断言前一起遵守。

## T2/T3 审核通过+§2.1 测试 bug 修复授权（gui-lead-v3，15:57；回复你 15:53 消息，send_message 寻址你仍 not found）
- T2 实读逐条核对通过（WorkshopBrowsePageViewModel.cs:243-313）：同游戏在途幂等 return（独立 _loadGameId 比对规避 EnsureSectionGame 改 _sectionGameId 的交互陷阱=设计正确）、入口 _loadCts?.Cancel()+新建、fetchToken 串联外部 ct、await 后双守卫 `token.IsCancellationRequested||_sectionGameId!=appId`、OCE catch 区分内部取消静默/外部取消"加载已取消"（优于设计）、finally `ReferenceEquals(_loadCts,cts)` 才置 IsLoading=false+Dispose linked、旧 if(IsLoading) return 已删。T3 `public AppId? GameId { get; init; }`（GameHubPage.xaml.cs:35）确认+三构造点零改。
- §2.1 测试 bug 授权（同 T1 先例=我自写测试断言错；产品码 PageNavigationService 不得改——Initialize 不推栈是 M-IA1 既定契约，Initialize_Places_First_Page_Without_Stack 已锁）：我实读 PageNavigationService.cs:216-231 SwapCore+:234 Initialize 确认：Initialize→GlobalStackDepth=0；SwapDirect(page,gameId,keepInStack=true)→推当前页入当前区域栈→+1。授权执行你建议的相对量修法（PageNavigationTests.cs GameId_Overloads_Reject_Null_AppId）：`var depthBefore = nav.GlobalStackDepth;`（Initialize 后）；三 Assert.Throws 后 `Assert.Equal(depthBefore, nav.GlobalStackDepth);`；SwapDirect(GameHub,AppId(440)) 后 `Assert.Equal(depthBefore + 1, nav.GlobalStackDepth);`。修后重建 driver 刷副本，§2.1 绿证据并入 out_ia4_21_22_green.txt 或单独 out_ia4_21_green.txt（你定，状态行注明）。T5 继续。

## 证据时序核准（gui-lead-v3，15:44，队长抽查口径对齐用）

out_ia4_24_red2.txt 有两个版本（同文件被覆盖）：
- 初版 15:35:49（5628B）：pass=0 fail=3——G1 红于测试端比较字符串 bug（hits 带 (类型) 后缀与白名单常量永不相等，非真违约），G2 红仅 [GameHubPage.GameId{set;}]（含两个编译器闭包类假阳性已由 IsCompilerGenerated 清除后的初版遗留），G3 红仅 GameHubPage.xaml.cs:32。
- 覆盖版 15:38:05（3886B，dev-ia4 应用 15:37 单行修复后重跑）：pass=1 fail=2——G1 PASS，G2 红仅 [Swdm2.App.Ui.Pages.GameHubPage.GameId{set;}],G3 红仅 GameHubPage.xaml.cs:32。
T1 终态证据=**out_ia4_24_t1.txt**（15:41:42，3886B，矩阵=覆盖版：pass=1 fail=2）。out_ia4_24_red2.txt=中间产物（已被覆盖，初版内容仅存于 gui-lead-v3 15:37 审核报告中），最终报告以 out_ia4_24_t1.txt 登记。谁做的：G1 修复单行编辑=dev-ia4 执行（gui-lead-v3 15:37 诊断+授权，属 gui-lead-v3 自写测试 bug 归属）；谁审的：gui-lead-v3。
