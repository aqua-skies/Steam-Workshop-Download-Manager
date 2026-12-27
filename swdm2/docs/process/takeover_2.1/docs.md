# SWDM 2.1 · 研究日志汇总域 · 接手报告与 2.1 计划草案（docs.md）

> 状态：过程证据（2.1 规划框架稿 v0.1，2026-10-08 23:2x）· 维护：docs-lead · 数据时点：2026-10-08 23:20 前后
> 本轮属性：接手+汇总轮。本文件为 docs 域唯一写盘产物，零产品代码变更、零 git 写操作（不 commit）。
> 定稿流程：本草案 → 各域 takeover 报告齐备后填充内容 → captain 认可 → 升格为 `swdm2/docs/DEV_PLAN_2.1.md`（DEV_PLAN = 最后一道规划门，认可后进入 2.1 开发）。
> 引用约定：gui.md 处于并发更新中（v0.3→v0.4 漂移 observed），引用一律锚「§N+R#」不用绝对行号；所有回归/债务数字为各域报告转载（二手采信链：域报告 → takeover_2.1/raw/ → 源码，未经 docs 域独立复核）。
> 诚实声明：本文档结论均可溯源至来源标注；「待」「倾向」「未核实」标注为客观状态，非遗漏。R1-R16 判定矩阵尚未填写（gui 域 wave2 未派出），本文需求对照区给的是索引+倾向线索而非判定。
> 【更新注记 · 2026-10-09 10:2x 收口】DEV_PLAN_2.1 **v1.1 定稿**（captain 10:1x 认可=最后一道规划门通过；用户三裁决已入：LLM 渠道=在线 API、R7-R9 验收口径=PCL2 式过场、关机时机=仅版本发布后）→ **2.1 开发已启动**。docs 域 wave-1 已交付：D-HANDOVER 即时警示（HANDOVER 头部已加）+ D-批次 规格五件套头部状态标注（architecture/visual/test/packaging/design_baseline，指向 DEV_PLAN v1.1）+ 本状态收口。本文件作为 23:20 时点过程证据保留（R-2/R-7/R-10 已解除），**现行状态以 DEV_PLAN_2.1.md v1.1 为准**。

---

## §0 摘要

docs 域（研究日志汇总）2.1 接手轮交付：文档资产清单（112+ 条 md 全量 + 清单外 legacy/spike/digest 发现）；统一失真清单 15 条（docs-lead 自校对 11 条 + captain 转发各域 5 条，去重合并）；HANDOVER_NEXT_AI.md 声明逐条对照（一致/失真/无法核实三分）；takeover_2.1 各域报告索引与四域（core/gui/qa/research）跨域提炼；可复用结论卡片 23 张（附录 A）。2.1 计划草案给出 DEV_PLAN_2.1.md 四支柱结构框架（①游戏为中心 IA 重构 ②价格模块 ③新闻模块 ④体验打磨 + 待定需求区）、R1-R16 需求对照区 16 行索引、新建 2.1 编号附件式 DAG（与 v2.3 已归档基线用「影响 2.0 模块」列对账）、迭代四要素排期（目标版本 2.1.0）、关机令收口条款，以及本域三议题（①CHANGELOG/版本号同步 ②文档归档策略 ③HANDOVER 更新传统）草案。回归基线已经 qa-lead 23:05 权威复测确认（Core 72/0 + Downloads 84/0 + Steam 174/0 + Ui 161/0/0，零回归）。sysfeat/downloads/steam 三域 takeover 报告未到，相关内容为二手转述并如实标注。

---

## §1 领域接手报告

### 1.1 仓库与版本现状（真源级，B 子域校对 + qa 复检）

| 项 | 现状 | 来源 |
|---|---|---|
| 仓库根 | 工作区本身（swdm2 非独立仓库） | B |
| HEAD / origin·main | 925d0d9（2.0.2 交接归档版）；handover 写 0fe2624 系混淆：0fe2624 实为 tag v2.0.2 所指提交 | B + qa + gui §2 |
| tag | v2.0.2@0fe2624 ✓、v2.0.0 peel=a77cb02 ✓；本机缺 v2.0.1/v0.6.0-pre（ls-remote 实测远端齐 → 白天 `git fetch --tags` 补） | B |
| 版本号真源 | `swdm2/Directory.Build.props:10-12`（Version=2.0.2 / Assembly=2.0.2.0 / File=2.0.2.0），csproj 无版本字段=设计 | B |
| CHANGELOG | `swdm2/CHANGELOG.md`（不在 docs/） | B |
| 三同步 | 成立（props + CHANGELOG + tag 三处真源核实；qa 发布门步①②独立复检、clean Release 双跑 0-0） | B + qa.md |
| 2.0.2 发布物 | release id 4067916 与三资产=声明级（无本地证据，无法核实） | B |
| 工作区 | demo/ 5 个 tracked 文件删除未 commit（悬空，captain 裁决保持不动、待用户确认）；swdm2 tracked wip=0；untracked 全为各域在制产物 | B + captain 22:52 |

**回归基线（qa-lead 23:05 权威复测，raw 18 份 txt 落盘 — docs 域采信口径）**：Core 72/0 + Downloads 84/0 + Steam 174/0（含 Online 夜间全过）+ Ui 逻辑层 161/0/0（15 前缀）= 零回归、无白天补跑必需项；e2e 七通一拦（唯一拦=沙箱 ACL 环境门，用户真机不受限）；首跑 12 例 Temp ACL 假红经 TMP 工作区化转绿=环境非 bug；Downloads TrueException 1 例未复现（交 dl-kernel 域）。A/B 初报中的「待复测」标注据此升级为已确认。

### 1.2 文档资产清单（2.1 首版基线 · docs-lead 持续维护，归档策略见 §2.3）

二分原则：**过程证据**（时点快照，不可删）／**当前规范**（权威指导，须随版本更新）／**基准数据**（参数表，版本漂移时整表重测）。

| 路径 | 用途 | 分类 | 状态评估 |
|---|---|---|---|
| `docs\HANDOVER_NEXT_AI.md` | 上一任核心交接（276 行） | 当前规范类（收口文档） | 版本锚点过期（0fe2624）+团队段过期（旧三域制）→ 2.1 收尾刷新（议题③）；即时建议加「2026-10-08 归档版·部分段过时」文件头警示 |
| `docs\research2\**` 9 篇 + `notes\sa1/sa5` + `notes\digest_2026-10-08_{A,B,C}_*.md` 3 份 | 选型/竞品研究 | 过程证据 | 有效；库版本为 2026-10-02 快照（升库须复验）；digest_C 网络降级采集（bing 全夜 0 结果、web_fetch ~1/2），其 C/D 级条目标待复验 |
| `docs\design\` 2 份 | 1.x QSS 视觉研究 | 过程证据 | 已被 visual_system_2.0 v1.4 取代，需降级标注防误引 QSS 令牌 |
| `swdm2\docs\` 规格五件套：architecture_2.0(710行,v1.0) / visual_system_2.0(600,v1.4) / test_system_2.0(766,v1.3) / packaging_2.0(62) / design_baseline_2.0(71) | 当前规范 | 须随版本更新；与代码/CHANGELOG 大体自洽；DAG v2.3 已闭合待标归档 |
| `calibration_1.*` / `calibration_2.*`（md+csv+json） | 基准数据 | 本机单出口实测，移植须整表重标定（B1/B2/B3 + appsettings.json:5 ThrottleMs=[1000,1000] 落地一致） |
| `connectivity_probe_2.2.md` | 过程证据（单轮快照） |
| `swdm2\docs\process\**` 11 篇 + 5 张 shots PNG | 实测报告链（plan_stage3 / review×5 / e2e_2.0.1 / button_sweep / contrast_real / instruction_check / sphere_framing） | 过程证据（不可删） | 全链有效；instruction_check「未实现排期 D5.20+」是 R 差距清单现成起点 |
| `swdm2\docs\process\takeover_2.1\` 8 项 + raw/ | 本轮各域接手报告与原始证据 | 过程证据 | 见 1.4 索引 |
| `legacy\research\` 12 篇 + `legacy\docs\research\` 4 篇 | 1.x Steam 实测 | 过程证据 | 部分已被 2.0 重标定修正；research.md 指出 research/ 根索引错误（实体在 legacy/research/），已由 docs-lead-v2 修正（2026-10-10） |
| `swdm2\spike\spike_report.md` | 探针报告 | 过程证据 | 已补读（t4 5/5 冒烟全绿） |

**版本号真源同步点（跨文档一致性）**：规格五件套文件头版本号须与 Directory.Build.props 一致（发布门核对项，见 §2.2）。

### 1.3 统一失真/过期清单（15 条 · B 校对 11 + captain 转发 5，去重合并）

| # | 位置 | 文档声明 | 代码/现状 | 严重度 | 建议处置 | 来源 |
|---|---|---|---|---|---|---|
| 1 | HANDOVER L4 | origin/main=0fe2624 | =925d0d9（0fe2624 实为 tag v2.0.2 指向） | 中 | 2.1 收尾更新（议题③清单） | B |
| 2 | HANDOVER L50 | 行数 636/371/738 | 710/600/766 | 低 | 更新或删 | B |
| 3 | HANDOVER L76 | 「三同步=csproj」 | 真源=Directory.Build.props，csproj 无版本字段=设计 | 中 | 改措辞 | B |
| 4 | HANDOVER L148 + architecture §3.3.1 + CHANGELOG 0.3.0 | 状态机「六态」/「七态」 | DownloadStateMachine.cs:10-35 实为 **8 态**（+Preparing/Cancelled）；Failed 自称终态却有 Failed→Queued 转移边=文档 bug；三处互不一致 | 中+中 | 统一到代码；Failed→Queued 边需域 owner 确认是功能还是错配 | B + captain(core.md/dlk-transfer) |
| 5 | architecture/baseline 决策 9 | CommunityToolkit.Mvvm 8.4.x | ViewModelBase.cs:9 手写 INPC（注释「源生成器留 D5 切换」）；App csproj 无该包 | 中 | **挂起标注**（captain 22:52 已裁决：「2.1 无变更需求时不动」，列议题区供开发期评审，不预立项） | B + captain |
| 6 | HANDOVER L173/L11 | 项目归档无遗留 | 已重新激活进 2.1 规划 + demo/ 悬空删除 | 中 | 加激活状态标注 + demo 待用户确认（captain：保持悬空不处理） | B + captain |
| 7 | HANDOVER E 索引 | review 路径写 docs/ | 实际 docs/process/ | 低 | 更新 | B |
| 8 | test_system §7.3.3 | CHANGELOG 路径同误 | 同上 | 低 | 更新 | B |
| 9 | 工程地图 | 漏 tools/Swdm2.CalibBench | 补录 | 低 | 补录 | B |
| 10 | HANDOVER（core 契约） | Result 单参语义 | 实为双参数 `Result<T,TErr>` | 中 | 2.1 收尾刷新 | captain←core.md |
| 11 | HANDOVER（路径归属） | %LOCALAPPDATA%\Swdm2\current 属 Core | 属 App/Velopack 层，Core 零引用 | 中 | 2.1 收尾刷新 | captain←core.md |
| 12 | HANDOVER（测试口径） | 「84 测」易误读为 Router | 84=整个 Swdm2.Downloads.Tests 程序集；Router 单文件 13 例 | 中 | 改措辞明示程序集级 | captain←dlk-transfer |
| 13 | HANDOVER（缓存口径） | AsyncCache TTL 硬编码 300s | TTL 为逐调用参数，300s 消费方在 Core 外（steam 域报告未到，消费方未最终核实） | 中 | 2.1 收尾刷新；steam 域定稿后核消费方 | captain←core.md |
| 14 | 回归基线数字 | handover 72/84/174 | qa-lead 23:05 权威复测确认一致（+Ui 161/0/0） | 状态项 | 本轮即可清「待复测」标注 | qa.md |
| 15 | gui 域交接侧 | 过场 130ms | 实 110/30ms（gui.md §2 双证失真；Common.xaml 为唯一事实源；gui §1/§6.1 与 digest_C 仍写 130/30=收口中矛盾，数值本身待新栈重标定）+「8 级色阶」实 6 级等十条差异详见 gui.md §2 | 中 | gui 域收口；docs 侧在规格更新时引用 Common.xaml 真源 | gui.md §2（D 转载） |

处置路径统一：高/中优先进 §2.4 议题③「2.1 收尾刷新清单」；低危随批次更新。

### 1.4 takeover_2.1 各域报告索引（数据时点 23:12-23:20）

| 文件 | 域 | 状态 | 摘要 |
|---|---|---|---|
| `takeover_2.1\core.md` | core | 定稿 243 行 | C1-C6 计划 + 4 纠正 + 4 红旗 + 20 技术债（P0×3：AppId 负数放行 / Dpapi 裸抛 JsonException / 驱动静默 skip 假绿） |
| `takeover_2.1\gui.md` | gui | 草稿 v0.4（并发更新中） | §0 方法与证据等级 · §1 域现状 · §2 交接核对十条差异 · §3 健康度 · **§4 R1-R16 差距清单（判定矩阵待 wave2 填）** · §5 遗留技术债 17 条 · §6 2.1 计划 · §7 待裁决 6 项 · §8 附录 |
| `takeover_2.1\qa.md` | qa | 定稿 23:10 | 基线确认 + R16 全面按钮扫描矩阵 + 关机前六条收口清单 |
| `takeover_2.1\research.md` | research | 定稿 22:55 | 三决策（新闻零账号可行 / IA 同构=Prism / ITAD 可行）+ D1-D12 新闻矩阵 + M1-M7/P1-P6 UI 矩阵 + A1-A15 工坊链 + 26 项参数重标定分发明细 + 8 弯路嫌疑 + 17 待复验 |
| `takeover_2.1\gui_inv_a/b.md`、`gui_research_c.md` | gui | 内部盘点档 | **读取授权待 captain 批准**（R 判定代码级证据池：B 档含 R6/R10/R11/R13/R14 证据） |
| `takeover_2.1\raw\` 18 份 | qa 等 | 原始证据 | docs 域未读；二手采信链声明点 |
| `takeover_2.1\docs.md` | docs | **本文件** | 领域接手报告 + 2.1 计划草案 |

**未到域报告**：downloads.md / steam.md / sysfeat.md（含 ui 归属待裁决）。sysfeat 域关键信息（R12 VM 雏形 / config.json 单写者 merge latent bug / Resume 活死钮 / GameSelect 确认流不 Bind 默认游戏=IA 断点）与 steam 域信息（R4 排序 defect / shared.akamai 弯路）目前全为 gui/qa 二手转述，**sysfeat 定稿前 DEV_PLAN 相关行不得定案**。

**四域摘要（跨域提炼，D 子域）**：
- **core**：net8.0 无 WPF 依赖；Domain 9 类型+1 枚举全 sealed record；25 [Fact]/0 [WpfFact]。2.1 计划 C1-C6：NewsId 以 string 承载（gid 数值串 vs RSS guid URL 双形态）、Money 禁 double/float、PriceSource 枚举+ModelName 强类型表达「LLM:\<model>」、单实例=单来源快照（ToS③ 类型层强制）、CurrentGameContext 只定义契约广播归 sysfeat、C5 六条独立小任务禁批量。被依赖：gui/sysfeat 消费其类型。
- **gui（v0.4）**：9 可导航页+3 弹窗、自绘 48px 标题栏、12 控件+5 HomeSphere 件、Light/Dark 各 25 对令牌。2.1：IA 线框（球体选中即进不加预览页、GameId 参数化分区不上全局导航、最短 2 步达工坊、四架构契约=返回栈区域语义/分区缓存失效/在途请求取消/NoSecondCurrentGame）；新闻=WorkshopBrowsePage 70-80% 可照抄（1 命令+1 按钮+2 新页）；价格三级诚实阶梯（低置信禁史低徽章）；R16 扫描扩展至新页+次级页全量、每钮三断言+点击前后截图归 `docs/process/sweep_2.1/`、IA 重构后全页重扫。债 17 条（相机取景失效=R14/R15 关键、球体绕过令牌硬编码 #3ED598、默认主题闪烁等）。
- **qa**：验收三层+假绿治理（timeout/demo 标题→failure）；两族死钮增测（Resume 活死钮只改 StateText 未接 ResumeAsync；9df149e CanExecute 声明 vs 实现矛盾）；IA 预警=e2e 七通链将结构性失效，新主旅程「选游戏→工作区→分区」P0；关机前六条收口=两轮绿+三原则评审+三同步 2.1.0+启动存活+R16 全绿+复检。
- **research**：三决策（ISteamNews v2 匿名 200+store RSS 降级=新闻零账号零 key；IA 最佳同构=Prism per-instance 对象作用域分区+Steam 库选定即达；ITAD 可行 OpenAPI A 级）；三条推翻结论须回写（X-Requested-With 豁免→现为 429；IPublishedFileService 匿名→401；requiredtags 链接→从未存在，Wayback 三快照实证）；「无需账号/无需拥有游戏」定位已被 2026 新项目群占据，筹码落体验+内容；ITAD 接入契约归 steam-net（digest_C 为交叉锚点）。

### 1.5 HANDOVER_NEXT_AI.md 声明逐条对照结论

- **一致**：四驱动结构、PathService「SWDM」(PathService.cs:16)、模块划分大体、build 0-0 方向（sysfeat build_check.txt 佐证）。
- **失真**：origin 指针、期望 commit、三同步措辞、状态机态数、Result 参数形态、路径归属、测试口径、缓存口径、归档状态（详见 §1.3 十五条）。
- **无法核实**：release id/资产（声明级）、e2e 七通一拦（需白天物理输入复现）、legacy 361 文件计数、\>460k 审查机制。

### 1.6 可复用结论卡片

23 张见附录 A（A 子域 15 张 + D 子域 8+1 张）。对 2.1 启动最关键的五张：#5（429 唯一开关=缺 Accept-Language，新闻拉取护栏直接复用）、#7（限流=会话累计天花板 ~117 请求，非间隔维度）、#10（FlaUI 5.0.0 UIA3+进程外启动测试栈）、#11（环境门分层：沙箱 ACL 假红≠不可行）、XD5（并行构建锁污染基线：qa 复跑须单一构建许可，他域自跑数字不采信）。

---

## §2 研究日志汇总域 2.1 计划草案

### 2.1 DEV_PLAN_2.1.md 结构框架（四支柱版 · 骨架先行）

- **落盘**：`swdm2\docs\DEV_PLAN_2.1.md`（当前不存在）。**定稿流程**：docs-lead 起草 → 各域填充 → **captain 认可**（= 计划先行放行门；用户授权链：方案认可 → 开始 2.1 开发 → 完成后自动关机）。本框架内容等其他域报告齐备再填（sysfeat/downloads/steam 未定稿 + gui wave2 R 判定未填前，任务拆分不得定案）。
- **范围风险声明**：2.1 大方向已两次扩容（新闻+联动+打磨 → 四支柱+R1-R16）且用户需求仍在演进，框架专设**「待定需求区」**扩展位。

#### 章节框架

**① 大方向（四支柱）**
1. **游戏为中心 IA 重构**：启动=选一款游戏（球体主页=入口）；mod 工坊/新闻/价格=该游戏下级分区；不做多游戏横向比较；下载/库/设置=全局。跨域：core 会话原语（CurrentGameContext 契约）+sysfeat VM 状态+gui 壳与分区导航。设计输入：gui 线框四架构契约（返回栈区域语义/分区缓存失效/在途请求取消/NoSecondCurrentGame）；research 同构基线=Prism per-instance 对象作用域分区（B 级）+Steam 库选中即达；主旅程「选游戏→工作区→分区」P0；sysfeat IA 断点（确认流不 Bind 默认游戏）为二手待核。
2. **价格模块**：渠道一=isthereanydeal.com 公用 API（A 级 OpenAPI：核心 `POST /games/overview/v2` 批量 gids-200 上限、`/historylow/v1`、`/storelow/v2`、`/prices/v3`、`/info/v2`、`/lookup`、`/search`；字段黄金集 obj.deal=shop/price/regular/cut/voucher/storeLow/**flag(H=史低/N=新史低/S=店低)**/drm/timestamp/expiry；限流 1000 请求/5min 验证邮箱默认+429 带 Retry-After → 缓存层必需、TTL 待重标定）；渠道二=本地大模型自由搜索。**字段来源诚实标注**（ITAD/LLM+时效+置信），LLM 幻觉不得呈现为确定事实；ToS 四约束=①分区须挂「数据来自 IsThereAnyDeal」可见标注 ②不得改数据（值原样存）③允许自有源扩充=LLM 合规依据（只能叠加、独立标注、不覆盖 ITAD 同名字段）④不得构成竞争（演变成比价工具=弯路预警）。类型基础=core C2/C3（Money 禁 double、PriceSource 枚举）；展示=gui 三级诚实阶梯（低置信禁史低徽章）；接入契约归 steam-net。
3. **新闻模块**：主通道 ISteamNews v2 匿名零账号零 key（实测 200）+ store RSS 降级；gameid 解析可复用 storesearch（匿名可用+350ms 防抖+最小 2 字+缓存 300s+在途取消）；UI 抄 PCL2 瀑布流（ItemsControl+WaterfallPanel+五段卡片+纯 MVVM）；界面 70-80% 可照抄 WorkshopBrowsePage；刷新协议参考 PCL2 内容哈希（起评 15-30min，PCL2 10min 不可照抄）；限流护栏须覆盖新闻拉取（Storefront API 低量级即 429）。研究矩阵指针：research.md D1-D12。
4. **体验打磨**：R1-R16 补齐（判定待 wave2）+已验证参数复用（IME 处理、操作钮必须在窗口可见区内几何断言、150ms 三档阈值待桌面标定）+死钮治理（Navigate/GoBack/Initialize 三处 InvalidateRequerySuggested；未绑定=禁用≠死钮）+ WCAG 实算。
5. **待定需求区**：扩展位（用户需求仍在演进，新增需求先入此区经讨论组评估再立项）。

**② 需求对照区**（R1-R16 逐条 + 各域差距清单索引；gui 域为主审计域，docs 域只建索引不做审计）

| R | 要点（gui.md §4 转述） | 倾向/线索（§4 自标，未证实，判定矩阵待 wave2 填） | 映射 | 源 |
|---|---|---|---|---|
| R1 | 新手旅程每步反馈无死钮；确认选择无响应=当年最大罪状 | 部分证据=e2e 七通一拦+button_sweep 217×8（未证实） | 待补 | gui.md §4 R1 |
| R2 | 工坊条目必须有缩略图/图标 | §4.0：App 层图片链路 CDN 优选在 steam-net 无实现（确认项） | 待补 | §4 R2+§4.0 |
| R3 | 标题不加「mod」冗余前缀 | 零线索 | 待补 | §4 R3 |
| R4 | 默认排序不前置剧情作品，默认=热度/名字 | 现状=服务端订阅最多（硬编码 browsesort=totaluniquesubscribers；本地默认 Title 断裂，双 defect，已判 steam-net 域 2.1 修） | 待补（steam-net） | §4 R4+§4.0 |
| R5 | 工坊页内快捷切游戏 | 疑似 t67 顶栏快切已实现 | **与 IA 重构同源** | §4 R5 |
| R6 | 右上「-」/「*」钮适当放大 | 零线索（gui_inv_b 待授权取证） | 待补 | §4 R6 |
| R7 | 切换动画：上到下渲染+半透明凝实+拉抽屉 | 疑似与 PageTransitionOrchestrator(110/30) 形态偏差待 wave2 逐帧核对；两路外部佐证 | 待补（§7-3 口径待裁决） | §4 R7 |
| R8 | 进 mod 详情：左选项卡文字左移虚化→左拉消失 | 同 R7 待逐帧核对 | 待补 | §4 R8 |
| R9 | 切主页/下载/设置：选项卡右拉出+内容右拉 | 同 R7 | 待补 | §4 R9 |
| R10 | 运动物理：快→减速→停→过冲回退 | 疑似 Overshoot 件；motion.spring 在谱系 | 已实现倾向 | §4 R10 |
| R11 | 配色活跃轻松轻盈 | t62 薄荷清晨+contrast_real；令牌 WCAG 相容 | 已实现倾向 | §4 R11 |
| R12 | 默认游戏卡：名/图标/开始/下载 mod 通道+空态提示 | sysfeat 有 VM 雏形（二手）；同构样本=Prism 分区 | **与 IA 重构同源** | §4 R12 |
| R13 | gui 边缘圆弧连接 | Radius 令牌零消费=部分 | 待补（Radius 令牌收口） | §4 R13 |
| R14 | 球体细则（三角面/贴图/液态玻璃/缓转/节点联动∝距离²/透视/鼠标光源/悬停放大跳转/对话泡泡等） | 相机取景 t71+4 断言；但取景被 ApplyCameraTransform 逐帧覆盖（pos 6.88 vs 文档 7.6）=部分/未验证 | **与 HomeSphere 现有资产同源** | §4 R14 |
| R15 | 切换钮在上部选项卡中部；球体后移虚化+选项卡左拉消失 | 两级返回同构样本 | **与 IA 重构同源** | §4 R15 |
| R16 | 所有按钮全测试/反馈/截图 | R16 全面按钮扫描矩阵已在 qa.md；与 D7 同源 | 待补 | §4 R16 |

差距清单索引：判定矩阵五列（现状/代码/截图/实测/缺口）由 gui 域 D2 回收+wave2 定点审计填入（**关键路径风险见 §3-R2**）；gui_inv_a/b/research_c 为代码级证据池（授权待批）。

**③ 任务拆分索引**（2.1 编号体系，骨架占位）：core C1-C6（已定稿）· gui IA 线框/新闻接入/价格阶梯/R16 扩扫 · sysfeat 待定稿 · steam-net ITAD 接入契约+R4 defect 修复 · downloads 待定稿 · qa 三层验收+假绿治理+关机前六条 · research 26 项参数重标定分发 · docs 文档体系更新+对账。

**④ 验收判据索引**：按键与设计有效性纪律（每个按键/设计元素在每页真实有效+真实鼠标/键盘实测，死钮禁交付）；R16 扫描=每钮三断言+点击前后截图归 sweep_2.1/ + IA 重构后全页重扫；字段来源标注可测（价格诚实阶梯三级）；假红/假绿治理（timeout/demo→failure；MemberData 静默 skip 只能 [Fact]/[Theory]+InlineData）。

**⑤ 验证方式**：对接 test_system_2.0 §6/§7 全量回归（含新增与关联交互，不测改动点）+连续两轮绿；TMP 工作区化治 ACL 假红；**串行构建锁**（并行 dotnet obj 锁竞争+交叉产物污染基线，qa 复跑须单一构建许可，他域自跑数字不采信）；白天物理输入实测（e2e 类）。

**⑥ 跨域依赖图**（新建 2.1 编号附件式 DAG，不重写 architecture_2.0 §6 已归档 DAG v2.3；增量表用「影响 2.0 模块」列对账 — captain 22:52 裁决）：

| 依赖方 → 被依赖方 | 事项 | 来源 |
|---|---|---|
| gui → core | CurrentGame 会话原语 | gui §6.1 |
| gui → sysfeat | VM 状态机 | gui §6.1 |
| gui → steam-net | 新闻数据源+R4 排序 defect 归属 | gui §6.2/§4.0 |
| gui → sysfeat/Library | 收藏持久化+config.json 单写者 merge（latent bug：先 Bind 再 Save 会抹掉 DefaultGame，须先统一单写者） | gui §6.2 |
| core → research | 2.6 参数表=C6 依据 | core.md 附 |
| core → captain | C5-6 防御拷贝路线评估待认可 | core.md |
| research → steam-net | ITAD 接入契约+digest_C 交叉锚点 | research 域边界 |
| gui/sysfeat → core | NoSecondCurrentGame 统一由 core 原语驱动 | gui §6.1 风险 4 |
| research 参数表 → 五域 | 26 项参数重标定分发 | research §2.6 |
| qa → 全开发域 | bug 归属制（原作者修自己的域） | qa.md §一 |
| R5/R12/R15 → 支柱① | 与 IA 重构同源 | captain 22:31 |
| R14 → HomeSphere | 与现有资产同源 | captain 22:31 |

**⑦ 迭代四要素排期**（目标版本 **2.1.0**，Minor 位特性发布 — captain 22:52 裁决）：每次迭代①全量回归（含关联交互）②讨论组按「精简/以用户体感为中心/保证基本功能正常运行」三原则评审删改增③版本号体现+清晰可追溯变更记录（四处联动机制见 §2.2）④最终交付=讨论组一致通过+bug 测试员连续两轮复测无异常。

**⑧ 关机令收口条款**（尾部）
- 用户原话：**「开发完成后自动关机」**（2026-10-08 由 captain 下达授权链）。
- 触发链：**方案完成并经 captain 认可 → 进入 2.1 开发 → 全部任务完成 + 迭代四要素齐（全量回归两轮绿+讨论组评审通过+版本号 2.1.0 三同步+CHANGELOG）+ 复检（qa 关机前六条清单）→ 执行 `shutdown /s /t 60`**。
- 取消方式：`shutdown /a`（60 秒窗口内可取消）。
- 执行归属：qa 域发布门（关机前六条清单全部满足后），docs 域负责在 DEV_PLAN_2.1 与 HANDOVER 收尾文档中保留该条款的可追溯记录。

### 2.2 议题①草案 · 发布说明与变更记录框架

- **落点**：维持 `swdm2\CHANGELOG.md`（现状即在该位置）。归档=只增不改+追加修订注。
- **条目格式**：`## [x.y.z] · 日期 · 主题` + 四要素 + 分类（新增/改进/修复/删除）+ 任务来源（2.1 DAG 任务号）+ commit + 验证证据（回归计数/截图路径）。
- **版本号同步机制（四处联动）**：`Directory.Build.props`（唯一事实源）→ CHANGELOG 顶条 → tag → Velopack/props 同源。2.0.2 三处一致已实测；2.1.0 同机制。
- **更新时点与责任人**：发布门后 qa-lead 改①②（props+CHANGELOG）、captain 打 tag。
- **失同步检测**：发布门脚本核对 props Version == CHANGELOG 顶条 == 最新 tag（qa-lead 发布门检查单）。
- **诚实标注传统**：变更记录须标注字段来源（真源/示例/回退），弯路与复验结果一同入记。

### 2.3 议题②草案 · 文档归档策略（化解「实测报告不可删」vs「过期失真」矛盾）

- **分类规则**：①**过程证据**=时点快照不随代码更新（发布门 review/e2e/sweep/取景/calibration 原始数据/connectivity 快照/takeover_2.1 各域报告）；②**当前规范**=权威指导须随版本更新（architecture/visual_system/test_system/packaging/design_baseline）；③**基准数据**=参数表，版本漂移整表重测（calibration 三件套+.csv+.json）。
- **机制**：
  - 文件头状态标注模板：过程证据=「状态：过程证据（归档，反映 x.y.z 时点）」；当前规范=「状态：当前规范 v2.0.2 · 维护:\<域 owner> · 下次审:2.1 开发前」。
  - 路径约定：`process\archive\<版本>\` 收纳已闭环门报告（原文件加头移入）；`process\` 只留最近一轮门+活跃报告；spec 原地更新留「版本足迹」小节（sphere_framing t54→t65→t68→t71 四行式为模板）。
  - 推翻结论回写：研究类推翻结论必须回写原文件（三例：X-Requested-With 豁免→429；IPublishedFileService 匿名→401；requiredtags 链接→从未存在）+ legacy/research 索引修正。
- **角色与时机**：①每次迭代收尾 qa-lead 关门时移档+新 review 入 process 并标注归档去向；②每次版本发布 qa-lead 校验五份 spec 头部版本号与 Directory.Build.props 一致，不一致退回域 owner；③各域 owner 代码触及 spec 不变量/参数时当轮更新并升小版本号，docs-lead 每周 grep 对账。docs-lead 职责=维护资产清单（§1.2 为 2.1 首版基线）+对账+归档结构守护；DEV_PLAN 需求区引用本清单编号。

### 2.4 议题③草案 · HANDOVER 更新传统（延续「下一任一文件接手」）

- **责任人与时点**：docs-lead 于 2.1 收尾（关机前）刷新 `docs\HANDOVER_NEXT_AI.md`。
- **必刷小节**：头部指针（origin/HEAD/tag）/§0 现状/§0.5 手册（sha+驱动+推送方法）/§3 三同步改 props 真源/§5 证据链追加（2.1 发布物）/§9 2.1 记录/A-B 模块测试表（补 CalibBench、修状态机 8 态、修 Result 双参、修路径归属与测试口径、修 AsyncCache 口径）/E 索引路径（docs/process/）。
- **结构性重写项**：E2E 七通链在 IA 重构下结构性失效（qa.md §5.3）→ 交接章节 2.1 收尾必按新主旅程重写；团队段按 8-leader 制重写。
- **旧版归档**：`docs\archive\HANDOVER_NEXT_AI_<版本>.md`（新建子目录，保留历史链）。
- **即时动作（本轮可做）**：加「2026-10-08 归档版·版本锚点与团队段已过时」文件头警示（防新成员误读旧三域制）。
- **刷新输入**=§1.3 十五条统一失真清单（逐条消账）。

### 2.5 文档体系更新排期（docs 域 2.1 工作计划）

| 优先 | 动作 | 时点 | 依赖 |
|---|---|---|---|
| P0 | takeover_2.1/docs.md（本文件）交付 | 本轮 | 已完成（本文件） |
| P0 | DEV_PLAN_2.1.md 框架起草（本 §2.1 内容落盘） | 各域报告齐备后 | sysfeat/downloads/steam 定稿 + gui wave2 R 判定 |
| P1 | HANDOVER 加归档警示文件头 | 本轮后 | 无 |
| P1 | legacy/research 索引修正（research/ 根指针错误） | 本轮后 | 无 |
| P1 | docs\design 两份降级标注 | 本轮后 | 无 |
| P2 | 规格五件套头部状态标注+版本足迹小节 | 2.1 开发前 | 议题②机制 captain 认可 |
| P2 | process\archive\<版本>\ 结构搭建 | 2.1 首次迭代收尾 | 议题②机制 captain 认可 |
| P2 | 每周对账（spec 头部 vs Directory.Build.props） | 2.1 开发期每周 | — |
| P3 | HANDOVER 2.1 收尾刷新+归档 | 2.1 收尾（关机前） | 四要素齐+复检 |

---

## §3 跨域风险登记（docs 域视角，报 captain）

| # | 风险 | 等级 | 说明与缓解 |
|---|---|---|---|
| R-1 | IA 重构贯穿风险 | 高 | 导航/测试基线变化贯穿全域；e2e 七通链将结构性失效（qa.md §5.3）；各域 takeover 报告须显式列出影响（captain 22:31 要求）；新主旅程「选游戏→工作区→分区」P0 |
| R-2 | R 判定矩阵未填 | 高 | gui wave2 未派出、D2 在途；需求对照区只有倾向线索；**DEV_PLAN 定案前必须 wave2 回收**（否则 R 审计无验收基线） |
| R-3 | 范围演进失控 | 中 | 2.1 已两次扩容且未落盘；待定需求区+认可门纪律缓解 |
| R-4 | 三处矛盾待收口 | 中 | 过场 110/30 vs 130/30（以 Common.xaml 唯一真源收口，数值待新栈重标定）；origin/main 混淆 tag 与主干；AsyncCache 300s 消费方待 steam 域定稿核 |
| R-5 | demo/ 悬空删除 | 低 | 5 tracked 文件删除未 commit；README 仍引用 legacy/docs/screenshots，删除意图无法确证=待用户确认项（captain：保持不动，运维清单上报，不私自 commit） |
| R-6 | 本机缺 tag | 低 | v2.0.1/v0.6.0-pre 远端齐本地缺，白天 `git fetch --tags` |
| R-7 | sysfeat 信息二手 | 中 | R12 VM 雏形/config.json merge latent bug/Resume 活死钮/IA 断点均经 gui/qa 转述未经 sysfeat 原报告核实；相关 DEV_PLAN 行不得定案 |
| R-8 | digest_C 网络降级 | 低 | bing 全夜不可用、web_fetch ~1/2；其 C/D 级条目（GOG/Steam 库详情页/ITAD 视觉/SteamDB 图表等 9 项）标待复验，不可降格为事实 |
| R-9 | 并行协作机制坑 | 低 | 并行构建锁（XD5）、raw UTF-16/PS 重定向坑（XD3）、out.txt 并发覆写（改唯一文件名规避）；工作区根 out.txt/out_ridx_01..05.txt 等重定向副产物本轮结束统一清理 |
| R-10 | Downloads TrueException 1 例未复现 | 低 | 交 dl-kernel 域复验；若复现按 bug 归属制交原作者域 |

---

## §4 待裁决清单

**已裁决（captain 22:52）**：①目标版本=2.1.0；②DEV_PLAN 任务表=新建 2.1 编号附件式 DAG，不重写 v2.3，增量表「影响 2.0 模块」列对账；③CommunityToolkit.Mvvm=挂起标注（议题区供开发期评审，不预立项）；④demo/ 悬空=保持不处理，待用户确认。

**待裁决（gui §7 六项 + 议题区）**：①测试归属（ModDetail/StickyDownloadBar 控件 vs VM+UiTests 子目录）；②新闻/价格 VM 与数据服务域归属（sysfeat 或新域）；③R 逐字对照验收口径（R7/R8/R9 以用户原文还是 PCL2 式过场）；④串行构建窗口排程与构建请求入口；⑤关机令触发链执行细节（用户已授权，条款已写 §2.1⑧）；⑥涨跌配色直觉裁决+阅读态字号实测。议题区另挂：CommunityToolkit 挂起项、26 项参数重标定分发明细、ITAD 缓存 TTL「先问能否更长」复验。

**规划终点**：DEV_PLAN_2.1.md 经 captain 认可=最后一道规划门，认可后进入开发。

---

## §5 诚实标注与来源声明

- **二手采信链**：本文回归数字转载 qa.md 定稿（raw 18 份 txt 未读）；core/gui 债务行号转载 core.md/gui.md（src 未读、未独立核验）。向外发布须注明二手转载链=域报告 → raw → 代码。
- **未读声明**：`takeover_2.1\raw\**`（18 份）、`gui_inv_a/b.md`+`gui_research_c.md`（授权待批）、`docs\research2\_oklch_calc.py`、legacy 14 篇未逐篇精读（未发现 1.x 游戏新闻专门语料）。（`swdm2\spike\spike_report.md` 已补读：t4 5/5 冒烟全绿，2026-10-10 移出未读清单）
- **判定口径**：R1-R16 判定全为「待 wave2」=客观事实；§4 倾向线索自称未证实，不可当判定采信。
- **引用锚**：gui.md 引用锚「§N+R#」（文件并发更新中行号漂移）；其余引用「文件:小节」。
- **数据时点**：2026-10-08 23:12-23:20 截面；takeover_2.1 持续更新中。

---

## 附录 A · 可复用结论卡片（23 张）

**A 子域（研究语料+实测链提炼）15 张**：

1. steamcmd 成功三元判定：输出 Success+bytes>0+磁盘递归非空，失败残目录必删 〔高·已落地｜csharp_steam_workshop §1.4〕
2. steamcmd 退出码不可信，判定=输出行→退出码兜底；+force_install_dir 须在命令前 〔高｜同上〕
3. 真 IDM 体感=SteamKit CDN chunk 路线（manifest→并行默认 8+SHA 校验）；steamcmd 退化为单流=N/A 诚实降级 〔高·已落地｜idm §4.3/review_0.4.0〕
4. 续传重叠字节首尾比对（IDM 官方 FAQ）；2.0 标定 16B 三档校验全绿 〔高｜idm §1.3〕
5. 429 唯一开关=缺 Accept-Language（10/10）；从不带 Retry-After；冷却\>24s→旧 20s 退避偏短 〔高·本机环境移植需复验｜HANDOVER §6〕
6. 匿名元数据死路：GetPublishedFileDetails 匿名 result:9 空响应、IPublishedFileService 匿名 401→主源=社区 HTML+EnrichDetailAsync 回退+字段来源诚实标注 〔高·已落地｜csharp §3.1/e2e v8〕
7. 限流=会话累计天花板 ~117 请求（非间隔维度），恢复 ~20 次/120s→节流 1s+熔断（5 连败→60s 冷却→半开） 〔中·单环境需复验｜calibration_1 §B2〕
8. steamcmd 串行化（SemaphoreSlim）+句柄局部变量+kill 全树无孤儿；超时映射 SteamError 不挂死 〔高·已落地｜plan_stage3 D3.6〕
9. PCL2 质感=全自绘；WPF-UI 456 开放 issue→锁 4.3.0+回归把关仅作底座 〔高｜wpf_stack §2〕
10. UI 测试=FlaUI 5.0.0 UIA3+进程外启动+AutomationId+显式等待禁 Sleep；沙箱 testhost 崩→控制台驱动反射执行 〔高·已落地｜wpf_ui_testing §0/test_system v1.3〕
11. 环境门分层：沙箱 ACL 拒 %APPDATA%/Temp（假红）、前台锁吞点击、无交互桌面 UIA 挂→分层证据法+白天补跑，**环境阻断≠不可行** 〔高·qa 复测再证〕
12. 假绿治理：timeout→failure、demo 标题→failure、落盘按 PathService ApplicationData+「SWDM」 〔高·血泪｜e2e v6〕
13. 无读图工具时视觉验证=几何投影量化+径向像素采样+契约常量测试（SphereCameraFramingTests 4 断言）；看图能力 22:50 恢复后可作补充 〔高｜sphere_framing〕
14. 死钮修复模式：Navigate/GoBack/Initialize 三处 InvalidateRequerySuggested；未绑定=禁用≠死钮（StartGame 接 steam://run/{appid}） 〔高·已落地｜button_sweep/instruction_check〕
15. WCAG 实算：白字 on 薄荷绿 1.68/1.88 FAIL 禁止配对；禁用位 2.29 豁免 〔高｜contrast_real〕

**D 子域（四域报告跨域提炼）8+1 张**：

- XD1 防御拷贝 init setter 绕过：ctor `.ToArray()` 只守 ctor；`new T{}`/`with{}` 经 init setter 注入集合不拷贝，外部突变污染实例——新类型须双路径拷贝 〔高｜core.md §3-L5/C5-6〕
- XD2 自研驱动静默 skip=假绿：MemberData/ClassData 静默 skip 不执行却显绿；新测试只能 [Fact]/[Theory]+InlineData 〔高｜core.md P0-3〕
- XD3 bash 经 PS 5.1+UTF-16 陷阱：`&&` 非法；PS 级 `>` 写 UTF-16 判 binary；强制 `cmd /c "... > out.txt 2>&1"` 〔高｜qa.md〕
- XD4 TMP 工作区化治假红：Temp 下 UnauthorizedAccess 12 例假红→TMP 重定向后全绿；先治环境再判 bug 〔高｜qa.md〕
- XD5 并行构建锁污染基线：并行 dotnet 致 obj 锁竞争+交叉产物；qa 复跑须单一构建许可，他域自跑数字不采信 〔高｜qa.md/gui.md〕
- XD6 subagent 不可寻址：子代不在 send_message/list_agents 可达名单；指令须一次性自包含，增量只能 wave 后新开 〔高｜research.md §3〕
- XD7 守护测试复制常量=漂移盲区：FramingTests 复制构造器常量，产品常量被逐帧覆盖时测试仍绿；须断言运行期行为或共享单一常量源 〔中-高｜gui.md §5.4〕
- XD8 颜色扫描不覆盖 C#：球体硬编码 #3ED598（.cs:104）绕过 XAML 级 NoHardcodedColorTests=守护盲区 〔中-高｜gui.md §1.3/§5.4〕
- XD9（备）内容哈希刷新协议：PCL2 版本轮询+结果复用+哈希变化才刷 UI+统一刷新入口+失败显式重试，可映射新闻刷新（起评 15-30min） 〔中｜research.md §2.3-D3〕

## 附录 B · 2.1 议题输入（新闻/联动/打磨语料，captain 未认可前非既定结论）

1. 游戏识别真源可复用：storesearch 匿名可用（gmod→4000/l4d2→550）+350ms 防抖+最小 2 字+缓存 300s+在途取消——新闻模块 gameid 解析可直接复用 〔HANDOVER §6〕
2. 限流护栏须覆盖新闻拉取：非官方 Storefront API 限流更狠、低量级即 429——新闻频率纳入节流/熔断/缓存同套护栏 〔项目笔记 2026-09-23+csharp §3.3〕
3. 新闻列表 UI 抄 PCL2 瀑布流：ItemsControl+WaterfallPanel（AutoFit/MaxItemWidth 240/间距 14）+五段卡片+纯 MVVM 零动画；详情走 OpenReadCommand 〔sa1 §1〕
4. 异步富化时序坑：真名 2-4s 才到→轮询 ≤10s 等非 demo 标题，勿一次读快照误判；新闻详情同样适用 〔HANDOVER §8.8〕
5. 联动数据结构：IA 重构（游戏为中心，新闻=游戏下级分区）天然耦合；标签过滤须兼容新旧两套社区页结构（旧 TagsFilterForm input value / 新版 SSR loaderData JSON name）+ name≠display_name 〔项目笔记 2026-09-23〕
6. 体验打磨已验证参数：IME 处理（InputMethod.IsInputMethodEnabled=False）、操作钮必须在窗口可见区内（几何断言，y887>809 教训）、即时反馈三档裁决阈值 150ms 待桌面标定 〔review_0.5.0 §三②〕

研究矩阵指针：新闻 D1-D12 / UI M1-M7+P1-P6 / 工坊链 A1-A15 / 26 项参数重标定 / 8 弯路嫌疑 / 17 待复验 → `takeover_2.1\research.md`。

---

**文档结束** · docs-lead · 2026-10-08 23:2x · 下一动作：各域报告齐备 + gui wave2 填 R 判定后填充 DEV_PLAN_2.1.md → captain 认可 → 2.1 开发 → 关机令收口。
