# M-IA3 任务书 · 分区页 GameId 参数化（IA 重构里程碑 3）

状态：**计划/任务书 —— 待 captain 评审批准 + sysfeat A3 csproj 互斥解除后方可派 subagent 动产品码**（计划先行纪律）。
所属：g_ia_plan.md §3 里程碑 3；前置 M-IA1（双栈导航，已交付 m_ia1_impl.md）/ M-IA2（L0 选择入口接线，已交付 m_ia2_impl.md）。
编写：gui-lead-v2，2026-10-11 04:0x。

## 1. 目标（来自 g_ia_plan §3 M-IA3 + §2.2）

1. **GameHubPage 主体**：ContentControl + 分区按钮组（抉择 B）。分区=工坊 / 新闻 / 价格；工坊分区接现有 WorkshopBrowsePage 内容，新闻/价格分区**先挂占位**（真内容属 G-新闻/G-价格任务，不在此里程碑实现真实页面）。
2. **WorkshopBrowsePage 显式参数化**：由 DefaultGameService 隐式读取改为 GameId 显式传入（落点=构造 factory 与 VM Load 入口；配合 §2.4 NoSecondCurrentGame——GameId 只作参数传递，GUI 层不自持第二份当前游戏）。
3. **分区缓存失效守卫**（§2.2）：分区页 VM（WorkshopBrowsePageViewModel 及占位分区 VM）在进入时守卫：VM 持有 GameId ≠ 当前会话 GameId ⇒ 丢弃缓存重载。core CurrentGameContext(C3 已交付）不可变快照 gui 只读订阅；变更事件广播归 sysfeat（S1.3），本里程碑只做订阅侧。
4. **Construction 校验**：无 GameId 的分区页构造被拒（编译期+运行期断言）。
5. **compat 死参数收口**（L-IA2-2）：M-IA2 保留的 `navigateToDetail` compat 死参数删除，GameSelectPageViewModel 直链 GameHubPage。

## 2. L 遗留五项（captain 认可并入本任务书）

- L-IA2-1 GameHub 分区按钮组+ContentControl → **本里程碑主实现**。
- L-IA2-2 compat 死参数收口 → 本里程碑（§1.5）。
- L-IA2-3 R12 六处偏差正式修复（thumb_3channel_spec.md D1-D11 条款）→ 本里程碑在 WorkshopBrowsePage 参数化时**顺带核对落点**，正式修复属 G-R02 实施任务（R12 日间截图+三通道独立任务，时序 captain 定）。
- L-IA2-4 R15 全链参数日间重标定（含 HomeReturn 未接线）→ **日间门**（10-11 上午窗，等级 3 读图+等级 5 几何量化），夜间只做接线骨架不动参数（经验值 110/30ms 保留）。
- L-IA2-5 R14 悬停预览态读图复核 → 日间门（等级 3，qa 两重截同批）。

## 3. 验收判据（夜间门=交付即跑；日间门=10-11 上午窗）

夜间门：
- 构建 0 警告 0 错误（`-warnaserror`，swdm2/build_m5_ia3.log 留证；NU1900 双保险参数 `-p:NuGetAudit=false -nowarn:NU1900` 必带）。
- UiTestsDriver 六族全绿不回归：ZZNavigation 10/0、DeadButton 2/0（死钮三路径红线）、HomeSphere 16/0、GameSelect 8/0（compat 收口后更新）、Smoke 8/0（分区切换旅程更新）、Transition 5/0；**Browse 族现有测试更新后绿**（Browse 33 测基线，R4 SortCombo 空壳独立任务不在此修）。
- Construction 守卫测试：无 GameId 分区页构造被拒（红绿一条）。
- 交付报告 m_ia3_impl.md（七节同 M-IA2：变更清单/双门证据/跨域观察/参数重标定方案/L 遗留/日间门清单/摘要数字）。

日间门（10-11 上午窗，gui-lead-v2 协调）：
- 分区切换 0 步达工坊：读图（等级 3，提示词含"真实地客观地判断美观性；写出改进方向"，失败截图入 swdm2/docs/process/sweep_2.1/unread/）+ 物理输入（等级 4，鼠标点贴图+回车各 3 次，真实键鼠）。
- R15 几何量化（等级 5，t=0/250/550/800 四帧量缩放比）+ 参数重标定方案落地。

## 4. 硬约束（captain 批准条款）

- **csproj 级构建互斥**：MainShellViewModel 与 sysfeat A3 的 DownloadTaskRowViewModel/ViewModelBase 同处 Swdm2.App 程序集 → M-IA3 动产品码期间**不得与 sysfeat A3 同时存在在制未构建文件**。互斥解除信号=对方 0-0+mtime 稳定≥5min；对方构建在飞则本方冻结（写盘证据优先于时间窗的存活判据同 b12）。
- **MainShellViewModel 冻结依赖**：MainShellVM:232 `new CommunityWorkshopBrowseSource(AppHost.HttpFactory)` 的 SN-13 CS7036 前提链——触及该行**必须先查** sn13_contract_draft.md §8（sysfeat 会签名：Q1 共享单例缓存/Q2 NoOp 四件套蒸汽域自建等）；MainShellVM 解冻时机依赖 sysfeat A3/A2 节奏，跨域对账点报 captain 转发，不得私改 MainShellVM。
- 禁碰域：Ui/Controls（M5 终态 SwdmFluentEase/SwdmFluentWithInitialEase/SwdmOutBackEase+Overshoot）、core/Steam 原语（跨域经 captain）。
- 只写不 commit（commit 由 captain 统一处置）。

## 5. 环境坑（全部实测，照做）

- SP-2：xunit StaFact 2.1.7 只有 WpfFact/WpfTheory；测试=[WpfFact]+方法内联用例数组循环。
- SP-ia1：UiTestsDriver STA 不泵 Dispatcher 帧→enterTimer 不 tick→_navigating 永真吞后续 Navigate→多步栈构建测试一律 SwapDirect、Navigate 每测至多一次。
- SP-3：TMP/TEMP=%CD%\.dtmp 重定向（env SWDM2_TEST_TMP→工作区 .dtmp\ui-scratch；TestScratch.cs 已固化）。
- 输出捕获：pwsh 工具本体 `& dotnet 2>&1 | Out-String`+`Set-Content -Encoding Unicode`+绝对路径（cmd /c 重定向三连丢输出；bash 工具内嵌 `pwsh -Command` 的 PATH 无 pwsh=立即 exit 1；bash 含 `&` 的 cmd /c 链被 PS 解析器截断）。
- grep 30s 超时（IO 忙）换 Get-ChildItem/Select-String；读证据文件用 PS Get-Content -Encoding Unicode（UTF-16 mojibake 可辨数值）。
- NU1900 假败：Rebuild 清 obj 丢审计缓存→双保险参数必带（增量不触发）。
- 串行构建锁 XD5：写盘前查无构建在飞（查锁或近 2 分钟 build_*.txt 时间戳），有则冻结本批次编辑。
- 0-0 门（clean 或增量均 0 警告 0 错误）；禁 --no-build；CS0246 假阳性第一嫌疑=wpftmp/bin/obj 陈旧缓存 rmdir 重建；新测试仅 [Fact]/[Theory]+InlineData。
- 休眠斩杀对策：分节增量落盘（每完成一节即写盘+构建），交付报告先落盘再发摘要。
- 自检循环：pwsh 工具本体挂 900-1200s timer，唤醒即声明存活+一句话进度/卡点并重挂；禁止 task_board_schedule 心跳。

## 6. 派单时序

1. sysfeat A3 互斥解除（0-0+mtime 稳定≥5min 监测，gui-lead-v2 侧探针三件套：目标文件 mtime+近 N 分钟全树写盘扫描排除 bin/obj+Get-Process dotnet StartTime/CPU）。
2. captain 评审批准本任务书。
3. 派 gui-ia3-impl subagent（prompt=本任务书全量+M-IA1/M-IA2 交付报告路径+m_ia2_impl.md L 遗留五项）。
4. 交付后 leader 逐族实读复核（六日志+产品码锚点）→报 captain。

## 7. leader 回执（2026-10-11 05:05，对开工第一报的答复）

**①MainShellVM 对 M-IA3 已解冻**。实读证据：A3 终门报告 `swdm2\docs\process\wave_2.1\a3_sysfeat_deadbutton_report.md` 7715B@04:55:18 已落盘=按 captain 互斥解除口径（d9b51fe4：解除=A3 终门报告落盘 或 sysfeat 明确"A3 不再动 App 文件"二者之一）**信号①成立**。旁证：MainShellViewModel.cs 16599B mtime 02:04:38 稳定 3h；ViewModelBase.cs 04:11:46 / DownloadTaskRowViewModel.cs 03:51:56 稳定≥46min；App 树近 10min 零写入（排除 bin/obj）；A3 改动坐实 4 文件已全部稳定。

**②sysfeat A2 会再动 MainShellVM:232**（SN-13 §8 会签裁定=A2 批次显式传四件套），csproj 级互斥撞车风险真实存在。处置条款：
- 你先做无争议部分（GameHubPage 主体+占位分区页+VM 守卫机制+测试族）——开工第一报已声明此执行路径，**批复认可**。
- **MainShellVM 两处触及点（:110 navigateToDetail 死参数 + :116-144 browse 装配链）暂缓**：等 sysfeat A2 对 MainShellVM 的编辑落地并 0-0+mtime 稳定≥5min 后你再接手；或 captain 明确 A2 不再动 MainShellVM。期间若探针发现 MainShellVM mtime 再动，立即停手该两处并报 leader（csproj 级互斥冻结条款再生效）。
- compat 死参数收口（清单第⑤项）=MainShellVM 两处触及点之一，同条暂缓；收口前 GameSelectPageViewModel 保持现状，勿做半收口。

计划落点清单六项批复：照单执行（①RadioButton 三钮+ContentControl 分区宿主，分区切换 0 步=纯 Content 切换不导航=契约主路径 2 步达工坊，默认工坊分区 ✓；②占位分区页 PageBase 派生诚实占位"即将推出"不写真页面 ✓=G-新闻/G-价格域边界守住；③VM GameId 参数化持有+缓存失效守卫 ✓；④Construction 双期守卫 ✓；⑤按上条暂缓；⑥测试族夜间门+Construction 红绿一条+Browse 33 基线+Smoke/GameSelect compat 收口后更新）。

执行纪律重申：每节落盘即构建 0-0；写盘前复查 App 树近期写入（排除 bin/obj）+build_*.txt 近 2 分钟无在飞。交付先落盘 `m_ia3_impl.md` 七节再发摘要。平台事实知悉：leader 无法中途寻址在跑 subagent（send_message "active teammate not found"），本节即文件通道回执，读入后照此执行。
