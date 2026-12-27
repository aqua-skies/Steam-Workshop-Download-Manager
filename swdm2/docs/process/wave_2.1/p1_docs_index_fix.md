# P1 落盘执行报告 · docs 域索引修正与降级标注

日期 2026-10-10 23:45 · 执行人 docs-lead-v2 · 依据：前任 docs-lead F2 审计（交接任务书完整副本）
状态：**已落盘并回验，报 captain 验收**。零产品代码、零 git 写操作（docs 域边界）。

## 0. 与任务书的偏差（设计对照纪律，先声明）

1. **路径前缀**：任务书四处写 `swdm2/docs/...`；实体全部在**根 `docs/` 树**——`docs/HANDOVER_NEXT_AI.md`、`docs/research2/`、`docs/design/`。swdm2/docs/ 下无这些文件（经 `ls` 实证）。已按实体路径执行。
2. **行数口径**：任务书引用行号/行数（HANDOVER 278 行、csharp 346 行、design_tokens 342 行、visual_language_study 205 行）与 read 工具实测**全部一致**；PowerShell `Get-Content | Measure-Object -Line` 在本机对 CJK md 计数系统性偏低（146/185/231/125），已弃用该口径，以 read 工具 total + Select-String 行号为准。
3. **事实核验**：根目录 `research/` 确不存在（根列表实证）；`legacy/research/` = 12 md + 1 py（husko_bot.py）+ 3 html（_browse*.html）+ `_tmp/`；HANDOVER:277 三份被引文件（steam_429_403_research.md / steam_429_download_research.md / steam_game_search.md）全部在位。

## 1. A-2 四行索引修正（全部落盘 + 回验）

| # | 文件:行 | 旧 | 新 | 回验 |
|---|---|---|---|---|
| 1 | docs/HANDOVER_NEXT_AI.md:57 | `` `research/` ``（1.x 期 Steam 实测） | `` `legacy/research/` ``（1.x 期 Steam 实测） | read 回显 ✓ |
| 2 | docs/HANDOVER_NEXT_AI.md:277 | `research/steam_429_403_research.md` + `steam_429_download_research.md` + `steam_game_search.md`（部分在 legacy/research/) | 三段路径全加 `legacy/research/` 前缀，「部分在 legacy/research/」替换为「实体全部在 legacy/research/；根目录 research/ 不存在」 | read 回显 ✓ |
| 3 | docs/research2/csharp_steam_workshop.md:241 | `docs/research/steam_429_403_research.md` | `docs/legacy/research/steam_429_403_research.md` | Select-String 旧模式 0 hit ✓ |
| 4 | docs/research2/csharp_steam_workshop.md:345 | 同上 | 同上 | 新模式 2 hit ✓ |

证据链：legacy/research/_reverify_2026-10-09.md §0（前任证据）+ 本轮 ls 实证三文件在位。

## 2. B 两份降级标注（逐字插入，落盘 + 回验）

- **docs/design/design_tokens.md:2**（完全被取代）——QSS 令牌体系（对应 swdm/resources/qss/*.qss + swdm/gui/design_system.py，1.x 路径）已被 `swdm2\docs\visual_system_2.0.md`（v1.4 §1.2 亮/暗 21 令牌全表+WCAG 实算）取代，仅作 1.x 历史设计记录。
- **docs/design/visual_language_study.md:2**（部分被取代）——「PySide6/QSS 实现路径」与 1.4.2 视觉试点定位被取代；§7 PCL2 源码实测数值仍为该规格依据之一，引用数值一律以 visual_system_2.0.md v1.4 为准。
- 依据：design_tokens.md:4/:11 引用 1.x 迁移前路径；visual_language_study.md:5 定位 1.4.2 试点；docs.md:43「已被 visual_system_2.0 v1.4 取代，需降级标注防误引 QSS 令牌」。
- 回验：两文件各 1 处「状态标注」hit ✓。

## 3. C 七条处置记录

| # | 处置 | 落盘 |
|---|---|---|
| ① | 计数统一：swdm2/docs/process/takeover_2.1/docs.md:49 `legacy\research\` 10 篇 → **12 篇**（实测 12 md）；「待 docs-lead 修索引」→「已由 docs-lead-v2 修正（2026-10-10）」 | ✓ |
| ②③④ | = A-2 四行 diff | ✓ |
| ⑤ | design_tokens.md:4/:11 迁移前路径随 B-1 标注自然降级，不改路径 | ✓（标注即处置） |
| ⑥ | legacy/docs/research/plan_1.4.2_impl.md:4-8 内部交叉引用按 legacy 实体校正：plan_1.4.2_draft / core_audit_1.4.2 / ux_audit_1.4.2 / competitor_research_1.4.2.md → legacy/docs/ 前缀；sefrawe_backup_verify.md → legacy/docs/research/ 前缀；swdm/、tests/、本文件位置（docs/research/ 下）→ legacy/ 前缀（实体经 legacy/docs 递归枚举核实） | ✓ |
| ⑦ | spike_report.md「未读」清除：docs.md:50 未读 → 已补读（t4 5/5 冒烟全绿）；docs.md:251 未读声明移出该项并注移出原因 | ✓ |

共 11 处编辑：A-2×4 + B×2 + C-①×1 + C-⑦×2 + C-⑥×3。

## 4. 到任回执四条（24h 内）

1. **材料读毕**：docs/HANDOVER_NEXT_AI.md 全文（278 行）；swdm2/docs/process/takeover_2.1/docs.md §0-§1.3（1-70）+ §4-§5（228-259）；docs/research2/csharp_steam_workshop.md 编辑区间（236-247）+ grep 全文 research 命中；docs/design/{design_tokens,visual_language_study}.md 头部；legacy/docs/research/plan_1.4.2_impl.md 头部（1-12）；legacy/research 与 legacy/docs 全量实体枚举。白板 PLAN.md + 交接账本 22:32 经记忆注入快照读取（盘路径在 .dsh-memory/workspaces/.../handoff/，swdm2/handoff/ 路径不存在）。**未通读**：takeover_2.1/docs.md 39KB 全文（读了关键区间）、DEV_PLAN_2.1.md v1.1 全文（经 docs.md §0/更新注记与注入快照覆盖）；后续按需取用，不影响 P1 执行。
2. **P1 执行计划与结果**：见 §1-3，计划=逐条 read→edit→回验（同一轮内落盘+发摘要，吸取前任「先 memory 后落盘」教训）；结果=11 处编辑全绿。
3. **自检循环挂载**：后台 sleep job `bash-315`（1050s）→ 完成通知唤醒 → 声明「存活+一句话进度/卡点」→ 重挂 timer；上下文健康检查并入心跳（三触发条件：上下文满且压缩无效 / 压缩 >30min / 压缩报错 ≥3 次 → 整理材料落盘 → 报 captain 批准继任）。
4. **域 pending 全清单**：
   - **P1 验收**（本轮，4 diff + 2 标注逐条核对 + 7 项处置记录，见 §1-3）
   - **HANDOVER_NEXT_AI.md 2.1 收尾全文刷新** + 归档至 `docs/archive/HANDOVER_NEXT_AI_2.1.0.md`（失真清单 #1 版本锚点 / #3 三同步措辞 / #6 项目归档状态 / #10 Result 双参 / #11 %LOCALAPPDATA% 归属 / #12 84 测口径 / #13 AsyncCache TTL + 团队段旧三域制 + E 索引 review 路径 #7/#8）——关机前完成（HANDOVER:7 既定条款）
   - **规格五件套随版本更新**（发布门核对项=文件头版本号与 Directory.Build.props 一致）
   - **wave_2.1/ 各域报告落盘规范与目录治理**（持续）
   - **legacy 14 篇未逐篇精读**（未发现 1.x 游戏新闻专门语料）——新闻模块如需 1.x 语料再排
   - **docs.md 三议题草案**待 2.1 收尾讨论（①CHANGELOG/版本号同步 ②文档归档策略 ③HANDOVER 更新传统）
   - **demo/ 悬空删除待用户确认**（captain 裁决保持不动；docs 域记账，非动作）

## 5. 环境层教训（交接无损，供后续 docs 域 agent）

- 本机 `bash` 工具实际经 **PowerShell** 执行：`&&` 无效须用 `;` 分隔。
- CJK md 文件经 Get-Content/Select-String 控制台输出**乱码**（显示层，非文件损坏）；内容核对一律用 read 工具（编码正确 + 行号权威）。
- 行数计数 `Measure-Object -Line` 不可信（对 CJK md 系统性偏低）；用 read 工具 total 或 Select-String 行号。
- 工具往返延迟 10-19 分钟/步：编辑必须批次化（一轮内 read→edit→verify→落盘报告→再发摘要）。
