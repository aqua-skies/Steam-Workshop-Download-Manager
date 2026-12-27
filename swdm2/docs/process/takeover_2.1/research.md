# SWDM 2.1 · 竞品研究域 · 领域接手报告与 2.1 计划草案

> 生成：2026-10-08 22:50 · 作者：research-lead（次级 leader · 竞品研究域）· 上级：captain(lead)
> 状态：**只规划不写代码**。本轮无产品代码改动、无 git 操作、无 commit。唯一写入文件=本报告；另三份 digest 落于研究域自身目录。
> 附件（摘要原文）：`docs/research2/notes/digest_2026-10-08_A_download_competitors.md`（工坊下载类竞品）· `digest_2026-10-08_B_content_benchmarks.md`（内容与体验类标杆）· `digest_2026-10-08_C_ui_price_design.md`（UI/价格类设计）
> **域边界裁决（captain 2026-10-08）**：本域 ITAD/UI 研究保持**外部口径**（功能矩阵 / ToS / 竞品同构 / 设计模式 / WPF 取向线索，落地于 `docs/research2` 供 DEV_PLAN 引用）；**接入侧契约（匿名实摸、接入契约、DTO）归 steam-net 域**；C digest 与 steam-net 实现契约交叉引用（锚点=`digest_2026-10-08_C_ui_price_design.md`），本域不做接入级实摸。
> 证据强度约定：A=一手全文实证 / B=二手或部分实证 / C=弱实证 / D=未取到（标"待复验"，不得据此下"不存在"结论）

---

## 0. 摘要

本轮为 2.1 规划阶段竞品研究域接手轮。任命 3 名研究执行 subagent（A=工坊下载类竞品、B=内容与体验类标杆、C=UI/价格类设计，子域互不重叠），两阶段工作（先消化既有研究出"覆盖/未覆盖/可复用/待重标定"地图，再做新一轮主动调研）。三个最具决策价值的结论：

1. **新闻模块可做成零账号零 key**：ISteamNews/GetNewsForApp v2 匿名 200 实测（结构化字段齐备），store app 新闻 RSS 匿名 200 作降级通道；与"游戏为中心 IA 重构"天然对齐（appid 同时是新闻订阅键与工坊关联键）。
2. **game-centric IA 最佳同构=Prism Launcher 对象作用域分区 + Steam 库"选定即达"**：SWDM 映射=球体 L0（选中即进）→ 游戏主页 L1（GameId 参数化页）→ 分区 L1 内 tabs，主路径 2 步达工坊；无需结构改造。
3. **价格模块 ITAD 渠道可行**（OpenAPI A 级全文实证；ToS 明文允许自有源扩充=本地大模型渠道合规依据），但 **SWDM 核心差异化定位（"无需账号/无需拥有游戏"）已被 2026 新项目群占据**，2.1 竞争筹码须落在体验（PCL2 UI + IDM 体感 + 速度）与内容（新闻聚合）。

---

## 1. 领域接手报告

### 1.1 领域范围与团队

- **领域路径**：`docs/research2/**`（竞品与标杆情报）、`legacy/research/`（1.x 期 Steam 实测，只读参考）；持续主动调研同类工具（GitHub 扫描：Steam Workshop 下载器 / mod 管理器 / SteamCMD GUI / 新闻聚合类）；产出对象 SWDM 的可迁移建议 + 可行性分析。
- **禁碰边界**：`src/`、`tests/`、`swdm2/docs/`（本轮唯一例外=本交付文件，由原任务指定）、`docs/design/`、`docs/HANDOVER_NEXT_AI.md`（只读必读，已读全文含第二部分工程地图）。
- **团队**（任命后第一时间上报 captain）：
  - A（id `7d177803-ee0f-465b-aeec-d3323c2ff74e`）= 工坊下载类竞品（Steam Workshop 下载器 / mod 管理器 / SteamCMD GUI）
  - B（id `e8d01dea-ac95-44d0-ba91-374da63ecaae`）= 内容与体验类标杆（Steam 新闻聚合工具 / 游戏资讯站 / PCL2 皮肤与 IDM 下载体感）
  - C（id `f3636a1a-2023-4eef-b14c-f0b3eefeb745`）= UI/价格类竞品与设计（captain 点名委派任务：启动器 game-centric IA + 价格/史低展示 + WPF 实现线索）
- **工作方法**：两阶段；证据分级；参数类结论一律标"待重标定"；网络失败一律标"待复验"不下"不存在"结论；结论与既定方案逐条对照。

### 1.2 研究资产盘点（含交接索引修正）

- `docs/research2/` = 10 文件：`pcl2_pages.md`(1437 行)、`pcl2_modules_controls.md`(491)、`pcl2_xaml_patterns.md`(815)、`wpf_stack.md`(319)、`wpf_ui_testing.md`(451)、`idm_download_kernel.md`(273)、`csharp_steam_workshop.md`、`notes/sa1_top_tools.md`、`notes/sa5_launch_saves.md`、`_oklch_calc.py`。
- `legacy/research/` = 15 文件：`competitor_analysis.md`、`workshop_api_research.md`、`steam_429_403_research.md`、`steam_429_download_research.md`、`steam_429_research.md`、`steam_game_search.md`、`steam_tag_filter_research.md`、`bypass_ownership_research_1.4.1.md`、`speed_usability_research_1.4.1.md`、`provider_research.md`、`provider_adaptation.md`、`husko_bot.py`、`_browse_2024.html` / `_browse_legacy.html` / `_browse_snapshot.html`（HTML 快照）。
- **修正事实（重要）**：交接文档 §E 索引所写 `research/steam_*.md` 等路径，工作区根 `research/` 目录**实测不存在**（`dir /b research` = File Not Found），其实体全部位于 `legacy/research/`。已向 A 组修正读取范围（A 已按校正路径消化）。建议 docs-lead 同步修正交接索引。
- 本轮新增交付：三份 digest（研究域自身目录 `docs/research2/notes/`）+ 本报告；`swdm2/docs/process/takeover_2.1/` 目录本轮建立（与其他域 takeover 报告并列）。
- 环境注记：B 子进程在最终消息投递时遇传输层故障（进程状态标 failed），但其 digest 已完整落盘并被 research-lead 直接读取验证（206 行，五节+诚实声明齐全），**交付不受影响**。

### 1.3 已有研究地图

#### 1.3.1 已覆盖（可直接复用的事实类结论富矿）

- **工坊下载侧（14 类工具，主干来源 `legacy/research/competitor_analysis.md` + `csharp_steam_workshop.md`）**：SteamCMD（事实标准底层）、WorkshopDL（大小切换多后端）、SCA（C# WPF 最贴近的源码级参考：进程参数/正则/成功三元判定/DPAPI/Steam Guard 两阶段）、DepotDownloader/SteamKit2（唯一真分段路线，CDNClientPool/-max-downloads 8）、SteamCmdWrapper（备份清除）、包装器群（Streamline/PyShopDL/SCMD2/VSE）、管理器（Arma3/Vortex）、代下倒闭史（io/download 两家，2022 封号潮+2026 域名出售）、GGNetwork（唯一可用匿名代理 CDN 直链）、速度对照三家（持久化缓存/批量 POST/健康门/增量比对）。
- **1.x 实测基线**：429 唯一开关=缺 Accept-Language（10/10 复现，与速率无关）；429 响应从不带 Retry-After，冷却 >24s；403 本机无法复现=IP/边缘层（不可控，疑似共享代理出口被封，未确证）；门控边界仅 `/sharedfiles/filedetails/`；IPublishedFileService/GetDetails 匿名=401 死路；GetPublishedFileDetails/GetCollectionDetails 匿名可用、GetFileSize 已 404；storesearch 匿名可用（~550ms）+连接熔断（12 连发 2-3 成功，静置 15s 恢复，非 HTTP 429）。
- **体验侧（docs/research2 六文件）**：PCL2 双栏手工列表（放弃 ItemsControl 虚拟化换逐行交互完全控制+SharedSizeGroup 跨项对齐）、动画单引擎+计数器闸门（AniControlEnabled 同名打断）、页面切换两段式（110/130ms 交换+30ms 进入）、9 态页面状态机、卡片三层+90ms 悬停（0.07→0.4 阴影）、MVVM Toolkit+WPF-UI+Velopack+Serilog 栈、FlaUI 5(UIA3) 真实输入测试方案（按键有效性纪律的工程落点）、IDM 动态分段（对半分割+空闲连接复用）+重叠字节比对校验+队列/三档通知+续传元数据尾部嵌入。
- **可复用结论合计**：A 域事实类 15 条 + B 域机制类 12 条 + 上述 1.x 基线，详见各 digest 第一节。

#### 1.3.2 本轮新覆盖的 gap

- **PCL2 资讯/新闻机制（修正任务书前提）**：PCL2（龙腾猫跃版）**无独立资讯页**（GitHub `Pages/` 子树文件级枚举实证）；其"资讯/新闻"体验=启动页右栏主页 = 远程自定义 XAML 主页生态（作者自建 mcnews.meloong.com + ~16 社区分发源），更新机制=版本探测(.xaml.ini)+LoaderTask 10min 结果复用+内容哈希变化才刷 UI+IRefreshable 统一刷新协议+失败弹窗重试/取消。
- **Steam 官方新闻接口**：ISteamNews/GetNewsForApp v2 匿名可用（curl 实测 200，appid=440 无 key 无 UA）；store app 新闻 RSS 匿名可用（全文+图 enclosure）。
- **资讯站可用性**：GameSpot RSS 匿名 200；SteamDB 判弯路（站方声明无 API+Cloudflare 挑战）。
- **ITAD OpenAPI 2.11.0 全文实证**（A 级）+ 启动器 IA（Playnite Desktop 官方手册 A 级 / Prism / Epic / Steam BPM）+ 价格展示设计（Deku Deals 实证 / ITAD flag / SteamDB 视觉参照）。

#### 1.3.3 仍属 gap（未覆盖，其中多项=待复验）

IDM 悬浮 drop target / 任务栏集成 / 进度对话框分段图表细节；shadoxxhd(361★) 源码级研究；workshopfetch.com FAQ 细节（D 级）；Steam 桌面库 / GOG Galaxy / Playnite Fullscreen 详情页分区（D 级）；中文资讯站 RSS 可得性（MCBBS/游民/3DM，夜间未取到）；ITAD lookup 端点匿名可用性。

#### 1.3.4 被推翻/过时结论（已回写原始研究区，防再误用；回写标注=`legacy/research/_reverify_2026-10-09.md`）

- `X-Requested-With` 单独豁免 429 → **已推翻**（现为 429；原始出处 `legacy/research/steam_429_research.md` 旧"双保险"表述，推翻证据 `steam_429_403_research.md` 2026-09-22 34 请求实测），Accept-Language 才是承重头。
- `IPublishedFileService/GetDetails` 匿名可用 → **已推翻**（现为 401，须 key；原始出处同上，推翻证据 `steam_429_403_research.md` curl 实测）。
- "浏览页有 requiredtags 链接 + tagFilter 容器" → **从未存在**（Wayback 2022/2024/2026 三快照实证；结论自证于 `legacy/research/steam_tag_filter_research.md`；新版标签在 `window.SSR.loaderData.declaredTags`，name≠display_name，须新旧两套结构兼容）。

### 1.4 新一轮调研清单与核心发现

完整检索式/命中/链接/时间见三份 digest 第二节。代表性检索：A 域 platform_search(github)+exa+ddg（Q1-Q8，命中 Hikkywannafly/serbinskis/SteamDownloaderAPI/workshopfetch.com 等）；B 域 curl 实测 8 路（R7-R15，含 ISteamNews/store RSS/GameSpot/SteamDB/PCL2 源码树枚举/raw 源码）；C 域 ITAD OpenAPI 全文+Playnite 手册+ScottPlot/LiveCharts 官方文档。核心发现按域：

**A 域（置信度标注）：**
1. 【高】2026 新项目群（Hikkywannafly 54★、serbinskis 2026-02-06 新建、workshopfetch.com）全部以"无需账号/无需拥有游戏"为核心卖点 → SWDM 核心差异化定位已被同时占据。
2. 【中】workshopfetch.com 混合范式：有公开直链给直链，否则给 item 专用 steamcmd 命令用户自跑——不设账号池、不中转文件，规避代下死法。
3. 【中】SteamDownloaderAPI（Go 反向代理）在工坊页动态注入下载按钮（items+collections steamcmd 直链）——浏览器注入形态，SWDM 未涉足。
4. 【中】Wallpaper Engine 专项工具寿命短（前作 2025-03-19 停更"no longer working"，继任者接力）。
5. 【中】Valve 侧变化在浏览页重写（beta，完全重写+Steam Deck+快速预览）而非下载封禁；未发现针对下载器/API 的新封禁政策 → 页面解析路径须持续适配（与 steam_tag_filter React SSR 实测互证）。
6. 【高】DepotDownloader/SteamKit2 仍是唯一"真分段"路线；2026-10 无新竞品提供 chunk 级并发。
7. 【高】SCA 仍是 C# WPF 最贴近源码级参考；shadoxxhd 源码级=gap。
8. 【高】"失败原因不可读"是跨年公认痛点（Valve issue #13474 2026-07 仍开+新社区求助帖同问题）。
9. 【高】夜间 GitHub 直抓全不可用（工具层事实：22:25-22:36 API/HTML/FAQ 全 30s 超时；平台检索正常）→ 活跃度复核宜白天。

**B 域：** F1-F12 详见 digest；要点=匿名双通道（F1/F2）、SteamDB 弯路（F4）、PCL2 无资讯页+主页 XAML 生态（F5-F8）、GitHub 无成熟新闻聚合桌面工具（F9，最强命中 3★）、皮肤两层结构（F10）、mcnews/MCBBS 待复验（F11/F12）。

**C 域：** Playnite Desktop=Sidebar-Hub+In-place Detail（A 级）；Prism=Master-Detail+per-instance 对象作用域分区（B 级）；Steam BPM=10-foot Hub-Spoke；ITAD OpenAPI 全量硬事实（A 级）；WPF 图表/导航取向（ScottPlot/LiveCharts 官方文档 A 级）。

---

## 2. 竞品研究域 2.1 计划草案

### 2.1 调研排期（Wave 化）

- **Wave 1（本轮，已完成 2026-10-08 22:40）**：三路并行=消化既有研究出地图 + 主动调研（下载器最新动态 / 新闻聚合对标 / UI 与价格设计）。
- **Wave 2（白天网络恢复后，复验轮，~17 项）**：换源/换网络条件重取——workshopfetch FAQ；Hikkywannafly/serbinskis/SteamDownloaderAPI 源码级机制；三仓库活跃度复核（push_at/archived）；GOG Galaxy / Steam 桌面库 / Playnite Fullscreen 详情分区；ITAD 网站视觉（折线+颜色编码）与 SteamDB 图表形态；ITAD Steam shop id；`/games/history/v2` schema（⚠steam-net 实摸定案：旧 v01/v02 端点已全部 404，该端点存活状态交 steam-net 核验，见 §2.6「跨域校对记录」）；ITAD lookup 匿名可用性；mcnews.meloong.com（空响应 2 次）；MCBBS/游民/3DM RSS；GitHub 新闻聚合竞品换关键词复搜。**纪律：复验前一律不得进入"不存在/不可行"结论。**
- **Wave 3（随 2.1 开发域节奏）**：参数重标定总表（2.6）随相关域"计划先行"逐项实测落地；持续 GitHub 扫描（守用户级"主动调研"规则：每迭代规划时检查是否该做新一轮）；README 维护方式研究汇成最佳实践卡片（素材已在三 digest 中：竞品 README 结构/版本与变更说明/ITAD 文档站组织）。

### 2.2 三 议题回答（captain 议题 ①②③）

- **议题①（新闻功能标配 vs 差异化）**：在启动器/mod 管理器生态里，新闻聚合是**标配体验层**（PCL2 以主页生态形态承载，属体验标配而非差异化卖点）；独立"游戏新闻聚合"赛道近乎空白（受夜间检索限制标待复验）。值得抄：版本检查+缓存+内容哈希刷新+统一刷新协议（PCL2 源码级验证）；噪声：bangumi/B站/网易云等非游戏源、远程 XAML 下发执行（安全风险+偏离定位，弯路嫌疑）。SWDM 新闻模块定位=让游戏主页"活着"的体验层标配 + 非 Steam 用户零账号看内容的价值主张，**不是获客差异化引擎**；差异化筹码按 A 域判定落在体验（PCL2 UI+IDM 体感+速度）。
- **议题②（非 Steam 用户无账号看内容）**：已实测可行路径=① 官方匿名 API（ISteamNews，主通道）② 官方 RSS（store app 新闻，降级通道）③ 第三方 RSS（GameSpot 等）④ 静态文件+镜像分发（PCL2 社区源含 gh-proxy/gitcode 绕 GitHub 原站）；已判弯路=SteamDB（站方声明无 API+CF 挑战）。既有限制补充：IPublishedFileService 匿名 401（需 key）、steamcmd 部分工坊内容需拥有游戏、steamcommunity 页面 429 指纹门控（AL 必带）。**结论：新闻模块可做成零账号零 key。**
- **议题③（参数类经验须重标定）**：见 2.6 总表——26 项去重合并（A 12 + B 10 + C 4），含 ITAD 限流 1000/5min 与缓存 TTL、新闻轮询间隔（PCL2 10min 不可照抄，起评 15-30min 先问"能否更长"）、AL 指纹在 api.steampowered.com 新路径的门控边界复验、限流/退避/冷却/并发全套 C# HttpClient 栈真机复标定。一律"移植前实测、具体争议先问能否更短/更小"。

### 2.3 新闻模块可迁移建议矩阵（D1-D12）

建议主通道=**ISteamNews + store RSS 双通道**；全部复用 2.0 已有控件/缓存/通知体系，无新基础设施。

| # | 功能点 | 竞品来源 | 技术可行性 | 架构兼容性 | 工作量 | 三原则（精简/体感/基本功能） | 建议去留 |
|---|---|---|---|---|---|---|---|
| D1 | 新闻列表数据源=ISteamNews/GetNewsForApp（按 appid，count/maxlength/tags 过滤） | Steam 官方（B 实测 200） | 高（匿名 REST，HttpClient 直消费） | 高（贴 SteamHttpClientFactory/StoreSearchClient 既有模式，同模块新端点） | 小 | ✔/✔/✔ | **留**（主通道） |
| D2 | 双通道降级：API 失败→store RSS（同 appid） | B 实测 | 高 | 高（同源异构备份） | 小 | ✔/✔/✔（失败不报死路） | **留** |
| D3 | 更新提醒=版本轮询+内容哈希变化才刷 UI | PCL2 F7 源码级 | 高（模式大规模验证） | 高（复用 AsyncCache/IAsyncCache+持久化） | 中 | ✔/✔/✔ | **留**（参数 P1/P8 重标定，起评 15-30min） |
| D4 | 收藏/已读：gid 稳定主键+本地状态 | B（gid 字段） | 高 | 高（本地收藏态机制 2.0 已有概念） | 小 | ✔/✔/✔ | **留** |
| D5 | 新闻-mod 联动：同 appid 串分区；patchnotes 标签新闻触发 mod 更新检查入口（走参数预置跳转+计数标签呈现） | 机制部分=PCL2 mod 更新检查体系源码级验证（PageInstanceMod TargetInstance+计数标签）；**联动部分=SWDM 原创**（PCL2 无新闻页，见 §2.7） | 高 | 高（appid 现成关联键） | 中 | ✔/✔/✔（差异化核心） | **留**（2.1 最小版=参数预置跳转+"可更新 (N)"计数标签+项内入口） |
| D6 | 呈现复用 SwdmCard：图+标题+来源徽章（feedlabel）+相对时间 | B F2 enclosure+pcl2_xaml_patterns | 高 | 高（2.0 控件/列表/动画全复用，无新控件） | 小 | ✔/✔/✔ | **留** |
| D7 | 刷新频率可配置（默认保守值+单设置项） | **SWDM 新增设计**（PCL2 源码实证无用户可见刷新设置项，10min=LoaderTask 结果复用工程常量，见 §2.7） | 中（参数类=P1） | 高 | 小 | ✔（一个设置项=精简） | **留** |
| D8 | 不做：SteamDB 源 / 非游戏源（bangumi/B站/网易云）/ 远程 XAML 下发执行 | B F4/F10 | — | — | — | ✔（聚焦=精简） | **去**（弯路/噪声） |
| D9 | 请求头纪律沿用（AL 必带到 api.steampowered.com 新路径） | 既有 429 实测+B F1 路径差异 | 中（门控边界需小批量复验 P6） | 高（SteamHttpHeaders 既有） | 小 | ✔/✔/— | **留**（附 P6 复验任务） |
| D10 | 离线缓存回落：启动先显缓存再后台刷新+TTL 兜底 | PCL2 F7 缓存模式 | 高 | 中-高（AsyncCache 需加 TTL/持久化层=P8/core 域） | 中 | ✔/✔/✔（无网不空白） | **留** |
| D11 | **四档**通知强度映射"有新更新"提醒（自动下载/提示/仅重大/关闭；关闭需二次确认警告；不做逐条推送） | PCL2 ComboSystemUpdate 源码实证（四档+关闭警告门）+idm_download_kernel §2 | 中 | 中（需轻量新建四档设置） | 小-中 | ✔/✔/— | **评估纳入**（由三档升四档；"更新日志/详情"延迟出现可映射防打扰档） |
| D12 | 刷新协议统一：IRefreshable 式统一刷新入口（按钮强制清缓存） | PCL2 F7 | 高 | 高（贴 2.0 刷新模式） | 小 | ✔/✔/✔（按键有效性纪律可测） | **留** |

### 2.4 UI 设计可迁移矩阵（C 产出，原文引用；落地实现一概归 gui 域）

| # | 模式 | 来源 | 架构兼容性 | 三 principles | 去留 |
|---|---|---|---|---|---|
| M1 | 球体=L0 选中即进游戏主页（贴面聚焦=预览态，不加预览页） | Steam 库+Playnite Details | 高（SphereHomePage 已有） | ✔/✔/✔ | **留** |
| M2 | 游戏主页承载分区（**GameId 必须导航参数化，禁止全局 Shared CurrentGame**） | Prism per-instance+PCL2 反面教材（PageInstanceLeft.Instance 全局 Shared，可测试性硬伤，见 §2.7） | 高 | ✔/✔/✔ | **留** |
| M3 | 分区=主页内 tabs/横条，不上全局导航 | Prism+Steam 库详情页 | 高 | ✔/✔/✔ | **留** |
| M4 | 全局区=下载/库/设置常驻 | Epic/Big Picture | 高（沿用现状） | ✔/✔/✔ | **留**（勿扩） |
| M5 | 封面悬停预览页 | Playnite Grid | 中（球体聚焦已覆盖语义） | ✘/~/✔ | **去** |
| M6 | 10-foot 大图标/手柄整套 | Big Picture | 低 | ✘/~/✘ | **去**（弯路嫌疑） |
| M7 | 自定义主页嵌网页 | PCL2 WebBrowser | 中 | ✘(安全面)/~/✔ | **去**（远期提议） |
| P1 | 价格卡=原价划线+现价+折扣%+史低徽章 | Deku Deals | 高（普通 XAML） | ✔/✔/✔ | **留** |
| P2 | 史低徽章 H/N/S（ITAD flag→转换器） | ITAD flag | 高 | ✔/✔/✔ | **留** |
| P3 | 价格历史折线图（先静态后交互） | ITAD/SteamDB | 中（点数小，自绘 Path 足够） | ✔/✔/✔ | **留** |
| P4 | 降价提醒（Waitlist 式） | ITAD/Deku | 中（通知要 OAuth） | ✘(超 2.1)/✔/~/ | **缓**（2.2 提议） |
| P5 | 多区服/多店比价表 | SteamDB/ITAD storelow | 低-中 | ✘/~/✘ | **去**（弯路嫌疑） |
| P6 | ITAD 渠道一+LLM 渠道二叠加（字段分立不覆盖） | ITAD ToS 明文允许 | 高（Steam 模块成熟 HTTP 层） | ✔/✔/✔ | **留** |

WPF 线索（给 gui-lead 互证）：单 NavigationService+GameId 参数化页 > 嵌套 Frame（历史栈简单、130ms/30ms 过场直接复用）；分区承载=ContentControl+分区按钮组 > TabControl（贴 SwdmCard 自绘体系）；图表自绘 Path 优先（LiveCharts2 备选、ScottPlot 偏重=弯路嫌疑）；SettingsPage 需加"区服/币种"偏好项（country 参数下游）。

### 2.5 工坊下载链建议矩阵（A 产出浓缩，A1-A15）

均打磨既有下载链、不新增大模块，与 IA 重构+价格四支柱不抢资源。

| 档位 | 条目 | 来源 | 一句话 |
|---|---|---|---|
| **建议纳入** | A1 成功三元判定+失败残留目录清理 | SCA §1.4 | 2.0 已有 0 字节改判，补残余清理=基本功能防线 |
| | A3 Steam Guard 两阶段登录 | SCA SteamAuth.cs | C# 同语言低成本移植；用户自有账号合规绿 |
| | A4 受限时失败原因枚举+登录引导 | WorkshopDL 分层+#13474 | 零新通道纯体验补齐，破解"失败原因不可读"跨年痛点 |
| | A5 解析结果磁盘持久化缓存 | SWTools parse.json | api_cache 加磁盘层，首屏/搜索直接收益 |
| | A6 time_updated 增量检查更新 | Monitor+steamcmd 增量校验 | 库已存 mod 更新检查直接可用 |
| | A7 批量 POST 合并 id 查元数据 | SWTools/Monitor+SO | GetPublishedFileDetails itemcount=N，无新 UI |
| | A8 剪贴板监听自动入队 | speed_usability B1 | 小工作量三原则全过；须做开关项守"按键有效"纪律 |
| | A9 同会话重试（不重启进程） | 社区实践 | A4 的兜底，小改动 |
| | A11 指纹头集合常量化/可配置 | steam-user+实测（规则两度收紧） | P0 零风险，一处改 |
| **评估纳入** | A2 更新前备份+清除（默认关）/ A12 有 key 时 GetDetails 取依赖（children 语义未实测，不阻塞主干）/ A13 DS AppID 回退（收益面窄） | — | 按开发域排期评估 |
| **弯路嫌疑** | A10 GGNetwork 维持默认不启用（ToS 灰区+无 SLA，保留配置位） | provider_research | 与"官方链路为主"部分冲突 |
| **明确不做** | A14 浏览器注入/WE 破解/账号池中转；A15 自建镜像站/Nexus/ModDB 多站点 provider | — | 违法定位+精简原则；投入产出比低 |

### 2.6 交 captain 转相关域的清单

#### 参数待重标定总表（26 项去重合并；纪律=移植前实测，先问"能否更短/更小"）

| 归属域（建议） | 参数 | 既有值/来源 | 复验要求 |
|---|---|---|---|
| steam-net | AL 指纹在 api.steampowered.com 新路径门控边界（A P1 / B P6） | 必带 AL=200（仅覆盖 filedetails 路径实测） | 新域名小批量复验 |
| steam-net | 节流间隔（sharedfiles 6s/browse 2s）/退避 20-45s/冷却 >24s/限流 ~30 req/min/熔断 3 次 15s（A P2-P5,P7; B P7） | 1.x Python 栈实测 | C# HttpClient 栈真机+本机双环境复标定 |
| steam-net | truststore 证书（A P10）/HTTP/2+ETag（A P12） | Python 栈 | C# 栈完全不同，必须重测 |
| steam-net | ITAD 限流 1000/5min+缓存 TTL（C）/200 gid 批量预取（C） | ITAD OpenAPI 明文 | 先问"能否更长缓存"再实测 |
| dl-kernel | steamcmd 8min/60s 超时（A P9） | 1.x 实测 | 2.0 部署链真机复测 |
| dl-kernel / steam-net | 并发 2-3+AIMD（A P6）/连接池隔离（B P9） | IDM 8 连接参考 | 新闻请求与下载共用 HttpClient 池评估隔离 |
| core | 缓存 TTL 原语扩展（A P11 / B P8 / C） | PCL2 无 TTL（仅版本失效） | AsyncCache 增加 TTL/持久化层 |
| sysfeat | 新闻轮询间隔（B P1，起评 15-30min）/版本字符串上限 1000（B P2）/LLM 置信度模型与刷新频率（C） | PCL2 10min | 新闻更新频率+限流起评，先问"能否更长" |
| gui | 动画时长族 90/150/250/stagger 25ms（B P4）/新闻搜索防抖 75/50 vs 350ms（B P5）/球体过场 130ms/30ms 新 IA 复用（C） | PCL2 令牌 | 新页面前实机观感复验（FlaUI+视觉校验流程） |
| sysfeat | UI 刷新节流 500ms-1s（B P3）/内容延迟容忍 5-30min（B P10） | IDM/社区页 | 实机观感+用户预期参考值 |

#### 弯路嫌疑（复验后才能入结论/降级）

①多区服/多店比价表（C）；②抓 SteamDB 页做数据源（C+B 双判，站方声明无 API）；③降价提醒 OAuth 集成（C，2.2 提议）；④价格分区做全局独立页（C，违背 game-centric）；⑤Big Picture 10-foot 化（C）；⑥远程 XAML 下发执行（B，安全风险+偏离定位）；⑦GGNetwork 默认启用（A，ToS 灰区）。

#### 待复验总表（Wave 2，白天网络，17 项，不得据此下"不存在"结论；状态随 W2 回收更新）

| # | 待复验项 | 状态 | 证据/备注 |
|---|---|---|---|
| 1 | workshopfetch.com FAQ | ✅ 2026-10-09（W2-A） | 混合范式全文级证实（无账号池/无中转/免订阅）；修正=不支持集合下载（仅逐 item）；诚实标注话术可作受限 item 文案参考 |
| 2 | Hikky/serbinskis/SteamDownloaderAPI 源码级机制 | ✅ 2026-10-09（W2-A） | Hikky=DepotDownloader 改造 .NET sidecar；serbinskis=file_url 直链+steamcmd 匿名代下+litterbox 72h 中转；SyNdicate=服务端 steamcmd 代下（文件落服务器） |
| 3 | 三仓库活跃度复核（push_at/archived） | ✅ 2026-10-09（W2-A） | Hikky 63★未归档 pushed 2026-06-04（main 编译失败，可用仅 v1.0.0@2026-01-21）；SyNdicate 上游 archived（push 2025-11-13）；serbinskis 0★创建单日休眠 |
| 4 | Playnite Fullscreen GameDetails 分区 | ✅ 2026-10-09（W2-B） | 源码级：4列×2行 Grid/FadeImage 全屏背景/350px 封面列/38px 标题/元数据横排 4 列（列距 50px）；**默认主题无新闻/工坊/价格分区→SWDM 子分区须自建** |
| 5 | Steam 桌面库详情页分区 | ✅ 2026-10-09（W2-B） | Valve 官方"The New Steam Library"：详情页顶部=Post Game Summary（成就+截图+卡牌）+底部=Community Content+Friends Who Play+app 页 tabs（截图/工坊/新闻/指南）→**IA 支柱①的官方同构样本** |
| 6 | GOG Galaxy 游戏页分区 | ⏳ store 级 ✅ / 客户端级待复验（W2-B） | store 页=About/Reviews/Forum/Languages/Requirements；客户端级（云存档/成就 tab）无证据，建议用户本机截图或官方更新日志补 |
| 7 | ITAD 网站视觉 | ✅ 结构级 / ⏳ 视觉形态（W2-B） | 主导航 Prices/History/Stats/Regions 四 tab+控件族（Wait/Collect/Ignore/Shop/Heat）+CN/CNY 自动识别；History 图表=客户端 JS 渲染（HTML 不可得形态）；**读图 4 次全失败**（引擎间歇故障）→截图存 `docs/research2/notes/unread_shots/itad_hist_shot.png` 待引擎恢复复读 |
| 8 | SteamDB 图表形态 | ⏳（W2-B） | 白天 CF 403 两次复现（与夜间 F4 一致）；尊重站方声明不再轰炸，形态待用户浏览器或读图恢复 |
| 9 | ITAD lookup/shop id 匿名可用性 | ✅ 2026-10-09（steam-net 域只读复验） | `lookup/id/shop/61/v1` POST→200 uuid；`games/lookup/v1`=405+403 路由存活→只差 key |
| 10 | `/games/history/v2` schema | 指针→steam-net 域 | 6 个带版本端点存活核验（跨域校对记录见 §2.6） |
| 11 | PCL2 深度细节 | ✅（S1/S2 源码级复核） | 见 §2.7（12 条矩阵更正） |
| 12 | mcnews.meloong.com | ⏳ 修正（W2-B） | 夜间"空响应"→白天 https=403（Server:SLT 腾讯 CDN 空 body）/http=000；**站点存活但 CDN 拒绝，未判死**，待换出口/用户浏览器复验 |
| 13 | MCBBS RSS | ⏳（W2-B） | https/http 均 000 连接失败（R12 维持） |
| 14 | 游民+3DM RSS | ✅ 部分（W2-B） | 无原生端点维持（F12）；**RSSHub gamersky 路由源码级可得**（今日推荐/单机电玩/NS/手游/网游/业界/硬件 7 频道） |
| 15 | GitHub 新闻聚合竞品换词复搜 | ✅（W2-B） | "steam news tracker"（5 仓 max 2★）+"steam deals price tracker"（18 仓 max 8★）全微型→F9 赛道空白强化 |
| 16 | RSSHub Steam 新闻路由（B 新增项） | ✅ 源码级（W2-B） | `/steam/news/:appid/:language?`（支持 schince）匿名自建可用（requireConfig=false/无 puppeteer/antiCrawler=false）；底层=store events API（`ajaxgetpartnereventspageable`，非 ISteamNews）→**新闻第三降级通道**（D1/D2：ISteamNews→store RSS→store events API；中文源走自建 RSSHub）；公共实例 rsshub.app=CF 403 |
| 17 | 参数 P1+P2+P5 白天复标定 | ✅ 2026-10-09（W2-C，50 发） | api 域无 AL 门控（缺 AL 6/6=200）；browse 2s 名义间隔复验支持；~30/min 上界维持+工作点 ≤10/min；瞬断≠429 分层退避；全部标待重标定供 steam-net C# HttpClient 栈真机复测 |

#### 合规事项（建议写入 DEV_PLAN，转 captain+docs-lead）

ITAD ToS 四约束：①价格分区须有可见"数据来自 IsThereAnyDeal"标注/链接；②不得改数据（含 affiliate URL tag、价格）→ITAD 值原样存；③允许自有源扩充=LLM 渠道合规依据，但 LLM 字段只能叠加、来源独立标注、不得覆盖 ITAD 同名字段；④不得构成对 ITAD 的竞争（SWDM 是 mod 下载器不构成；演变成比价工具则越界）。与既定"字段来源诚实标注"方案完全一致。

#### 跨域校对记录（2026-10-08 23:55，steam-net 实摸定案）

steam-net-c 域实摸确认：ITAD 旧 v01/v02 端点已全部 404 关停，真实 API 迁移至新路径（`games/overview/v2`、`games/prices/v3`、`lookup/id/shop/{shopId}/v1` 等 48 端点，OpenAPI 2.11.0）。本域校对结果：① digest_C 与本报告**无 v01/v02 基路径旧写法**（captain 主查项，干净）；② 保留引用的新路径与实摸一致（`overview/v2`=价格分区主端点、`prices/v3`、`lookup/id/shop` 桥接）；③ 6 个带版本后缀端点（`games/lookup/v1`、`games/search/v1`、`games/historylow/v1`、`games/storelow/v2`、`games/info/v2`、`games/history/v2`）为 OpenAPI 2.11.0 文档口径，存活与否待 steam-net 核验——此为 17 项待复验之外的实锤更正输入，Wave 2 清单中 `/games/history/v2` 项状态已据此更新（见 2.1）；④ 字段黄金集 obj.deal 与 ToS 四约束不涉及端点版本，结论不受影响。端点最终存活判定权归 steam-net-c 域（本域外部口径，见文头域边界裁决）。

### 2.7 PCL2 源码复核更正（2026-10-09，S1/S2 源码级实证）

来源：captain 转发用户指令"研究 PCL2 源码中与 SWDM 2.1 对应功能的实现原理"，源码基 `C:\Users\Lenovo\Desktop\程序设计\PCL2_ref`（只读克隆）。汇编交付：`docs/research2/notes/digest_2026-10-08_PCL2_source.md`（part 文件 _S1 资讯生态+更新检查 / _S2 mod 库+IA）。**首要前提：本地克隆为 OpenSource 分支，启动器自更新与联网通知整体桩化（ModSecret.vb 空方法 + FormMain:431-433 声明"避免滥用隐患"）——PCL2 更新检查的实质实现不可研究，SWDM 更新路线对照 Velopack，PCL2 仅供接口设计参考。**

对 §2.3/§2.4 D/M 矩阵的更正（条目号 + 更正 + 源码证据，详见 digest 第六节）：

| 条目 | 更正 | 源码证据（PCL2_ref） |
|---|---|---|
| D3 | 留，补三细节：版本端点失败不阻断主流程（Warn 后拉全文）；内容哈希实为两道门（下载完成门联动 ShouldRefresh + 实例化门）；PCL2 无 ETag/304，SWDM 用 HTTP 条件请求是**超越项**非照抄 | PageLaunchRight.xaml.vb:171-174,182,223-225 |
| D5 | 留，**改实现路径+依据表述**：路径=参数预置跳转（对标 PageResource.TargetInstance 机制）+计数标签呈现（"可更新 (N)"，0 时隐藏）+项内更新入口，非"直接触发更新检查"；**联动部分=SWDM 原创**（PCL2 无新闻页），可迁的只是 mod 更新检查体系（指纹匹配+6h TTL+双判定门控），原"挂靠 PCL2 F1"依据须更正避免误读 | PageInstanceMod.xaml.vb:336-341；PageResource.xaml.vb:82-108；LocalResourceLoaders.vb:117 |
| D7 | 留，**诚实标注**：PCL2 主页刷新**无用户可见设置项**（10min=LoaderTask 结果复用工程常量，用户面只有手动刷新/重进页面）；"默认保守值+单设置项"是 SWDM **新增设计**（优于 PCL2），不应继续挂靠"PCL2 F7 既有功能"为依据 | PageLaunchRight.xaml.vb:143；ModLoader.vb:287-289 |
| D10 | 留，证据升级：先显缓存再后台静默更新=显式设计；清空页面仅缓存不可用路径；TTL 兜底必要性实证=版本号相等即 Return，源长期不换版本号则缓存永不过期（P8 风险形态确认） | PageLaunchRight.xaml.vb:121-135,166-169 |
| D11 | 建议升**四档**+关闭需二次确认警告（人因防误关）；"更新日志"按钮 >3h 延迟出现可映射"有新更新"提示档位 | PageSetupSystem.xaml:124-130 + .vb:92-101；ModMinecraft.vb:2401 |
| D12 | 留，补一条：不支持刷新的页面须可见反馈（红字"当前页面不支持刷新操作！"）——刷新协议必须含"不支持时的可见反馈"，直接对应用户按键有效性纪律 | ModEvent.vb:246-252；Interfaces.vb:6-7 |
| M1 | 留：PCL2"选择"与"进入分区"是两个独立动作（单击=选中+PageBack；按钮/右键才进分区），源码佐证两种交互皆可行 | PageSelectRight.xaml.vb:167-177 |
| M2 | 留+**关键纪律更正**：GameId **必须导航参数化**（页内不可变），**禁止 PCL2 式全局 Shared CurrentGame**——PageInstanceLeft.Instance 全局可变=可测试性硬伤（回归测试 mock 全局静态）+切对象时序耦合（先赋值再切页）；确需全局会话用 core 会话原语 | PageInstanceLeft.xaml.vb:7（反面教材） |
| M3 | **升级为源码级强证据**：PCL2 全局导航仅 5 常驻 tab；实例分区 PageSubType.Instance*（对象作用域枚举）仅挂次页面 InstanceSetup 内左栏；分区切换同层 130ms+30ms 不压 PageStack；**零分区页出现在全局导航** | FormMain.xaml:120-131；FormMain.xaml.vb:1226-1230；PageInstanceLeft:73-90 |
| M4 | 留+补充：PCL2 全局悬浮按钮常驻组（任务管理 ShowRefresh 计数+Ribble 完成反馈）可选择性迁；"勿扩"判断与源码一致 | FormMain.xaml:169-179 |
| M5 | 维持"去"：PCL2 同为"列表项内信息浓缩+详情进分区页"两段式，无悬停整页预览层 | PageInstanceOverall.xaml.vb:19-34 |
| M7 | 维持"去"，证据强化为三条源码实证：①PCL2 **自己把 WebBrowser 列入远程 XAML 黑名单**；②远程 XAML 执行=黑名单式防护非真沙箱（local:PCL/core:MeloongCore 全控件可被远程实例化）；③高危事件需用户确认门。SWDM 远程内容生态走**数据驱动**（JSON/RSS→DataTemplate），动态 UI 仅限白名单控件集 | ModBase.vb:1116-1138；PageLaunchRight:235-240；ModEvent.vb:416-427 |

二手复核汇总（设计对照纪律，差异保留不删）：F5 无独立资讯页=**符合**；F6 主页机制=**部分符合**（源码 18 个 URL 预设 vs 二手"~16"；漏内嵌教学模板/拖入安装入口/安全黑名单）；F7 更新机制=**部分符合**（失败重试弹窗仅调试/本地模式，常规联网失败=Toast=二手高估；漏先显后更/慢加载 3s 提示/网络层参数）；S2 侧四条（双栏架构/两段式时序/手工列表零虚拟化/三档懒加载）=**全符合**（细节差异：字符串名+FindName≠Binding 写法；MyCompItem=社区版控件名本克隆为 MyResourceItem）。

新增参数待重标定（并入 §2.6 总表的本地源码侧补充，移植前实测）：主页 ReloadTimeout 10min / 版本字符串上限 1000 / 慢加载 3000ms / HTTP 超时梯度 10s-30s-4s+500ms+429-10s / ServerLoader 1h / 图片缓存 7 天 / 更新日志按钮 >3h / 切页 110/130+30ms / LoaderWait 400ms / mod 联网缓存 TTL 6h / 搜索 MaxBlurCount=6。

### 2.8 Wave-2 白天复验更正（2026-10-09，W2-A/B/C）

> W2-A（工坊下载类）已回收：`docs/research2/notes/digest_2026-10-09_wave2_A.md`（零推翻，全部取得白天一手证据）。W2-B/W2-C 回收后于本节追加。

**W2-A 更正（vs 夜间 A digest）**：
- **workshopfetch**：混合范式维持（置信度中→高，FAQ/how-to-use/ToS 全文级证实）；修正=**明确不支持集合下载**（"Not as one download"，仅逐 item）；合规话术（不收凭证/不跑 steamcmd/不代理存转包/诚实标注无法绕过所有权）可作受限 item 文案参考。
- **Hikky**：机制修正=**DepotDownloader 改造 .NET sidecar**（Tauri+React 外壳内嵌 DepotDownloaderMod.exe+SteamKit2，Rust tokio 进程包装，CREATE_NO_WINDOW+stdout 流式；非 steamcmd 路线）；63★涨星中、未归档、pushed 2026-06-04、唯一 release v1.0.0@2026-01-21；**主干当前编译失败**（rustc E0716）；issues 失败三集中（depot key denied #12 / 0 字节假成功 #8 / .NET 摩擦 #14）→ **强化 A1（成功三元判定）+A4（失败枚举+登录引导）优先级**（退出码单判定致假成功=前车之鉴）。
- **serbinskis**：机制补齐=file_url 直链直传 + steamcmd 匿名服务端代下→zip→litterbox/catbox 72h 中转（旧代下+中转范式的 2026 复刻，0★创建单日休眠，不可效仿）；`consumer_app_id≠creator_app_id→不可下载`护栏**可迁移作 SWDM 下载前数据层校验**。
- **SyNdicate**：修正=上游**已 archived**（最后 push 2025-11-13，release v1.0.2@2025-07-04）；注入按钮触发的是**服务端 steamcmd，文件落服务器**（自托管代下形态，非给用户直链）；IzomSoftware=2026-02-05 单日"改名重上传"快照（4 commit 全在当天，零开发，非活跃分叉）→ **A14 不做清单证据加强**（注入形态上游已死、代下+中转零星标）。
- **Valve 浏览页重写**：七周 beta 已于 **2026-05-27 前后全量部署**（PC Gamer 05-27+GamesRadar 04-08 报道+steamcommunity.com/workshop 页面）→ React SSR 新版（`window.SSR.loaderData`→declaredTags）为**生产现行结构**，SWDM 解析以新版为主目标、旧版降为回退（legacy/research/_reverify ③连带更新口径）；2025-26 未发现针对下载器/API 的新封禁政策。
- **工具层归因修正**：夜间"GitHub/web_fetch 直抓全超时"=**web_fetch 不走系统代理**（127.0.0.1:7897）的工具层限制，非网络中断；研究轮抓取正确路径=**pwsh Invoke-RestMethod**（原生走代理）/ **curl.exe 设 HTTPS_PROXY** / **advanced_search(engine=exa)**。已入技能库待审（proc_pre_bc17431530d）。

**W2-C 参数实测（P1/P2/P5，三组合计 50 发，10:19–11:15，digest_2026-10-09_wave2_C.md）**：
- **P1**：`api.steampowered.com/ISteamNews` 路径**无 Accept-Language 指纹门控**（浏览器 UA 缺 AL = 6/6 全 200 响应体完整；curl 原生 UA 3/3=200）；store RSS 代理路径 2/2=200——**AL 门控结论仅属 steamcommunity 页面路径，不得迁移到 api 域**；附带证据：22s 内 9 发（≈25 req/min）零 429（api 域对中频突发容忍良好）。
- **P2**：browse（GMod 重页 501KB）2s/4s/6s 名义间隔三组各 5 发全 200（零 429/403/超时），唯一异常=1 次代理瞬断（0.08s 级，同秒级重试即恢复）；**browse 2s 名义间隔获白天复验支持**（"能否更短"正面回答）；browse 耗时 1.8–7.4s（均值 ~2.7s）→节流计时须"请求结束→间隔起算"（C# 用 SemaphoreSlim+StopWatch）；429 触发阈值未探到（礼貌克制）→最小安全间隔标待重标定；sharedfiles 6s 未复测，继续沿用保守默认。
- **P5**：混合突发 12 发实际速率 8.0 req/min，零 HTTP 层限流（成功 7/12 全 200，5 次失败均为代理瞬断）；~30 req/min 公认参考上界维持不修正；工作点建议匿名新闻/browse 类 **≤10 req/min**（本轮直接证据区）；**突发首发阶段更易瞬断**→C# 侧 burst 首发失败自动重试而非报错。
- **steam-net 域硬输入**：连接级瞬时失败（0.08s 级 reset/瞬断，共 6 次）与 429 限流**须分类为不同退避策略**（瞬断=指数重试首退 1-2s ≤3 次；429=长冷却 ≥60s 静置，既有 >24s 教训的下界保守值）；C# 栈三层设计=令牌桶 30/min+瞬断自动重试+429 长冷却。本机直连可用性随时间漂移（10:40=200/1.2s vs 11:13=25s 超时）→"本机可直连"类结论必须带时间戳，**产品不应依赖直连（代理为唯一稳定路径）**。
- 方法学教训（可复用）：DSH "bash" 工具实包 PowerShell 层（cmd 语法 `2>nul`/`||` 报错、curl 须 `curl.exe`、批处理 `-w` 须 `%%{}`）；`timeout /t N` 输出重定向下立即失效（间隙纪律失效于无形）→用 `ping -n (N+1) 127.0.0.1` 睡眠；早停机制 `curl --fail`+errorlevel 门有效守纪律。原始记录在 `%TEMP%\w2c\out_*.txt`。
- 待办移交（steam-net 域）：filedetails 路径 AL 门控白天复验（1.x 10/10 结论，迁移前必测）+ sharedfiles 6s 间隔复测 + 全部 P1/P2/P5 结论在 C# HttpClient 栈真机复测（本机单环境 curl 管道栈证据）；429 触发阈值/冷却时长不建议本机压测，维持 ≥60s 静置经验值。

**W2-B 内容与视觉类复验（10:19–13:45，digest_2026-10-09_wave2_B.md + evidence_w2b/ 8 份证据，零推翻）**：
- **Playnite Fullscreen GameDetails**（✅源码级）：4列×2行 Grid、FadeImage 全屏背景、350px 封面列 3px 边框、38px 标题、元数据横排 4 列（TimePlayed/LastActivity/ReleaseDate/Platform，列距 50px）、ButtonEx 双操作、HtmlTextView 描述；**默认主题不含新闻/工坊/价格分区→SWDM 子分区须自建**（骨架参数可参考，分区内容无参照）。
- **Steam 桌面库详情页**（✅官方公告级）：Valve "The New Steam Library"——详情页顶部=Post Game Summary（最近游玩会话的**成就+截图+集换式卡牌**）、底部=Community Content（fan art/guides/videos/memes）、Friends Who Play；库主页=更新/最近/好友动态/集合；steamcommunity.com/app 页 tabs（截图/工坊/新闻/指南+全球成就）→ **IA 支柱①的 Valve 官方同构样本**（成就/截图/社区内容挂游戏详情页）。证据 `_steam_libraryupdate.html`（并行 W2-B2 取证，已对账引用）。
- **GOG Galaxy**（⏳）：store 级分区实证（About/Reviews/Forum discussion/Languages/System requirements）；**客户端级（云存档/成就 tab）无证据待复验**（建议用户本机截图补）。
- **ITAD 网站结构**（✅结构级/⚠视觉未读图）：游戏页主导航=**Prices/History/Stats/Regions 四 tab**+控件族（Wait(116)/Collect/Ignore/Shop/Heat）；自动识别 CN/CNY；Players 盒 Current/Peak "Tracked from Steam"；History 图表=客户端 JS 渲染（主区仅 loading 占位，HTML 不可得形态，appuals 文字佐证 History=价格变化 graph）→ **P1/P2/P3 结构依据坐实（四分区+控件族）；折线图维持自绘 Path 推荐（C P3）；颜色编码待读图后定档不预设**。读图 4 次全失败（modlens 远程×2+本地×1 超时、read_image internal error=间歇性故障）→ 失败截图存 `docs/research2/notes/unread_shots/itad_hist_shot.png` 待引擎恢复复读（用户读图纪律：待测截图入单独文件夹并在报告写明位置）。
- **SteamDB 图表形态**（⏳）：白天 CF 403 两次复现（含并行 B2 的 /graphs 试探，与夜间 F4 一致）；尊重站方声明不重复轰炸，形态待用户浏览器或读图恢复。
- **mcnews.meloong.com**（⏳修正）：夜间"空响应"→白天 **https=403**（Server:SLT 腾讯 CDN 空 body）+http=000 连接失败；**站点存活但 CDN 拒绝，未判死**（F11 修正为 CDN 拒绝口径），待换出口/用户浏览器复验。
- **MCBBS/游民/3DM RSS**：MCBBS `forum.php?mod=rss` https/http 均 000（R12 维持）；游民/3DM 无原生端点（F12 维持）但 **RSSHub gamersky 路由源码级可得**（7 频道）。
- **GitHub 竞品换词复搜**（✅）：F9 赛道空白强化（max 2★/8★ 全微型，无成熟开源竞品）。
- **RSSHub Steam 新闻路由**（✅新增源码级，落点 D1/D2）：`/steam/news/:appid/:language?` 支持 schinese、requireConfig=false/无 puppeteer/antiCrawler=false→**匿名自建可用**；底层=store events API（`store.steampowered.com/events/ajaxgetpartnereventspageable/`，partner events，非 ISteamNews）→ 与 F1/F2 构成**新闻三通道降级链=ISteamNews→store RSS→store events API，中文源走自建 RSSHub**；公共实例 rsshub.app=CF 403 不可用。
- 工具教训：读图引擎间歇性故障（与 qa 域 shot-B2r 判定一致）；raw.githubusercontent.com 直连漂移（10:24=200→11:11=000）须代理回退；bing 对 IA 类查询低命中、exa 有效；web_fetch 不走代理且慢站超时（mcnews 超时而 curl 得 403）。

---

## 3. 环境层事实与域方法论教训

- **夜间检索环境（21:50-22:50 实测）**：bing 全夜不可用；github.com / web_fetch 直抓全 30s 超时；可用渠道=platform_search(github)/exa/ddg/curl（经系统代理 127.0.0.1:7897）；api.github.com 未限速（core remaining 58）。
- **subagent 不可寻址**：`subagent` 工具启动的子代不在 send_message/list_agents 可达名单（报 active teammate not found），亦不在 job_list → 中途指导不可能，任务 prompt 必须一次性自包含；增量指令只能 wave 回收后新开 subagent 带上下文。本轮对 A 的路径修正消息三次投递失败即此机制（A 因原始 prompt 要求自行 dir 列举而自适应，未受影响）。
- **auto-review 层间歇性 TRANSPORT 连接错误**（send_message/read/glob/bash 均中过招），重试即恢复；不计入业务结论。
- 命令规范：一律 `cmd /c ... > out.txt 2>&1`（PS 级 `>` 重定向会写 UTF-16 导致 read 工具判 binary）；GBK 控制台乱码≠文件损坏（编码事故教训见 2026-09-29 README 事故）。
- B 子进程最终投递遇传输故障标 failed，但产物完整落盘并验证读取——交付判据以落盘文件为准，不以进程状态为准。

---

## 4. 附件索引

- `docs/research2/notes/digest_2026-10-08_A_download_competitors.md`（工坊下载类竞品完整摘要）
- `docs/research2/notes/digest_2026-10-08_B_content_benchmarks.md`（内容与体验类标杆完整摘要，206 行）
- `docs/research2/notes/digest_2026-10-08_C_ui_price_design.md`（UI/价格类设计完整摘要，236 行）
- `docs/research2/notes/digest_2026-10-08_PCL2_source.md`（PCL2 源码实现原理研究汇编：资讯生态/更新检查/mod 库/IA + D/M 矩阵更正项；证据 part 文件 `_S1`/`_S2`）
- 本报告：`swdm2/docs/process/takeover_2.1/research.md`

**下一步**：本报告与三份 digest 供 captain 转发相关域（steam-net/dl-kernel/gui/sysfeat/core）；Wave 2 复验轮待白天网络恢复执行；research-lead 保持待命，接收各域对矩阵条目的回询。
