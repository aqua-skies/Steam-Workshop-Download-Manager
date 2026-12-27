# SWDM 测试与发布门域 · 接手报告 + 2.1 计划草案

- **域**：bug 测试与发布门（qa-lead）
- **交接日期**：2026-10-08（夜间接手，disciplined 夜间口径）
- **上游交接**：`docs/HANDOVER_NEXT_AI.md`（第二部分工程地图 + §3 构建/发布事实）
- **raw 证据目录**：`swdm2/docs/process/takeover_2.1/raw/`
- **状态**：交付完成（2026-10-08 23:10）。基线逐条确认（§二）+发布门步①②复检通过（§三）；raw 22 份证据落盘。

---

## 一、领域范围与边界（接手确认）

- **唯一负责**：`swdm2/tests/Swdm2.UiTests/{E2E/,Sweep/,Smoke/,Calibration/}`、`swdm2/tests/UiTestsDriver/**`、发布门执行（clean+warnaserror 0-0+全量回归两轮绿+桌面启动存活+讨论组三原则评审）、Velopack 打包验证、版本三同步检查（csproj 单一事实源 `Directory.Build.props`+CHANGELOG+git tag）、全量回归的组织执行与门判定。
- **禁碰**：所有 `src/`（产品代码零接触）、其他 tests 子目录（各域单测）、docs 其他文件。bug 归属制：发现 bug 交回开发该域的成员修，qa 域不修 bug。
- **组织模式**：qa-lead 只领导（任命/分工/指导/汇总/报告/门判定），测试执行一律 subagent。

---

## 二、基线复测：真实数字 vs 交接声明

声明基线（HANDOVER §5/§9）：Core 72/0 + Downloads 84/0 + Steam 174/0 + Ui 逻辑层全绿（2.0.2 两轮全量回归口径）。

| 驱动 | 交接声明 | 本夜实测（SP-3 驱动，干净串行+TMP 工作区化） | 判定 |
|---|---|---|---|
| CoreTestsDriver | 72/0 | **72/0/0**（1016ms；首跑 60/12 全为 `%LOCALAPPDATA%\Temp\swdm2_*` UnauthorizedAccess=环境假红，TMP 工作区化后全绿） | **一致** |
| DownloadsTestsDriver | 84/0 | **84/0/0**（27282ms） | **一致**（并行观测 74/10 的 9×UA+1×断言级联在干净串行下全部解除，未复现） |
| SteamTestsDriver | 174/0（昼间全量） | **174/0/0**（42139ms，全量含 Online/Real 命名类一并执行且全过，无 timeout/WinSock/429/403/socket 失败） | **一致**（Online 夜间亦绿=本夜代理出口可用；白天全量对照可选非必需） |
| UiTestsDriver 逻辑子集 | 逻辑层全绿 | **15 前缀合计 161/0/0**（逐组见下） | **一致**（交叉吻合：ui_homesphere 15/0=t71、ui_moddetail 19/0=t70） |

Ui 逐前缀明细（pass/fail/skip）：ui_connectivity 5/0/0 · ui_logging 4/0/0 · ui_animation 18/0/0 · ui_browse 29/0/0 · ui_controls 10/0/0 · ui_deadbutton 2/0/0 · ui_downloads 10/0/0 · ui_gameselect 8/0/0 · ui_homesphere 15/0/0 · ui_library 10/0/0 · ui_moddetail 19/0/0 · ui_settings 10/0/0 · ui_themes 13/0/0 · ui_transition 2/0/0 · ui_updates 6/0/0

有意排除（夜间禁或环境门，未跑）：E2E/Smoke/Sweep/Calibration/Feature/ZZChrome/ZZNavigation 命名空间 + Desktop/Journey 类。

**本夜两次环境机制实测（影响一切后续运行口径）**：
1. **bash 工具实际经 PowerShell 5.1 执行**：`&&` 语句分隔符非法（PS 层 AmpersandNotAllowed）；多命令须 `;` 或分次调用。
2. **重定向必须包在 `cmd /c "... > out.txt 2>&1"` 引号内**：否则 PS 级重定向把输出写成 UTF-16，read 工具判 binary（core.txt 即此状，数字仍可用 `Get-Content` 读出）。正确形式：`cmd /c "set TMP=%CD%\.dtmp & set TEMP=%CD%\.dtmp & dotnet run --project tests/X > docs\process\takeover_2.1\raw\out.txt 2>&1"`。

### 2.1 夜间受限制项清单（白天补跑计划）

| 项 | 夜间禁因 | 白天口径 |
|---|---|---|
| FlaUI/UIA/E2E 全量（七通链） | 无交互桌面，UIA 树遍历无限阻塞；沙箱前台锁吞物理输入 | 用户在场桌面会话，真鼠标键盘实跑 E2EJourneyRealInputTests |
| button_sweep（217 元素/8 页） | 同前台锁+UIA 树转储需真实桌面 | InvokePattern 命令链+DumpTree 8 页清点（`tests/Swdm2.UiTests/Tests/Sweep/ButtonSweepDesktopTests.cs` 在位） |
| 桌面启动存活 | 沙箱无双桌面（WPF 无消息泵） | 启动+≥10min Responding=True 挂机 |
| Online 测试族（Steam/Downloads/Browse Online 子集） | 夜网连接熔断风险（fake-IP 代理出口夜挂） | **本次夜间实测全过**（Steam 174/0 含 Online，42139ms 无挂）=本夜代理出口可用；白天全量对照为可选加强（非必需；经验复验：夜间熔断非必然，取决于代理状态） |
| Velopack 静默装 | 沙箱 ACL 漂移（os error 5 不稳定） | ASCII 路径（C:\swdmpack 类）`/S` 静默+验证 `%LOCALAPPDATA%\Swdm2\current` 版本+启动存活 |

**讨论组**：三原则评审对 2.1 新增功能范围需重开（2.0.2 为收口评审 3/3 PASS：精简=仅 e2e 修复不加新功能）。

---

## 三、发布门流程现状评估（2.0.2 归档 + 本次接手核验）

发布门五步=clean+warnaserror 0-0 + 全量回归两轮绿 + 桌面启动存活 + 讨论组三原则 + 版本三同步。

| 步 | 现状 | 证据 | 残余风险 |
|---|---|---|---|
| ①clean+build -warnaserror 0-0 | **复检通过（本次接手，qa-buildgate-C）** | 两轮 clean+`build Swdm2.sln -c Release -warnaserror`：R1 0 警告 0 错误（7.26s）/ R2 0 警告 0 错误（3.96s），10 项目全量重编（raw\build_release_1/2.txt）；与 2.0.2 归档记载一致 | `build_check.txt`（sysfeat Debug 增量 11.48s）仅旁证；本次 clean Release 双跑为正式门证据 |
| ②全量回归两轮绿 | **复检通过（本次接手）** | Core 72/0+Downloads 84/0+Steam 174/0（含 Online 夜间全过）+Ui 逻辑层 15 前缀 161/0/0，干净串行+TMP 工作区化（raw 18 份，见 §2） | 夜网降级：Online 族夜网挂=白天补；ZZ 三族环境门不计入口径 |
| ③桌面启动存活 | 已证 | Portable 实测 ASCII 路径 C:\swdmpack，FileVersion 2.0.2.0，Responding=True（v2.0.0 教训：测试绿但桌面崩，故此步强制） | 沙箱无双桌面限制 Setup 静默装路径 |
| ④讨论组三原则 | 已证 | 2.0.2 范围评审 3/3 PASS（arch/visual/qa） | 2.1 新增功能需重开评审，范围蔓延风险 |
| ⑤版本三同步 | 已证（本次盘点复核） | `Directory.Build.props`（csproj 无版本字段=设计，单一事实源）Version=2.0.2/AssemblyVersion=2.0.2.0/FileVersion=2.0.2.0；CHANGELOG 顶条 [2.0.2]·2026-10-08；tag v2.0.2→0fe2624；HEAD=origin/main=925d0d9 | 本地缺 v2.0.1 tag（远端齐，白天 `git fetch --tags` 补，非阻塞）；2.1 收口注意 props 一处+CHANGELOG+tag 三处同步 |

**版本三同步判定：2.0.2 三同步成立。** 工作区 tracked wip=0；untracked 全非产品代码（build_check.txt/dlk_baseline_out.txt=并行任务产物/sphere 截图/takeover_2.1 raw）。

---

## 四、遗留问题

1. **E2E 七通一拦 · 唯一拦=沙箱 ACL 环境门（非产品 bug）**：STEP5 下载未完成=steamcmd 部署被 DSH 沙箱驱动进程 %APPDATA% 只写 ACL 拒（显式终态 UnauthorizedAccessException，app 已诚实报错+精确原因）。证据链：①`%APPDATA%\SWDM\steamcmd` 根从未创建+bootstrap_log 10-04 16:24 后无新条目=部署从未启动；②用户真机 10-04 16:24 正常权限完整 bootstrap 为证。**用户真机不受限。**
2. **ZZChrome/ZZNavigation/Feature 三族驱动环境门**：UiTestsDriver 进程内 XamlParseException（TitleButtonHover 解析），A/B stash 实证为预存环境门，产品实机正常；someday 可选排查。
3. **Setup 静默装 os error 5**：沙箱 ACL 漂移（2.0.1 夜间曾成功=漂移证据）；Portable 实测兜底+CHANGELOG 诚实标注。
4. **用户实机复核下载主链一次**（arch-20 附注，非阻塞）。
5. **本机运行机制两条**（§2.1 已列）：PS 5.1 bash 层（`&&` 非法）+ UTF-16 重定向陷阱。所有后续驱动运行的强制口径。
6. **并行构建锁风险**：本夜锁窗内观测到 `dlk_baseline_out.txt`（dl-kernel 域 DownloadsTestsDriver 并行产物）。qa 复跑期间须保持单一 dotnet 构建许可，否则 obj 锁竞争污染基线（已报 captain 确认挂起传达）。
7. **TrueException 复验状态**：SpeedLimiterTests.Chunk_Scheduling_Point_Limiter_Bound（dl-kernel 并行观测的 1 例断言级联）在 qa 干净串行+TMP 复测中**未复现**（Downloads 84/0）；captain 已按归属制交 dl-kernel-lead 独立干净复跑核验中，结论入其域报告。

---

## 五、测试与发布门域 2.1 计划草案

**范围前提**（2026-10-08 22:00 lead 广播）：2.1=【游戏新闻模块】+体验打磨+**IA 重构（以游戏为核心：启动=选一款游戏；工坊/新闻/价格=该游戏下级分区；下载/库/设置=全局）**+**价格模块（ITAD 公用 API + 本地大模型双渠道；现价/史低/价格变化；字段来源诚实标注 ITAD/LLM+时效+置信）**。最终范围以 DEV_PLAN_2.1 为准，排期留弹性。

### 5.1 新闻模块验收判据与测试策略

- **验收判据（三层）**：
  1. **基础功能正常运行**：新闻列表加载/分页/刷新可用；失败路径显式错误消息（不吞异常铁律）。
  2. **真实输入回归纳入**：真源旅程测试（类比 BrowseRealSourceJourney）——真实 Steam 新闻数据（steamnews 接口或社区源）size>0 落盘口径；网络失败不得误判"不可行"（设计对照纪律：换源/换网络复验后再写入结论）。
  3. **三原则落到用例**：精简（非必要不添加按键：新闻页每个控件必须有作用）、以用户体感为中心（加载态/空态/错误态用户可感知）、基本功能正常运行（假绿治理：timeout→failure、demo/示例标题→failure、落盘按 PathService ApplicationData+"SWDM"）。
- **button_sweep 全面化（R16 · 用户 2026-10-08 原文强化："你每个按钮，包括次级页面的所有按钮都要测试，都要有反馈，都要截图"）**：2.0 基线 8 页 217 元素 → 2.1 扫描矩阵扩展为：新分区页（新闻/价格，契约 id 前缀 `NewsPage_*`/`PricePage_*`）+**所有次级页面按钮**（详情/下载/库/设置子页/对话框/游戏选择/各分区子页全量）。**每按钮三断言**：①真实有效（enabled 有依据，死钮禁交付）；②有反馈（点击产生可见状态变化/导航/消息）；③**截图存档**（点击前后各一帧，归档 `docs/process/sweep_2.1/`）。**读图优先级最高**（用户 2026-10-08 硬性指令：文本定位常出错，只有读图反映真实）：截图断言优先于文本定位；read_image 引擎无效时**多试几遍**（临时超限/网络不稳定）；仍失败则把未读成功的待测截图归档独立文件夹 `docs/process/sweep_2.1/unread/` 并在报告写明路径（用户亲自告知问题）；GUI 外观必须经读图或用户验证；读图提示词固定含"**真实地客观地判断美观性；写出改进方向**"。几何量化断言（mapTo 相对坐标）降为辅助客观口径。真实物理输入为最终证据（沙箱前台锁教训），白天 FlaUI 专场执行。**IA 重构后按导航重组全页重扫（非增量补扫）。**
- **已知死钮风险族增测（sysfeat 域 22:55 转交，白天 FlaUI 专场执行，夜间不跑）**：
  1. **Resume 活死钮**：`DownloadTaskRowViewModel.OnResume`（src/#116-117）只改 StateText 文字，未接下游 `DownloadScheduler.ResumeAsync`（Downloads 域已存在）——扫描断言=**点击 Resume 后任务状态真实变迁**（状态机迁移 Pending→Downloading+队列事件可见），不只 UI 文字变化；2.1 修复以 sysfeat 域 VM 接线为主，qa 域守"状态真实变迁"断言。
  2. **9df149e 声明 vs 实现矛盾**：该 commit 声称 RaisePropertyChanged 统一传播 CanExecuteChanged，实际仅加未用 using → Browse 分页/过滤命令+ModDetail Reload 依赖 WPF 自动 requery，构成死钮风险族（与 t62 GoBack 死钮同根）——扫描断言=**筛选/分页/Reload 命令在数据变化后可用性刷新**（数据变更触发 CanExecute 重算+点击有反馈）。
  两族均按 R16 三断言执行（真实有效+反馈+截图存档 `docs/process/sweep_2.1/`）。
- **新手旅程 e2e（R1 对齐）**：首次启动→选游戏→进入当前游戏工作区→各分区首屏关键路径；**确认选择类按钮无响应=失败判据**（与死钮禁交付同源）；假绿治理判据沿用（timeout→failure、demo/示例标题→failure、落盘按 PathService ApplicationData+"SWDM"）。

#### 5.1.1 R16 白天专场前置（骨架 · 新分区页未出前先备）

新分区页（新闻/价格）落地前，qa 域先行备好扫描矩阵骨架与读图提示词模板，页面落地即刻执行、不临时造口径：

1. **扫描矩阵骨架**：
   - **锚定行**：2.0 基线 8 页 217 元素全表（详见 `swdm2/docs/process/button_sweep_2.0.md`）逐行迁入 2.1 矩阵作锚定行；2.0 既有页面的清点基线不重估，仅随 IA 重构全页重扫刷新（见下条）。
   - **2.1 扩展占位行**：契约 id 前缀 `NewsPage_*`/`PricePage_*` 全量占位（每个新分区页/每次级页面一行）+**所有次级页面占位**（详情/下载/库/设置子页/对话框/游戏选择/各分区子页全量）；占位行状态=`待页面落地`，页面落地即转执行行。
   - **IA 重构后全页重扫条款**：IA 重构（导航重组/分区拆分）落地后，既有 2.0 页面因容器与导航路径变化，按新导航**全页重扫（非增量补扫）**（与 §5.1 R16 条款一致）；重扫启动前矩阵锚定行整体标 `待重扫`。
   - 三断言口径（真实有效+反馈+截图存档 `docs/process/sweep_2.1/`）与"读图优先级最高"条款沿用 §5.1 既有约定，骨架只补行不改判据。
2. **读图提示词模板**（固定开头+五问结构，逐字复用不得缩减）：
   > 真实地客观地判断美观性；写出改进方向。
   > 1. **元素清单与位置可见性**：画面中有哪些可见元素（按钮/文本/图标/列表项）？各在什么位置？是否有元素不可见或被遮挡？
   > 2. **重叠挤压裁切量化**：哪些元素重叠、挤压或被裁切？给出量化描述（重叠像素范围/遮挡比例/文字截断长度）。
   > 3. **按钮可点击视觉态**：每个按钮是否呈现可点击视觉态（正常/悬停/按下/禁用可区分）？有无像死钮的灰化或无反馈态？
   > 4. **美观性客观评价**：客观评价整体与局部美观性（配色/间距/对齐/层次），指出具体失衡点。
   > 5. **改进方向逐条**：逐条列出改进方向，每条一个可执行改动点，不写笼统建议。
   - 引擎失效处置沿用 §5.1：read_image 多试几遍（临时超限/网络不稳定）→ 仍失败归档 `docs/process/sweep_2.1/unread/` 并在报告写明路径（用户亲自告知问题）。

### 5.1.2 读图验证实践结果（B2r 回填，2026-10-09 白天轮；落盘延迟至 19:5x 环境恢复）

- **执行**：`swdm2\docs\process\shots\` 5 张逐张 read_image ≤3 遍（§5.1 模板）。结果 **成功 2 / 返妄 3 / 报错 0**；成功 = sphere_framing_day_1922（两遍一致）、t62_light_home；返妄 = sphere_framing_day_1607、sphere_framing_day_1629、detail_sticky_1719。**间歇性成立**：gui 夜间轮 0/5 vs 本白天轮 2/5。
- **归因修正（重要）**：推翻"零可用 = 引擎失效"。3 张返妄经逐字比对为**截图源缺陷**（截到桌面/DSH 窗口而非 SWDM 页面；1719/1629 读出的 DSH 报错文本逐字一致 = 引擎在读真实像素，非妄想）。夜间零可用的正确归因 = 夜间超限为主 + 截图源混杂。
- **1922 与 2.1 主页部分一致**：搜索栏"双影奇境"占位；两遍未读出球体 = t62 已知缺陷（用户原话"球体没渲染出来"）。改进方向：左缘文案溢出、底部卡片补全、占位文案对比度。
- **对 R16 白天专场的指导**：读图链路本身可用，成功率受**截图源质量与时段**影响 → 白天专场截图环节由交付人当场验真（重截与读图同场同轮完成，不留隔夜截图）。
- **落盘**：`swdm2\docs\process\sweep_2.1\unread\`（README 逐张清单 + 3 副本，原件未动，零 commit 零 dotnet）。
- **状态**：两裁定项（1922 球体存在性、3 张返妄重截归属）已在 gui 域桌上（captain 19:52 回执确认，不用重转）。

### 5.2 价格模块测试策略

- **字段来源标注正确性必须可测**：假数据/错误来源标注（ITAD/LLM 混标、缺时效、缺置信）=失败用例；与"示例标题 vs 真名"假绿治理同源。
- **LLM 幻觉治理**：LLM 渠道字段必须以不确定形态呈现；LLM 幻觉呈现为确定事实=failure 判据写死。
- **双渠道验证**：ITAD API（公用 API 限流实测标定：经验复验纪律，不照搬 storesearch 429 参数）+本地大模型渠道各自落盘口径。

### 5.3 IA 重构预警（qa 域红线）

- **现有 e2e 七通旅程（选游戏→浏览→详情→下载）将因 IA 重构结构性失效**。新主旅程="选游戏→进入当前游戏工作区→各分区（工坊/新闻/价格）"为 P0，白天 FlaUI/物理输入专场排期；七通退役为 2.1 前基线对照。
- 主旅程切换节点处按键有效性全量重验（按键与设计有效性纪律：每按键每页面真实有效+真实鼠标键盘，死按键禁止交付）。

#### 5.3.1 Q-IA 预警落地（波次 1 · DEV_PLAN_2.1 v1.1 启动令）

1. **七通链正式退役声明**：旧 e2e 七通链（选游戏→浏览→详情→下载）因 IA 重构（以游戏为中心、分区导航）结构性失效，自 2.1 起正式**退役为 2.0 基线对照**——仅作 2.0→2.1 回归落差对照存档，不再作为 2.1 主旅程门。证据存档：`swdm2/docs/process/e2e_2.0.1.md` + commit `b4fe1cc`（七通全绿口径；唯一拦 STEP5=沙箱 ACL 环境门，用户真机不受限，见 §四-1）。
2. **新主旅程=P0**：`选游戏→进入当前游戏工作区→各分区（工坊/新闻/价格）`。**触发条件**：gui 域 IA 重构页面（分区导航/工作区壳）落地即刻插入白天专场，不排到迭代末。
3. **白天专场口径**（三要素同时满足）：
   - **用户在场桌面会话**（沙箱前台锁吞合成物理输入，真实用户点击才是最终证据）；
   - **真鼠标键盘**（R1 对齐：确认选择类按钮无响应=失败判据，与死钮禁交付同源）；
   - **多重跑取稳定轮**（驱动级硬崩 EXIT=-1 间歇性，单轮不可作为通过判据；多轮一致绿方为稳定轮通过）。
4. **流转锚点**：gui 域 IA 重构每批页面落地→当批白天专场执行→通过后流转 §5.1 扫描矩阵对应行（含 IA 重构后全页重扫条款）。

#### 5.3.2 IA 关联交互回归口径（随开发滚动更新）

- **滚动条款**：IA 每批页面落地（gui 域分区/导航/工作区壳每批）即刻滚动补充**关联交互回归点**，不得只在迭代末全量补跑；当批页面涉及的跨域交互点当批写入回归清单并随当批白天专场执行。
- **首批已锚定的关联交互回归点**（IA 重构边界直接相关，首场必测）：
  1. **新闻→游戏上下文**：新闻分区内容上下文与当前选中游戏一致（切换游戏→新闻列表上下文跟随切换，不得串游戏）。
  2. **新闻→下载入库**：新闻分区/详情触发的下载入库链路，落盘按 PathService ApplicationData+"SWDM" 口径（假绿治理沿用 §5.1）。
  3. **价格→游戏工作区**：价格分区数据归属当前游戏工作区（不跨游戏串扰；字段来源标注 ITAD/LLM+时效+置信，判据见 §5.2）。
- **与迭代末全量的关系**：滚动补充是**累积**口径（回归清单只增不减），迭代末仍按四要素执行全量回归（§5.4-2、§八-1）；禁止以"迭代末会全量测"为由在批次间跳过滚动点。

### 5.4 2.1 迭代四要素排期（回归门）

1. **构建 0-0 持续化（Q-发布门排期）**：功能任务落地即 clean+warnaserror Release（半 CI 化）；qa 复检与域 owner 错峰，不夜间独占构建锁。
   - **半 CI 化口径**：每个功能任务落地（域 owner 自验通过）即触发一次 clean+`build Swdm2.sln -c Release -warnaserror`，目标 0 警告 0 错误（对齐 §三① 2.0.2 门证据级别：R1 0-0/R2 0-0）；出现警告即判构建门未过，当场交回域 owner（bug 归属制）。
   - **错峰**：qa 复检窗口与域 owner 构建窗口错峰（同一时间只有一个域在跑 dotnet 构建）；qa 不夜间独占构建锁。
   - **串行构建锁（纪律）**：全项目维持**单一 dotnet 构建许可**。dlk 锁窗教训：并行构建引发 obj 锁竞争污染基线（`dlk_baseline_out.txt`=锁窗内 dl-kernel 域并行产物，见 §四-6）。**任何 qa 复跑前先确认构建锁归属**（谁在构建/是否已释放）；锁被占用时排队等待，不得并行抢锁复跑。
2. **逻辑回归随功能滚动**：新闻/价格单测随落地滚动（参照 Browse VM 量级口径）；功能间关联交互（新闻→游戏上下文→下载入库；价格→游戏工作区）随迭代全量；**发布前置=连续两轮绿**。
3. **E2E/按钮扫描白天专场**：新闻页+价格页扫描扩展（§5.1）；IA 重构后全页重扫；E2E 新主旅程+七通退役对照。
4. **桌面启动存活+Velopack 静默装**：发布前一周窗口（ASCII 路径专场）。
5. **版本三同步收口**：2.0.2→**2.1.0**（Directory.Build.props 一处+CHANGELOG+tag v2.1.0），前置=两轮绿+讨论组三原则 2.1 范围评审（新闻模块精简性/价格模块 LLM 呈现规范/IA 重构范围裁决）。

---

## 六、raw 证据清单

- 18 份 txt 全在 `docs/process/takeover_2.1/raw/`：core.txt · downloads.txt · steam.txt · ui_connectivity.txt · ui_logging.txt · ui_animation.txt · ui_browse.txt · ui_controls.txt · ui_deadbutton.txt · ui_downloads.txt · ui_gameselect.txt · ui_homesphere.txt · ui_library.txt · ui_moddetail.txt · ui_settings.txt · ui_themes.txt · ui_transition.txt · ui_updates.txt。
- core.txt=首跑存档（PS 级重定向致 UTF-16，数字 ASCII 可读，60/12 环境假红）；其余为干净串行+TMP 工作区化口径。
- `raw/sysfeat_wave1_A.md` 为 sysfeat 域 agent 误入文件（非 qa 产物，不污染基线，已澄清）。

---

## 七、接手结论

- 2.0.2 发布基线**逐条复现确认**：Core 72/0 + Downloads 84/0 + Steam 174/0（含 Online，夜间全过）+ Ui 逻辑层 15 前缀 161/0/0；产品层零回归。首跑 12 例 Temp ACL 假红经 TMP 工作区化转绿=环境问题非产品 bug。
- 发布门五步在 2.0.2 均有归档证据；步①②本次接手独立复检**全部通过**（步①两轮 clean Release 0-0=7.26s/3.96s，10 项目全量重编；步②基线逐条确认）。
- 环境门 vs 产品 bug 分层清晰：七通唯一拦=沙箱 ACL（用户机不受限）、ZZ 三族=驱动环境门、Setup os error 5=ACL 漂移、12+9 Temp UA=假红、TrueException=唯一待核验点。
- 2.1 回归压力 > 2.0.2（IA+新闻+价格三新域），发布门排期已写实（§5.4）。

---

## 八、发布门收口流程（关机前事项清单）

关机令恢复（用户 2026-10-08 授权：方案完成→2.1 开发→完成后自动关机；沿用旧约：全部完成+迭代四要素齐+复检后 `shutdown /s /t 60`，`shutdown /a` 可取消）。qa 域收口序（关机前须逐条绿）：
1. 全量回归连续两轮绿（含新闻/价格/IA 关联交互；四驱动+Ui 逻辑层全口径）。
2. 讨论组三原则评审 2.1 范围通过（新闻精简性/价格 LLM 呈现规范/IA 范围裁决）。
3. 版本三同步：Directory.Build.props 2.1.0+CHANGELOG+tag v2.1.0。
4. 桌面启动存活+Velopack 三资产（ASCII 路径专场）+release 发布+tag 推送。
5. R16 按钮扫描矩阵全绿（每按钮有效+反馈+截图存档，见 §5.1）。
6. 复检：bug 员连续两轮复测无异常（迭代四要素第 4 条）。
六条齐 → `shutdown /s /t 60`；任一未绿=禁止关机，上报 captain。
