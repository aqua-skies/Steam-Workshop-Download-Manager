# R16 当前验收矩阵（2026-12-12）

**当前Final未签收，未正式发布，关机门未完成。** Dec07旧快照摘要 `34112E9DEA9BCFF9387BF03D897BC55130A15B6D36004D89C5026186D4BD58C2`。下表区分文件级实证、driver结果及真实GUI证据，空缺不记PASS。`artifacts/leader-dec07-final-status.json`已结束且聚合退出1：UI首轮559/0/0/0、第二轮556/3/0/0，退出码分别0/1。三失败为E2E完成详情NotNull（外层Assert.Empty）、Feature.Row_Speed_Eta完成详情NotNull、SettingsSaveBehaviorTests.Only_Changed有效代理探测Expected 2 / Actual 1。12/12 Logo已补返回主页Command/名称/ToolTip，源码已变化，旧摘要结果不覆盖当前源码。12/12桌面恢复经过：此前因12/7 Esc中断后未明确恢复控制而被自动审批拒绝；用户随后已明确允许恢复桌面验收，现已恢复，不再等待授权。

| 场景组 | 当前实证与边界 | Final仍需实际操作/证据 | 状态 |
|---|---|---|---|
| 1 当前候选启动/安装升级读回 | final-package-context有同源三资产；final-upgrade-applied证RC6安装升级0、DLL匹配、credentials哈希不变，config本不存在；final-portable-verified证新中文ZIP及RC6中文便携升级0、DLL与预置实际GUI配置hash保持 | 分别启动新便携/升级便携/安装版；核对游戏收藏已读读回，保存设置→重启、数据仍在current外。fixture预置不等于RC6现场操作 | 文件级已证；交互待验 |
| 2 全按钮主旅程 | 旧快照有真实浏览、下载暂停恢复完成及落盘证据，非Final全按钮签收 | 首绑/两态→游戏→排序筛选分页详情→下载暂停恢复取消失败重试完成打开目录；快切不丢全局任务；两级返回；每键enabled/真实效果/反馈/前后图逐项登记 | 待Final复验 |
| 3 新闻/价格/库关联 | 旧RC6关联Mod真实落盘、旧报价CN/US及收藏详情更多实证保留；当前后台Steam/Core/Downloads两轮各600/148/223，均0fail/skip/inc，但不代GUI | 新闻更多正文/收藏已读跨库与重启；断网缓存恢复；关联Mod身份校验入队落盘；价格来源时间陈旧币种链接/缺配置；库单行全量风险确认及取消零入队 | 待Final复验 |
| 4 体验/关闭审阅 | 旧主题/减少动态实机证据不外推；12/12独立900ms/600ms hold对照24.783333秒/693帧显示卡片变暗至近消隐，非产品160ms方案签收；旧未清晰淡出反证保留 | 900×600/810×470/最大化，双主题/减少动态，按住释放连点键盘/反向导航/最小化恢复；160ms硬上限修订已有两轮Shutdown各18/0，首次正式录制错配/超时排除；待正式三次录像及中间帧、DPI、遮挡可读性审阅 | 关闭未签收；整体待验 |
| 5 最终验收/发布 | 四严格构建及自检均0；当前Final后台六轮0；UI首轮559/0/0/0、第二轮556/3/0/0，聚合退出1；12/12源码已有Logo变更 | 完成详情两项失败定位及实体点击复验；设置修复纳入最终同源四模块完整两轮零fail/skip/inc及独立日志/exit；本矩阵展开至每页次级按钮；三原则终评、bug两轮、props/CHANGELOG/tag同步、release/tag推送及交接 | 待验；未发布 |

12/12定向冻结：`artifacts/leader-dec12-targeted-status.json`摘要 `14D33A5EE61159C5D2BB0DA9D2E59A6710706557878DFAC628DFABD221DC9284`。Config/Settings已修复，`leader-dec12-settings-result.json`保留3份source hash及RED/GREEN证据；9设置用例×21轮＋15存储用例×6轮＝279次执行（非279独立用例），均0fail/skip/inconclusive。Release严格构建0警告0错误；Shutdown全族两轮各18/0/0/0；Completion VM命令前缀16/0/0/0，不代替物理点击。当前摘要尚无四驱动完整两轮回归或新包，旧候选不覆盖。

正式160ms关闭首轮尝试未验收：PID25076（中文Temp Review Root）虽UIA识别为SWDM，截图却是聊天，重新激活/选择仍错配，未发送close/click；`dec12-product-close-round1.mp4.json` encoder timeout、退出1，排除验收。进程仍存活；已请用户将SWDM切到前台并确认，当前等待可见状态回复（恢复桌面授权已获得）。三次正式录像及Completion实体点击仍待验，独立900/600阳性对照不升级为正式通过。

独立900/600对照证据：`artifacts/dec12-present-hold-control.mp4`及`.mp4.json`，24.783333秒/693帧；显示变暗至近消隐，仅诊断不计正式签收。原自然配置错误5外部持有者仍未知。

每按钮必须记录：页/按钮/前置状态/实际点击及结果/enabled合理性/反馈/前后截图路径/读图结论/源码摘要。网络失败或未审截图不得记通过；截图必须确认属于SWDM当前窗口。旧薄荷配色、占位页面及Resume旧断链描述只作历史，不据此重做已实现功能。以下旧骨架不代表当前状态。

---

## 历史骨架与当时方案（原文保留）

# SWDM 2.1 R16 全按钮白天专场扫描矩阵骨架（qa 域规划产物）

> 依据 qa.md §5.1.1(L97-105)。生成时间 2026-10-11 02:2x，作者=qa-lead-v2。
> 本文件=骨架/占位，**非实测结果**；实测在白天专场（三要素）执行，结果回填本表+截图存档本目录。

## 0. R16 原文（判据，逐字）

"所有按钮（含次级页面）全测试、都要有反馈、都要截图。"（R1-R16 用户原始 UI 指令，2026-10-08 公开）

三断言（每按钮逐条）：
1. **enabled 合理性**：CanExecute 逻辑与状态机一致（禁用≠死钮；恒 enabled 必须有动作）。
2. **点击真实反馈**：命令链触发真实状态变迁/导航/数据变化（非仅 UI 文字）。
3. **截图存档**：本目录 `r16_<page>_<button>.png`，读图最高优先（提示词五问模板，见 §7）。

## 1. 扫描范围（非增量，IA 后全页重扫）

锚定行=2.0 基线 8 页（swdm2/docs/process/button_sweep_2.0.md，103 行全表）：
- 窗口级 MainShell 9 钮（Home/Browse/ModDetail/Downloads/Library/Settings/GameSelect/Back/Minimize/Close）
- SphereHomePage / WorkshopBrowsePage / ModDetailPage / DownloadsPage / LibraryPage / SettingsPage / GameSelectPage

2.1 新增页占位（模块落地后补行，落地前不存在）：
- **NewsPage_***（新闻模块 ISteamNews+RSS 降级，DEV_PLAN 支柱三；src/Swdm2.App/Ui/Pages/ 尚无 NewsPage.xaml）
- **PricePage_***（价格双渠道 ITAD+LLM，支柱二；尚无 PricePage.xaml）
- **IA 新页**（M-IA2 GameHubPage 及 IA 链后续页；落地即补行）

次级页/对话框（含=逐按钮测）：
- DownloadCompleteDialog / ProxyConfigDialog / SteamGuardDialog（src/Swdm2.App/Views/）
- 下载行级操作族（暂停/取消/重试/打开目录/清理/Resume=死钮族专项 qa.md §5.2）
- 设置分组（SmartScreen 提示卡=非按钮文字+三个更新钮）
- 详情依赖行（列表项无按钮，契约保持校验）

## 2. 2.0 基线锚定行（摘录 button_sweep_2.0.md，重扫对照）

| 页 | 2.0 已测锚点 | 2.1 重扫重点 |
|---|---|---|
| 窗口级 | 9 钮全 ✅ | BackButton 双栈两级返回（M-IA1 GoBack 游戏栈优先）+GameSelect 钮入 IA 链 |
| SphereHome | StartButton steam://run+未绑定禁用、DownloadModButton、贴图 TileClicked | 贴图点击→IA 新主旅程（球体→GameSelect→确认→ModDetail）；R14 球体细侧交互 |
| WorkshopBrowse | SwitchGame(t67)/详情/下载/重置/分页/缩略图/示例横幅 | SwitchGame 经 SwapDirect 新路径；9df149e 矛盾族（筛选/分页/Reload 可用性刷新） |
| ModDetail | DownloadButton/ReloadButton/示例横幅 | Reload 可用性刷新断言；IncomingPage=GameSelectPage 的 IA 路径 |
| Downloads | 行操作状态机 10/0 | **Resume 活死钮族**（DownloadTaskRowViewModel.OnResume src:116-117 只改 StateText 未接 DownloadScheduler.ResumeAsync）断言=状态真实变迁 |
| Library | Refresh/CheckUpdates/EnqueueAll/OpenDirectory | 角标/Hint/行标记刷新一致性 |
| Settings | Save/搜索联想绑定/Update 三钮/主题代理 | 配置变更后即时换皮验证 |
| GameSelect | ConfirmButton 有候选→StatusHint+导航 | **确认选择=新主旅程 P0 关键节点**（R1 当年最大罪状"确认选择无响应"） |

## 3. 执行条件（三要素+多重稳定轮）

- 用户在场桌面会话 + 真鼠标键盘（R1 对齐；qa-20 桌面通道）
- 多重稳定轮：连续多轮全按钮零 fail 才过；EXIT=-1 间歇（网络/限流导致）单列不计 fail，但须复测
- 读图最高优先：read_image/modlens_read_image 多试（超时 200000ms 亦常见）；失败入 sweep_2.1/unread/ + 报告写明位置
- 串行执行（obj 锁竞争教训）+单一 dotnet 构建许可+错峰

## 4. 环境诚实降级条款（沿用 2.0）

- 真源网络不可达时 ENV-DOWNGRADE（BrowseRealSource 类）=合法 PASS，但同断言须逻辑层单测覆盖+在线环境复跑
- 沙箱 SP-3：%LOCALAPPDATA%\Temp 只读 ACL→TestScratch/TempRoot 工作区化（.dtmp/ui-scratch，env SWDM2_TEST_TMP）
- 夜间禁 FlaUI/UIA/物理输入→本专场=白天场

## 5. 与其他门的耦合

- 依赖：IA 页面落地（M-IA2+）→全页重扫非增量；NewsPage/PricePage 模块落地→补行
- 被依赖：发布门（qa.md §5.4）收口六条（§8）之一=R16 全绿
- 数据对照：旧基线 Core 118/0+Downloads 114/0+Steam 357/3（wave-E 关账终态 sn3_d10.txt；3 fail=Online 夜间阻断留白天复验，复验绿即 360/0）+Ui 动画门 51/0+ZZ 10/0+死钮 2/0

## 6. 派工预案（待 captain 确认数字）

qa 数字 subagent ≥2 作用域不重叠：
- sub-A=窗口级+ SphereHome + WorkshopBrowse + ModDetail（导航与浏览链）
- sub-B=Downloads + Library + Settings + GameSelect + 次级对话框（状态机与设置链）
读图五问模板逐字注入两单 prompt。

## 7. 读图五问模板（提示词固定）

"真实地客观地判断美观性；写出改进方向。"附五问：①布局是否对齐 ②配色是否符合 R11 活跃轻松轻盈（薄荷清晨对照）③是否有遮挡/截断 ④按钮是否看起来可点击（enabled 视觉区分）⑤改进方向一条以上。
