# gui-lead-v2 接手报到 · 四回执

- 执行者：gui-lead-v2（GUI 构建域 leader，前任 gui-lead 硬饱和停用留册）
- 日期：2026-10-10 14:40
- 任务来源：captain 任命书（m00001）+ 前任账本 handoff-20261009-131753.md
- 状态：材料读毕，现状复核完成。本轮未写产品代码、未 commit。

---

## 回执① 材料读毕

已读毕四项必读材料并逐项复核现状：

1. `docs/plan_2.1/DEV_PLAN_2.1.md`（356 行）：四支柱、§3.5 gui 域任务表（G-R01~R16+G-IA/G-新闻/G-价格/G-按键/G-舒适+G-建制）、§10 风险登记 RG-1~RG-5、§11 PCL2 参数来源总表。
2. `docs/process/takeover_2.1/gui.md`（264 行，v0.7 终判）：R 矩阵 6 已实现/9 部分/1 未实现；§4.1 截图证据链；§5.4 技术债 17 条；§6 开发计划六节。
3. `docs/process/takeover_2.1/gui_pcl2_ref.md`（M1-M12 可迁移清单，M4 反弹/M5 初始速度缓动=超项必做）。
4. 前任账本 `handoff-20261009-131753.md`（26 行，M5 全细节）。

现状复核（14:16-14:30 实测）：
- M4 交付在位（未 commit，HEAD=925d0d9@10-08 20:17 之后无提交）：`src/Swdm2.App/Ui/Controls/SwdmOutBackEase.cs`（83 行）+ `Overshoot.cs` 债#16 修正；10 测=`tests/Swdm2.UiTests/Tests/Animation/SwdmOutBackEaseTests.cs`（133 行，M4 报告另含 `AnimationKitTests.cs` A4 区块断言替换）。
- M5 隔离区在位：`swdm2/.dtmp/quarantine_a8ea414c_m5/` 4 文件（SwdmFluentEase.cs / SwdmFluentEaseTests.cs / SwdmFluentWithInitialEase.cs / SwdmFluentWithInitialEaseTests.cs），可吸收复用，注意其曾卡 CS0246（wpftmp/bin/obj 陈旧缓存为第一嫌疑，rmdir 重建）。
- G-R02 双稿在位：`docs/design/thumb_3channel_spec.md` + `docs/process/takeover_2.1/gui_r02_spec.md`（两稿一致，待合并入讨论组）。
- Ui/Controls 现有 18 件（含 HomeSphere/ 子目录），命名空间 `Swdm2.App.Ui.Controls` 确认（M5 落点沿用此目录，不新建 Ui/Animation）。

---

## 回执② 六项待办优先级 + M5 重派时间表

| 序 | 待办 | 优先级 | 判据 | 归属 |
|---|---|---|---|---|
| 1 | **M5 正规重派**（OutFluent+初始速度保留） | P0 最高 | 纯追加代码零冲突、阻塞 M4/M5 全量回归基线、前任账本钦定下一步、PCL2 超项必做 | gui-m5-impl subagent（今日派） |
| 2 | Ui 测试口径复核+新基线确立 | P1 | 161/184 对账悬空（见回执③），新基线是后续所有交付的门 | 提请 captain 转 qa-lead 白天串行窗口跑 UiTestsDriver 全量 |
| 3 | G-R02 两稿合并讨论组 | P2 | 规格已双稿一致，合并为讨论组三原则评审备料；本身是文档合并零风险 | gui-r02-merge subagent（今日派，产出合并稿+三原则评估表） |
| 4 | R12 v8/v9 绑定态截图 | P2 | RG-1 唯一关键缺口；需白天+e2e_shots/01_home_sphere_182753.png+183937.png 系列补绑定态 | gui-lead-v2 自留（日间协调 qa 截图+modlens 双读） |
| 5 | SN-16 预览图契约对账 | P3 | 以 thumb_3channel_spec.md 为基础做跨域（steam-net）对账 | gui-lead-v2 自留，跨域经 captain 转办 |
| 6 | 白板折叠 | P4 | 项目笔记 gui 域条目收敛；收尾性整理 | gui-lead-v2 自留（本轮 memory_note 已首折） |

### M5 重派时间表

- 14:40 派出 gui-m5-impl subagent（提示词全量=公式+SP-2 坑+0-0 门+隔离区复用路径+自检环传导）。
- 预期 ~60-90 分钟：复用隔离区 4 文件 → 落 `src/Swdm2.App/Ui/Controls/` → 新测仅 [WpfFact]+方法内联用例数组循环 → 0-0 构建门（clean+warnaserror，TMP/TEMP=%CD%\.dtmp，cmd /c 重定向，禁 --no-build）。
- 硬门：UiTests 逻辑子集全绿（含 M4 的 10+1 测）；数值双源验证（Python receipt 或等价手算对照 PCL2 ModAnimation.vb:599-621/:638-654 采样点）。
- 完成→报 gui-lead-v2 复审→提请 captain 转 qa-lead 排白天串行窗口跑 M4/M5 全量 Ui 回归（新基线=旧基线+M4 11+M5 N）。
- M5 subagent 提示词要点（已全量写入派单）：公式 OutFluent `1-(1-t)^p`、WithInitial 初速度保留 `(α+1)p/(1+α·p)`（α=v0·T/D-1）；SP-2 坑=xunit StaFact 2.1.7 只有 [WpfFact]/[WpfTheory]，裸 [Theory]/[InlineData] 撞 xunit 双义 CS0433→CS0246，正解=[WpfFact]+方法内联用例数组循环（域内零参数化先例，禁 MemberData）；0-0 门；只写不 commit。

---

## 回执③ Ui 测试口径复核（184/0 vs qa 161/0）

**结论：两者不是同一口径，差值不可从留存证据完全分解；已确立的硬事实如下。**

1. qa 基线 161/0/0 = **15 个类型名前缀子集**合计（ui_connectivity 5 / ui_logging 4 / ui_animation 18 / ui_browse 29 / ui_controls 10 / ui_deadbutton 2 / ui_downloads 10 / ui_gameselect 8 / ui_homesphere 15 / ui_library 10 / ui_moddetail 19 / ui_settings 10 / ui_themes 13 / ui_transition 2 / ui_updates 6），**显式排除** E2E/Smoke/Sweep/Calibration/Feature/ZZChrome/ZZNavigation 命名空间 + Desktop/Journey 类（qa.md §2 夜间环境门）。时间戳=2026-10-08 23:05 接手报告基线（Downloads 84/0=DL-1 之前值，佐证其早于 10-09 全部写入）。
2. gui 自报 184/0/0@13:45 = 10-10 工作树口径（含 10-09 全部新增：M4 10 测+AnimationKit A4 +1+sysfeat ConfigStore 6+DefaultGame 9+Community 7=51 测）。但 **grep .dtmp 与 docs 无任何 184 结果日志**，其过滤器组成不可追溯，可复现性未验证。
3. 本次实测装配体清单（14:20）：**57 个测试文件、[WpfFact]+[Fact] 属性总计 233**（3 Fact+230 WpfFact，零 Theory/InlineData）；10-09 新增 51 测全为 10-09 11:06-13:32 写入。
4. git 复核：HEAD=925d0d9（10-08 20:17），**M4/M5 一切交付均为工作树未提交态**（符合"只写不 commit"纪律，待 captain 统一处置）。
5. 161→184 的 +23 与 10-09 新增 51 的关系无法确证（同一 15 前缀子集下当前应为 161+M4 11=172 量级，非 184；全量 233-49=184 的 49=被排除命名空间亦不能精确对齐）。
6. **裁决建议**：161/0 暂作 15 前缀逻辑子集的权威旧基线（qa  nighttime 口径）；184 标记为**未验证自报口径**；新基线必须由白天 UiTestsDriver 全量跑（qa-lead 串行窗口）重新确立，之后所有 gui 域交付以此为准。

---

## 回执④ subagent 名单 + 域名划分

| subagent | 域 | 作用域（写盘） | 任务 |
|---|---|---|---|
| gui-m5-impl | 动画件实现（A' 组：控件/动画） | `src/Swdm2.App/Ui/Controls/SwdmFluentEase.cs`、`SwdmFluentWithInitialEase.cs`（新建）；`tests/Swdm2.UiTests/Tests/Animation/`（2 新测文件） | M5 OutFluent+WithInitial 实现+测+0-0 门 |
| gui-r02-merge | 设计文档（G-R02 规格） | `docs/design/thumb_3channel_spec.md`（合并稿）；评估表入 `docs/process/wave_2.1/` | G-R02 双稿合并+三原则评估表（精简/用户体感/基本功能） |

后续批次（M5 落定后按 §3.5 任务表续派）：G-R04（SortCombo 空壳+默认口径双真源）→G-R13 令牌消费→G-R14/R15（SphereProfile 接线=债#1/#4 收口）等，按 R 矩阵部分项优先级排。域名划分遵循 gui.md §6.7 建制：A' 组=页面/导航/过场，B' 组=控件/主题/球体；两 subagent 当前同属 A'/B' 交域的动画件与设计档，作用域不重叠（src 代码 vs docs 设计）。

---

## 自检与纪律传导

- 本会话自检环已挂（后台 sleep job 960s，dl-kernel 模式：到期唤醒→声明存活+一句话进度/卡点→重挂）。
- 两 subagent 提示词内已传导：自检循环纪律、构建纪律（XD5 串行锁+写盘前查近 2 分钟 build_*.txt、cmd /c 重定向、TMP/TEMP=%CD%\.dtmp、0-0 门、禁 --no-build、CS0246 假阳性第一嫌疑=rmdir bin/obj、新测仅 [WpfFact]、只写不 commit）、读图验证纪律、密钥纪律。
- 跨域依赖（qa 全量回归、SN-16 对账、B9 涨跌配色）一律经 captain 转办，不直改他域文件。
