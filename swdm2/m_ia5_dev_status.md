# M-IA5 开发状态文件（溯源通道）

**里程碑**：M-IA5 全局区收敛 + 收尾（G-IA 信息架构重构里程碑 5）
**队长开工令**：team-message-89048120（2026-10-11 21:03）
**设计单**：swdm2/docs/process/wave_2.1/m_ia5_design.md（captain 21:45 批准，team-message-f3022e77）
**唯一实现 owner**：dev-ia5（gui-lead-v3 任命，spawn 提示词含「两级 leader 制组织与溯源纪律」原文+全套 M-IA4/M-IA5 纪律传导+队长四条追加条款）
**域 leader**：gui-lead-v3（协调/审核/红绿把关/构建纪律监督/锁仲裁/captain 汇报）
**心跳机制**：后台 sleep job(900s) 完成通知唤醒→声明存活+一句话进度/卡点→重挂 timer

## 队长四条追加条款（并入验收，实现期必须遵守）

1. **T2 死代码口径**：`NavigateToModDetail()` 无参重载（MainShellViewModel.cs:288-290 旅程 2 兜底）grep 全仓调用点——零调用点则一并删（同 M-IA3 compat 死参数收口纪律）；有调用点则留+落调用点证据于报告。
2. **T3 命令删除前全仓引用 grep**：`NavigateBrowseCommand`/`NavigateGameSelectCommand`/`NavigateModDetailCommand` 删除前 grep XAML+VM+tests 全部引用点，逐个处置（删或改指 GameHub 主路径，如空态链接 R12 类出口），零悬空引用证据落报告；枚举精确集断言 {Back,Home,Downloads,Library,Settings} 绿。
3. **§1.5 接口文件位置**：倾向独立文件 `IInFlightCancellation.cs`（App 域，PageBase/GameHubPage/VM 均可见）；PageBase.cs 同文件亦可——实现期定，报告注明选择理由（不影响验收）。
4. **T6 回归口径澄清**：零回归判据=既有七族 102/0 全绿（分批跑、状态行登记每批加总）；M-IA5 新测族（副标题 3/sweep/RunExit 双路径/顶栏枚举）单独全绿；终态基线=102+新增数，报告写终态数字与逐族分解。

## 基线与验收门（照设计单 §3，九条）

- 基线（M-IA4 终验后）：构建 0-0；Ui 七族 102/0（ZZNavigation 11/DeadButton 5/HomeSphere 16/GameSelect 8/Smoke 8/Transition 5/Browse 49）；Construction 7/7；core 124/0、Steam 360/0、Downloads 131/0（抽查口径不得回归）。HEAD=925d0d9，约 66 文件未 commit（本里程碑不 commit，归 captain 统一窗口）。
- 五项各 ≥1 条"失败-前/通过-后"红绿证据（行为级红先于实现，变异红截真后立即还原零残留）；构建 0-0×2（清 bin+obj 全量 `-warnaserror -p:NuGetAudit=false -nowarn:NU1900`）；driver 重建刷 UiTests.dll 副本后回归；gui e2e 新主旅程串联草稿（g_ia_plan §7）跑通+DeadButton/Sweep 全绿+R16/D-10 冲突消解证据；GUI 外观几何量化+用户端复测兜底（读图失效）；30 秒断言-vs-契约自审；白名单不许私扩（新增违约先报 captain 裁决）；变异零残留 grep 复核；qa Q-IA 红灯=M-IA5 收口后解除。

## 任务状态行（每任务一行：T号|时间戳|证据名|pass/fail|卡点）

**暂停令（2026-10-12 15:23 · gui-lead-v4 落盘）**：来源=用户令 m00666（captain team-message-3e3f852a 转达）「暂时停止开发」，发布路径冻结。**停止点=T3 收尾到一致点即止**：E2EJourneyRealInputTests 改道完成（已达成 15:01:48）+FlaUI 族级回归绿（含 Smoke 批 2 红处置转绿）+R10 复审表落地。**挂起链=Phase B-F 全部未开**：T4 死钮 sweep / T5 RunExit 级取消 / T6 driver 重建+七族 102/0 / T7 清 bin+obj 0-0×2 / T8 报告 m_ia5_impl.md——恢复时 captain→leader→subagent 链重开。**向下传导（读板协作模式）→ dev-ia5b(42e9e1b8)**：T3 收尾完成后停工，不开新任务，心跳保持，不 commit（归 captain 统一窗口）。附两答（不影响开发）：demo/ 保持回库不动；5f622b7 继续本地未 push。

**关机行（2026-10-12 15:32 · gui-lead-v4 落盘）**：来源=用户例外令（captain team-message-cf0be491 转达）「停止开发后直接关机，一次例外」——暂停令的「T3 收尾到一致点」边界作废，**立即全停**。停止点=**M-IA5 T3 改道进行中**：11/11 文件改道完成（E2EJourneyRealInputTests 15:01:48 收尾）；族级回归 Shell 3/0 绿 + Smoke 6/2→r2 7/1，**剩 1 红=DownloadJourneySmoke:57 NotNull 已定性环境依赖**（代理 127.0.0.1:7897 关闭→steamcommunity 不可达→浏览条目未物料化→NavigateToModDetail 依 ENV-DOWNGRADE 契约返回 null；:57 断言未按同族降级口径对齐=改道中间态，非产品回归）；R10 复审表未落、T3 状态行未落、余族（GameSelect/ZZ/DeadButton/HomeSphere/Transition/Browse)未跑=T3 未收尾（按例外令不再收尾）。挂起链=Phase B-F 未开（同暂停令）。不 commit（归 captain 关机存档统一处理）。心跳停。续作指针（下次开机）=本状态文件+m_ia5_design.md+handoff/handoff-20261012-133241.md；恢复时 captain→leader→subagent 链重开，T3 收尾口径=剩红断言对齐 ENV-DOWNGRADE+余族回归+R10 表。

**dev-ia5b 停工回执（2026-10-12 15:42 · owner=42e9e1b8）**：15:32 关机例外令经记忆通道 ~15:41 到达本会话→即刻全停（心跳 bash-36 已 kill；不再构建/测试/改码/收尾；不 commit）。增量如实声明：①批 1-4 族级回归（15:2x-15:35，令前）=Shell 3/0+Smoke r2 7/1+Browse 49/0+ModDetail 18/1+Feature 3/1+Sweep 1/0+GameSelect 8/0，均落 out_ia5_t3_green_*.txt；②15:39-15:40 两处 ENV-DOWNGRADE 降级门编辑（DownloadJourneySmokeTests.cs:57+ModDetailStickyDownloadButtonTests.cs:43）与关机行并发落盘，留盘不撤=恰为续作指针「剩红断言对齐 ENV-DOWNGRADE」方向（下次直接复跑核验）；③红定性：SteamGuardDialogFeatureTests P1_23=预存环境嫌疑（零被删 id 引用+零顶栏交互+未在七族基线，未改其文件）；Browse ErrorBanner 文本含 NotSupportedException（CollectionView 跨线程）=浏览错误路径二次缺陷观察（非 T3 范围，已报 leader）。T3 未收尾状态同关机行（R10 表未落、余族未跑、T3 状态行未落）。T2 已签 pass。


T1|2026-10-11 22:43|out_ia5_t1_red.txt(行为级红4红0绿=恒常量桩）+out_ia5_t1_mut2.txt(fallback变异红2)+out_ia5_t1_mut3.txt(默认筛选变异红1)+out_ia5_t1_green.txt(T1新族4/0+Downloads族10/0零回归）+build_ia5_t1_red/green.txt(构建0-0)|pass 4/0新族+10/0回归；变异零残留grep通过；几何量化断言两行竖排不溢出不重叠|无卡点。几何测要点：XamlReader.Parse路径DataTemplate隐式键=DataTemplateKey需枚举兜底；driver STA无Dispatcher帧→绑定传输需DataBind优先级Invoke flush（测试内封装FlushDataBind)

T2|2026-10-12 13:57|build_ia5_t2_red.txt(红基线构建0-0,8.6s)+out_ia5_t2_red.txt(行为级红2+既有pass1:TopBar_Button_Set_Is_Exact_Contract_Five=契约5集{Back,Home,Downloads,Library,Settings}vs实际8钮红;TopBar_Five_Buttons_Each_Have_Live_Command_Binding_And_Content=5vs8红;Detail_Link_Browse_Item_To_ModDetail_Still_Reacheable=详情链存活pass)+out_ia5_t2_grep.txt(队长追加条款1/2全仓引用点处置证据)+FAIL-SHOT png×2落TestArtifacts|fail(实现前行为级红=设计单红绿契约预期红,非回归)|无卡点。本红行由续作314d2dea按leader 14:42派单追登；leader 14:40裁定本表终态登记归owner 42e9e1b8改道完成后,若owner追登以owner为准

T2|2026-10-12 14:44|build_ia5_t2_green.txt(清bin+obj全量重编0-0,-warnaserror+-p:NuGetAudit=false -nowarn:NU1900双保险,5.2s,exit0)+out_ia5_t2_green.txt(UiTestsDriver过滤跑TopBarContractTests 3/0:契约五集绿+五钮活命令绿+DETAIL链绿,exit0,3300ms)+grep复核(三命令NavigateModDetailCommand/NavigateBrowseCommand/NavigateGameSelectCommand代码与XAML零引用=仅MainShellViewModel.cs:72注释提及;NavigateToModDetail()无参重载零残留=带参重载在位@284声明+@125-126调用传真实id)|pass 3/0新族;构建0-0;三命令+无参重载零残留复核通过|并发碰撞已报leader:14:33:52 UiTestHelpers.cs缺using FlaUI.Core.Tools致7×CS0103=改道中间态,续作机械级单行补齐解锁构建门(leader 14:40裁定=可回滚不追究);42e9e1b8 14:33-14:38复活确认正执行T3改道(P0MainJourneySmokeTests.cs已改道,改道表余9文件在途);T3 FlaUI族回归未跑=归owner 42e9e1b8

## 审核签名

（gui-lead-v3 逐任务物证审核后追加）

**继任记录**：gui-lead-v3 于 2026-10-11 23:01 触发标准交接程序条件①（billed 481K>460288，compress 502 auto-review 不可恢复，重试只让基线更差）归档，不再派单不改码；captain 批准 gui-lead-v4 继任（2026-10-11 23:04 接手）。前任实现 owner dev-ia5（b296ef35）跨会话不可消息寻址（captain 与 leader 均 not found）=失联确认；被动信号核查 23:06=out_ia5_* 仅 T1 四份（22:27–22:43），无 T2 起新文件。新实现 owner=dev-ia5b（gui-lead-v4 任命，从 T2 接续，spawn 提示词含两级 leader 制原文+全套构建纪律+队长四追加条款+T1 两 driver 坑+溯源通道写法+心跳传导+禁再 spawn 下级）。

**T1 复核签名（gui-lead-v4 · 2026-10-11 23:07）**：六份证据逐字复核通过。out_ia5_t1_red.txt=行为级红 4/0（恒常量桩"游戏名"：Expected "Garry's Mod"/"AppId 999999" Actual "游戏名"）；out_ia5_t1_mut2.txt=去 fallback 变异红 2（Expected "AppId 999999" Actual "未知游戏"）；out_ia5_t1_mut3.txt=默认筛选改非空种子变异红 1（Expected 两行 Actual []）；out_ia5_t1_green.txt=14/0（DownloadRowSubtitleTests 新 4+DownloadsPageIdmViewModelTests 10 零回归）；build_ia5_t1_red/green.txt 各 0 警告 0 错误。变异零残留源码复核通过：DownloadTaskRowViewModel.cs:114-115 别名解析+`$"AppId {task.AppId.Value}"` fallback 完整；DownloadsPageViewModel.cs:101-107 `category is null || category.Matches(row)` 全量筛在位（无非空种子）；DownloadsPage.xaml:29-30 副标题 TextBlock AutomationId=Downloads_TaskList_Item_GameName 在位。队长 captain 23:0x 已直读六份复核通过。**T1 状态=确认 pass，无遗留。**

**T2 复核签名（gui-lead-v4 · 2026-10-12 14:59）**：T2 证据链（owner=dev-ia5b/42e9e1b8 主作 + 续作 314d2dea 补齐构建门与追登）逐项复核通过：①out_ia5_t2_red.txt=行为级红 2（契约精确集 {Back,Home,Downloads,Library,Settings} vs 实际 8 钮；5 vs 8 活命令计数）+既有 pass 1（DETAIL 链存活预检）——红先于实现、断言即契约，非回归；②build_ia5_t2_green.txt=清 bin+obj 24 目录全量重编 0 警告 0 错误（-warnaserror+NU1900 双保险，5.21s）；③out_ia5_t2_green.txt=TopBarContractTests 3/0（契约五集绿+五钮活命令绿+DETAIL 链绿，红 2 全转绿、既有 pass 保持）；④追加 1/2 全仓引用点证据（out_ia5_t2_grep.txt）成立——NavigateToModDetail() 无参重载零调用点→删，三命令删前引用点全清单+改道表；⑤零残留 leader 独立 grep 复核通过（三命令+无参重载 src/tests 零引用，唯一命中=MainShellViewModel.cs:72 迁移标记注释=历史文档性质不动）。并发处置留痕：续作机械级单行 using 补丁（FlaUI.Core.Tools）解锁构建门=14:40 裁定可回滚不追究，构建绿已含编译验证。**T2 状态=确认 pass。** T3（顶栏 8→5+11 文件改道+R10 复审表+FlaUI 族级回归绿）在途=owner 42e9e1b8，完成后再签。

关机存档 2026-10-11 23:15｜gui-lead-v4 继任接手状态=接手第一步全部完成：实读 m_ia5_dev_status.md+m_ia5_design.md 全文（g_ia_plan/m_ia4_impl 摘要级）；T1 六份证据逐字复核通过（行为级红 4/0+变异红 2+变异红 1+绿 14/0+构建 0-0×2）并已在审核签名段补 gui-lead-v4 签名行+继任记录；dev-ia5(b296ef35）失联确认（被动信号核查无新 out_ia5_*）。已派 dev-ia5b（会话内 subagent 03bbaa18，T2 接续）——关机令到达后终至被三通道拒绝（job_kill=unknown job / send_message=active teammate not found / interrupt_agent=Team Lead only），盘面核查=23:08 后零产品/测试码改动、无 out_ia5_t2*/build_ia5_t2* 文件，**T2 未开、dev-ia5b 零产出**；若 03bbaa18 后续仍有动作，leader 侧通道已尽，需 captain 侧 interrupt 终止。按关机令不再派 dev、不改产品码、不做续命尝试。

**复工记录（2026-10-12 13:29）**：captain team-message-58fbe6ca 传达用户归来令「继续」，昨夜 23:15 关机停工令（team-message-0e6c79c4）解除。gui-lead-v4 复核盘面真值：状态文件/证据文件昨夜 23:17 后零变化（仅 T1 六份），HEAD=5f622b7，隔夜零代码改动，构建锁空闲，T2 从未开。任命新实现 owner=**dev-ia5b**（会话内 subagent `42e9e1b8-1933-4161-96d4-e0ef842a6195`，fresh 会话；平台事实=spawn_teammate 仅 Team Lead 可用且 captain 纪律禁其派开发→实现通道走会话内 subagent，同 v3 的 dev-ia5 模式；spawn 提示词含两级 leader 制原文+全套构建纪律+队长四追加条款+T1 两 driver 坑 [DataTemplateKey/FlushDataBind]+溯源通道写法+心跳传导+禁再 spawn 下级需先报批准）。本阶段范围=T2+T3 合并构建（设计单明示），完成后 leader 物证审核再续开 T4-T8。平台风险知会：会话内 subagent 三通道（job_kill=unknown job / send_message=not found / interrupt_agent=Team Lead only）leader 侧均不可控——子代理若失控需 captain 侧 interrupt；子代理存活依赖父会话存活（昨夜 03bbaa18 教训）→gui-lead-v4 心跳 bash-1（1000s）**常挂不 kill**。

**心跳记录（2026-10-12 14:40 · leader 裁定段）**：①42e9e1b8 **活跃确认**——14:33:52 写 UiTestHelpers.cs（新增统一改道 helper NavigateToWorkshopBrowse）+14:38:22 写 P0MainJourneySmokeTests.cs（314d2dea 14:38:27 探针前 5 秒）；前判"14:01 后停滞"**作废**（误差来源=leader 未知 T3 真实范围）。②**T3 真实范围更正**：out_ia5_t2_grep.txt 载明=删三钮三命令后 11 个 FlaUI 测试文件对已删 AutomationId 的引用逐个改道（ButtonSweepDesktopTests:46-51 删 3 行 / P0MainJourneySmokeTests:61 改五钮精确集+111/114/181-185 改 GameHub 路径 / GameSelectJourneySmoke / DownloadJourneySmoke / DownloadMainJourneyP0 / DownloadRowExperience:56,212 / BrowseItemActionsDesktop:44,88,132 / BrowseRealSourceJourney:58 / ModDetailSticky:41 / E2EJourneyRealInput:212）+统一 helper=UiTestHelpers.NavigateToWorkshopBrowse——14:01 后的持续工作=改道实现，7×CS0103 `Retry`（∈FlaUI.Core.Tools，using 块缺引用）=改道中间态。③**单 owner 裁定=42e9e1b8**（改道表 11 文件逻辑归它；纪律④）。314d2dea 转辅助轨道：leader 侧 send_message 不可达（"active teammate not found"实测复证）→若它已执行 using 补丁=机械级单行可回滚不追究，但**禁止再写任何产品/测试码、禁止写 out_/build_ 证据文件**；本职=构建门探测（清 bin+obj 重编，失败即报，不改码）。④证据写盘碰撞风险：两子代理均可能触 out_ia5_t2_green.txt，leader 审核以内容一致性+mtime 双源甄别。⑤状态行未补登=遗留（13:57 红行待追登），待 owner 改道完成后一并追登。leader 心跳 bash-27 待命至 ~14:55 复查。

**心跳记录（2026-10-12 14:42）**：dev-ia5b（42e9e1b8）13:51–14:01 产出真实：out_ia5_t2_grep.txt（三命令+无参重载全仓 grep 证据）/build_ia5_t2_red.txt（8.6s 0-0）/out_ia5_t2_red.txt 行为级红 2+既有行为 pass 1（精确契约集 {Back,Home,Downloads,Library,Settings} vs 实际 8 钮；5 vs 8 计数；Detail 路径既有行为 1 pass）+FAIL-SHOT png 落 TestArtifacts；git diff 实现已落地（MainWindow.xaml 15 行+MainShellViewModel.cs 29 行=三钮三命令+无参重载移除）。**14:01 后 16 分钟盘面零新产出（无 green 构建/测试/状态行）=疑似停滞**（leader 会话内时钟估算曾误报 41 分钟，已按系统采样时钟修正=14:01→14:17 实测 16 分钟）：无挂起 dotnet/testhost 进程、无构建在跑、无代码动笔、状态文件零新行。leader 侧 send_message 通道昨夜实测不可达会话内子代理→派续作子代理 **314d2dea-42b4-439f-8010-e201a9d7e060**（fresh，收紧范围=清 bin+obj 全量重编 0-0 落 build_ia5_t2_green.txt+跑 TopBarContractTests 绿+DETAIL 回归落 out_ia5_t2_green.txt+补登 13:57 红状态行+grep 零残留复核）。并发风险知会：若 42e9e1b8 复活将与 314d2dea 并发触同文件，以盘面证据 mtime 甄别。leader 心跳 bash-10 常挂。
