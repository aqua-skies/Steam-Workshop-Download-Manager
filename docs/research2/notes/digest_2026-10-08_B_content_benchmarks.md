# 竞品研究摘要 · 子域 B（内容与体验类标杆）· 2026-10-08

> 子域：内容与体验类标杆（Steam 新闻聚合工具 / 游戏资讯站与 app / PCL2 皮肤与 IDM 下载体感的可迁移要点）
> 执行者：research-lead 下 subagent B · 上级：research-lead
> 方法：阶段一只读消化 docs/research2 六个既有文件；阶段二主动调研（GitHub API/raw 源码经本机代理 127.0.0.1:7897 拉取、curl 实测匿名可用性、web_search/advanced_search/platform_search 多引擎检索）
> 纪律声明：本机夜间网络不稳定，凡检索失败/空结果一律标"待复验"，未据此下"不可行/不存在/已死"结论；参数类结论一律标"待重标定"；结论与 SWDM 2.1 既定方案（游戏为中心 IA 重构、新闻模块规划）对照后才采信。

---

## 一、已有研究地图（阶段一）

### 1.1 被读文件清单（一句话总结）

| # | 文件 | 行数 | 一句话总结 |
|---|---|---|---|
| 1 | `docs/research2/pcl2_pages.md` | 1437 | PCL2 Pages 目录源码精读：左导航+右内容双栏页面架构、过渡动画（页面切换 110ms/30ms 两段式）、列表交互（防抖搜索、滑动多选、就地删除、三级压缩、多选悬浮栏状态机）。 |
| 2 | `docs/research2/pcl2_modules_controls.md` | 491 | PCL2 自绘控件与模块层：ModAnimation 单线程动画引擎（增量+同名打断+计数器闸门）、MyButton/MyCard/MyExtraButton/MyLoading 控件、ModLoader 加载器框架、Minecraft 业务模块。 |
| 3 | `docs/research2/pcl2_xaml_patterns.md` | 815 | PCL2 XAML 模式 → SWDM 2.0 可粘贴 XAML：卡片三层结构/无边框窗口/页面导航/列表虚拟化/动画缓动对照表/主题资源字典，并给出 2026 现代 WPF 对照（WPF-UI 基底+自绘签名观感的分工）。 |
| 4 | `docs/research2/wpf_stack.md` | 319 | SWDM 2.0 技术栈选型：CommunityToolkit.Mvvm + WPF-UI(自绘皮) + MSDI/Serilog/Options + Generic Host 后台队列 + Velopack 更新；附 7 条有社区实证的 WPF 致命坑。 |
| 5 | `docs/research2/wpf_ui_testing.md` | 451 | 真实用户输入级 UI 测试方案：FlaUI 5(UIA3)+xUnit+进程外启动+AutomationId 选择器+显式等待+失败截图+OCR/像素视觉校验；明确反对打桩"假测试"。 |
| 6 | `docs/research2/idm_download_kernel.md` | 273 | IDM 下载内核机制与 C# 复刻：动态分段（对半分割）+默认 8 连接+按主机例外表、.idm 续传语义、重叠字节比对校验、队列/调度器并发控制；并给出 SteamKit CDN chunk 路线=真分段。 |

### 1.2 已覆盖要点清单（要点 / 来源文件 / 一句话结论）

| 要点 | 来源 | 一句话结论 |
|---|---|---|
| PCL2 双栏页面+手工列表 | pcl2_pages §0/1 | 放弃原生 ItemsControl 换取逐行交互完全控制；SharedSizeGroup 实现跨项表格级列对齐。 |
| 动画单引擎+计数器闸门 | pcl2_modules_controls §1/2 | `AniControlEnabled` 批量冻结动画+同名打断，避免动画风暴与残留。 |
| 页面切换两段式时序 | pcl2_pages §2.1 | 旧页退出→130ms 交换→30ms 后进入；进入动画等 Loaded 布局完成。 |
| 页面状态机 9 态 | pcl2_modules_controls §2.5 | 加载/内容双通道状态机，无"空页面"；与 LoaderBase 状态机双驱动。 |
| 卡片三层结构+90ms 悬停 | pcl2_xaml_patterns §1 | 阴影层 0.07→0.4 是 PCL2 皮肤感第一签名；SWDM 令牌方向一致。 |
| 技术栈选型 | wpf_stack §7 | .NET 8+MVVM Toolkit+WPF-UI+Velopack+Serilog 为既定栈。 |
| FlaUI 真实输入测试 | wpf_ui_testing §0/3 | 按键有效性纪律（用户规则）的工程落点：物理点击+真实键盘断言。 |
| IDM 动态分段+连接复用 | idm_download_kernel §1.1 | 分段过程中动态创建+对半分割+空闲连接复用（无重连开销）。 |
| IDM 续传重叠字节比对 | idm_download_kernel §1.3 | 每段多取若干重叠字节、续传时首尾字节比对，防拼接错位。 |
| IDM 队列/Q 列/三档通知 | idm_download_kernel §1.2/§2 | 排队做成轻量列；完成通知三档强度（前台/最小化/不显示）。 |
| 续传元数据尾部嵌入 | idm_download_kernel §3.2 | bezzad/Downloader 把状态写进 .download 文件尾部，SWDM 可直接借鉴。 |
| 下载源策略抽象 | pcl2_modules_controls §3.5 | official/mirror 统一排序、大流量目录单独镜像（ModDownload 设计）。 |

### 1.3 未覆盖 gap 清单（本次部分补完 / 仍空）

| Gap | 本次状态 | 说明 |
|---|---|---|
| PCL2 的资讯/新闻页机制（任务书列为主要对标对象） | **本次新覆盖** | 修正了任务书前提：PCL2（龙腾猫跃版）**无独立资讯页**；新闻功能=主页远程 Custom.xaml 生态（见核心发现 F5-F8）。 |
| PCL2 皮肤生态的组织与分发 | 部分覆盖 | 皮肤=主题色系统（HSL 编辑器，既有研究已判"运营性、可继承"）+ Custom.xaml 自定义主页（社区静态 XAML 分发，本次实证）；角色皮肤 MySkin 与 UI 无关。 |
| IDM 任务完成交互细节（声音之外：托盘、悬浮、速度曲线） | 部分覆盖 | 既有研究已覆盖完成通知三档+Sounds+完成后动作（关机/断线）；**悬浮 drop target、任务栏集成、进度对话框分段图表**未被既有研究单独展开，仍属 gap。 |
| 游戏资讯站点可编程可得性（MCBBS/游民/3DM/GameSpot/SteamDB/Steam 官方） | 部分覆盖 | Steam 官方两通道+GameSpot 已实测；MCBBS/游民/3DM 待复验；SteamDB 判弯路（F4）。 |
| Steam 官方 ISteamNews 接口 | **本次新覆盖** | 匿名可用（F1）。 |

### 1.4 可直接复用结论清单（区分事实类/参数类）

**事实类（可直接采信）：**
1. PCL2 全自绘控件、无第三方控件库提供其脸；WPF-UI 基底+自绘卡片是 SWDM 路线（wpf_stack xaml_patterns）。
2. FlaUI UIA3+进程外+AutomationId 是按键有效性纪律的测试落点（wpf_ui_testing）。
3. IDM 续传=重叠字节比对+分段临时文件 rebuild；C# 复刻=单文件偏移直写+尾部元数据（idm_download_kernel）。
4. SteamPipe 内容层=HTTP；真 IDM 体感走 SteamKit CDN chunk 路线（idm_download_kernel）。
5. **新：ISteamNews/GetNewsForApp v2 匿名可用**（本次实测）。
6. **新：Steam store app 新闻 RSS 匿名可用**（本次实测）。
7. **新：SteamDB 无 API 且 Cloudflare 拦截**（站方页面声明，本次实测）。

**参数类（一律待重标定，见第五节）：** PCL2 动画时长族、防抖间隔（75/50ms、350ms）、主页 ReloadTimeout 10min、IDM 默认 8 连接、社区页 5-30min 延迟、UI 刷新 500ms-1s、~30req/min 限流参考值、20s 退避基准。

---

## 二、新一轮调研清单（检索式 + 命中 + 来源链接 + 时间）

本次检索/实测时间：2026-10-08 22:00–22:40（Asia/Shanghai）。

| # | 检索/实测式 | 命中工具/站点 | 来源链接 | 结果 |
|---|---|---|---|---|
| R1 | web_search: "PCL2 资讯页 源码 PageLaunchRight 新闻" | 仅 PCL2 官网/教程类结果 | pcl.ruanmao.net / pcl2.aoe.top / bilibili 教程 | 未命中源码级内容（bing 夜间全夜不可用，exa 兜底） |
| R2 | advanced_search: "PCL2 资讯页 新闻 聚合 源码 PageNews MCBBS" | 无实质命中 | — | 结论：PCL2 无 PageNews（后经 GitHub 树枚举证实，F5） |
| R3 | platform_search github: "Steam news aggregator game news RSS reader" | 0 结果 | — | GitHub 站内搜索未命中 |
| R4 | GitHub API search: "steam news aggregator" | pardonia/nrpnews（0★，主流新闻聚合非游戏） | api.github.com/search/repositories | 无成熟游戏向竞品 |
| R5 | GitHub API search: "game news rss aggregator" | dante0747/gamebeeper.gg（3★）、blitz30fam/game-news-notion-sync（0★）、mastergreysrc/news-portal、treyarte/backlog-gamers、masterkreb/gamerfeed（均 0★） | 同上 | 全部为微型/玩具项目；无成熟桌面竞品（受关键词与引擎限制，标待复验） |
| R6 | web_search: "ISteamNews GetNewsForApp API anonymous no key" | Steamworks ISteamNews 官方文档 | https://partner.steamgames.com/doc/webapi/ISteamNews | GetNewsForApp v2 端点存在 |
| R7 | **curl 实测**：`api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid=440&count=3&maxlength=300`（无 key、无 UA） | TF2 官方新闻 JSON | 见 F1 | **匿名 200**，结构化字段齐备 |
| R8 | **curl 实测**：`store.steampowered.com/feeds/news/app/440/` | Steam store app 新闻 RSS | https://store.steampowered.com/feeds/news/app/440/ | **匿名 200**，RSS 2.0 全文+图 enclosure |
| R9 | **curl 实测**：`gamespot.com/feeds/game-news/` | GameSpot 新闻 RSS | https://www.gamespot.com/feeds/game-news/ | **匿名 200**，HTML 描述+media:content 图 |
| R10 | **curl 实测**：`steamdb.info/news/` | — | https://steamdb.info/news/ | Cloudflare 挑战页+站方声明无 API（F4，弯路） |
| R11 | curl 实测：`mcnews.meloong.com`（2 次，含浏览器 UA+AL） | PCL2 作者新闻源 | https://mcnews.meloong.com | 空响应（夜间网络）→**待复验**，未判已死 |
| R12 | curl 实测：`mcbbs.net/forum.php?mod=rss` | MCBBS RSS | https://www.mcbbs.net/forum.php?mod=rss | 无输出/超时 →**待复验** |
| R13 | GitHub API 树枚举：`Meloong-Git/PCL` main 分支 Pages 子树 | PCL2 全部页面文件 | api.github.com/repos/Meloong-Git/PCL/git/trees | 无 News 类页面（F5） |
| R14 | raw 源码：`Pages/PageLaunch/PageLaunchRight.xaml.vb`（findstr http/Version/Cache/Timer/Update） | 主页加载逻辑源码 | raw.githubusercontent.com/Meloong-Git/PCL | 远程 XAML 主页机制全证据（F6/F7） |
| R15 | curl 实测：`ddf.pcl-community.top/Custom.xaml` | 社区主页实例（GitHub Dashboard 主页，Deep-Dark-Forest 维护） | https://ddf.pcl-community.top/Custom.xaml | 匿名 200，静态 XAML+刷新按钮（Tooltip: "5-30 min 延迟"）（F8） |
| R16 | web_search: "PCL2 自定义皮肤 XAML 分享社区 / IDM 悬浮窗完成提示" | 无源码级命中；IDM 官网主页与中文教程 | internetdownloadmanager.com / 知乎教程 | 皮肤生态=Custom.xaml 生态（已由 R14/R15 覆盖）；IDM 悬浮 drop target 仍属 gap |

环境备注：bing 全夜不可用（web_search 多次降级到 exa）；GitHub raw/API 经系统代理 127.0.0.1:7897 可用；api.github.com 未被限速（core remaining 58）。

---

## 三、核心发现（来源 + 置信度）

### F1. ISteamNews/GetNewsForApp v2 匿名可用（置信度：高，本次 curl 实测 2026-10-08）
- 端点：`https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid=<id>&count=N&maxlength=N`
- 无 key、无 UA 请求返回 200 JSON。返回字段：`gid`（稳定新闻 ID）、`title`、`url`、`is_external_url`、`author`、`contents`（HTML 片段，含图/链接）、`feedlabel`（如 "Community Announcements"/"TF2 Blog"）、`feedname`、`feed_type`、`date`（Unix 时间）、`tags`（如 `["patchnotes"]`）、`appid`、`count`（该 app 全量新闻池计数，实测 TF2=3951）。
- **意义**：SWDM 2.1 新闻模块的最直接、最官方、零账号数据源。按"关注游戏 appid"订阅天然与"游戏为中心 IA 重构"对齐。

### F2. Steam store app 新闻 RSS 匿名可用（置信度：高，本次实测）
- `https://store.steampowered.com/feeds/news/app/<appid>/`：RSS 2.0，title/description（HTML 全文）/link/pubDate/enclosure（新闻图，clan.fastly.steamstatic.com）。
- 与 F1 同源异构，可作**降级备份通道**（API 挂了走 RSS，反之亦然）。

### F3. GameSpot RSS 匿名可用（置信度：高，本次实测）
- `https://www.gamespot.com/feeds/game-news/`：英文游戏新闻，含 dc:creator、media:content 图、relatedGames 字段。
- 用途：英文资讯聚合备选源；三原则评估下**SWDM 2.1 建议只做 Steam 官方源**，第三方源属噪声（见 D8）。

### F4. SteamDB 新闻路线=弯路（置信度：高，站方自述）
- 实测 `steamdb.info/news/` 返回 Cloudflare "Checking your browser" 挑战页；页面内嵌站方声明原文："SteamDB is a community website and does not have an API you can use… direct them to official Steam Web API"。
- **结论**：SteamDB 不作为 SWDM 新闻源；已停止对该域名的进一步探测（尊重站方声明）。标记为弯路并记录，供 captain 转相关域避免重复踩坑。

### F5. 修正任务书前提：PCL2（龙腾猫跃版）无独立"资讯页"（置信度：高，GitHub 树枚举）
- Pages 子树文件级枚举：PageDownload/PageInstance/PageLaunch/PageLink/PageOther/PageSetup/PageSpeed+PageSelectLeft/Right，**无任何 News/资讯命名页面**。
- PCL2 的"资讯/新闻"体验=**启动页右栏主页**（PageLaunchRight）= 远程自定义 XAML 主页（F6）。任务书"聚合 Minecraft 中文站/社区新闻"线索的实体是**主页 XAML 生态 + 作者自建 mcnews.meloong.com**（R11，该站本次空响应，待复验）。

### F6. PCL2 主页机制=远程 Custom.xaml XAML 生态（置信度：高，PageLaunchRight.xaml.vb 源码实证）
- 主页内容来源（源码 URL 表）：
  - 作者自建：`https://mcnews.meloong.com`
  - 社区分发：`pclhomeplazaoss.lingyunawa.top:26994`（主页市场 d/p 两种路径）、`pclsub.sodamc.com`、`forgepixel.com/pcl_sub_file`、`pcl-bmcl.milu.ink`、`files.mcimirror.top/PCL`、`gh-proxy.com/…Neclyon/Magazine-Homepage-PCL`、`raw.gitcode.com/…ENC_Euphony/PCL-AI-Summary-HomePage`、`raw.gitcode.com/…WForst-Breeze/WhatsNewPCL`、`pcl.wyc-w.top/index.xaml`、`qawsedrftgyhujiko.fun/pcl2/Custom.xaml`
  - 非游戏聚合：`bangumi.p.kaphia.qzz.io`、`bilibili.p.kaphia.qzz.io`、`cloudmusic.p.kaphia.qzz.io`（番剧/B站/网易云——SWDM 视角=噪声）
- 本地兜底：`Paths.Base & "PCL\Custom.xaml"`（用户可本地放主页文件）。
- 呈现方式：拉到的 XAML 文本包进 StackPanel 根容器后**动态编译加载**（XamlReader 语义，Markup.XamlParseException 有兜底分支）——即主页本质是"社区共享的 UI 代码"，不是数据。

### F7. PCL2 主页更新机制（源码级，置信度：高）
- **版本探测**：`VersionAddress = Address.Replace(".xaml", ".xaml.ini")`（或目录 `/version`）；GET 版本字符串，与持久化 `CacheSavedPageVersion` 对比；一致→用缓存（日志"当前缓存的主页已为最新"）；不一致或为空→下载全文。
- **缓存**：`PathTemp\Cache\Custom.xaml` 文件 + Settings 双键（`CacheSavedPageUrl`/`CacheSavedPageVersion`）。
- **Loader 层**：`LoaderTask` 名为"下载主页"，`ReloadTimeout = 10 * 60 * 1000`（**10 分钟结果复用超时**）。
- **刷新纪律**：内容 `GetStableHashCode()` 对比，**哈希变化才触发 UI Refresh**（避免相同内容重绘）；`ForceRefresh()`=ClearCache+重下（实现 `IRefreshable` 接口——页面统一刷新协议）；失败时弹窗"加载主页失败/重试/取消"。
- 版本字符串长度校验 1000 字符上限（防版本端点返回网页 HTML）。

### F8. 社区主页的分发形态=静态 XAML+服务端定时生成（置信度：中）
- 实例 `ddf.pcl-community.top/Custom.xaml`（GitHub Dashboard 主页，@Deep-Dark-Forest 维护）：静态 XAML 展示 PCL 仓库 issue/PR 统计；刷新按钮 Tooltip 原文："从云端获取新数据，由于技术限制可能存在 5-30 min 的延迟（不要频繁点击）"。
- 生态机制：作者/社区产出 XAML → 托管（自有站/GitHub raw/镜像）→ 服务端 CI 定时再生成 → 客户端版本检查+缓存拉取。本质=**"代码生成 UI 的 RSS"**。

### F9. GitHub 上无成熟"Steam/游戏新闻聚合"桌面工具（置信度：中，受检索限制）
- R3-R5 多关键词搜索：最强命中为 3★ hobby 项目（gamebeeper.gg）。独立"游戏新闻聚合器"赛道近乎空白。
- **议题①初步回答**：在启动器/mod 管理器类工具里，新闻聚合以"主页生态"形态普遍存在（PCL2 将其作为主页体验的一部分，属**标配体验层**而非差异化卖点）；独立新闻聚合工具不是被验证过的产品形态。对 SWDM：新闻模块的定位应与 PCL2 一致——**体验层标配**（让游戏主页"活着"），不是获客差异化引擎。与 2.1"游戏为中心 IA 重构"方向一致：新闻=选定游戏下级分区的内容之一。

### F10. PCL2 "皮肤生态"的两层结构（置信度：中）
- UI 换皮=主题色系统（HSL 编辑器+14 预设+解锁制；既有研究判定为运营性功能，SWDM 不必继承，但"换 accent 即换皮肤"能力要保留→`Accent.xaml` 独立文件，xaml_patterns §5.3 已给）。
- 内容换皮=Custom.xaml 自定义主页（社区分发，F6/F8）——这是 PCL2 生态真正的"皮肤分享"机制。
- 角色皮肤=`PageLaunch/MySkin.xaml`（Minecraft 玩家皮肤+离线 UUID，与 UI 无关，不可迁移歧义需澄清）。
- **对 SWDM 的可迁移要点**：主题=令牌独立文件；社区内容=带版本戳的静态文件+客户端检查机制（见 D3）。远程 XAML**下发执行**本身有安全风险（PCL2 生态靠作者背书+白名单 URL 表），SWDM 不应照抄"执行远程 XAML"这一层（弯路嫌疑：偏离产品定位且引入攻击面），只借"版本化静态内容分发"模式。

### F11. mcnews.meloong.com 空响应（置信度：待复验）
- 两次 curl（含浏览器 UA+Accept-Language）均空 body。夜间网络不稳，未判"已死"；白天换条件复验后再定。该站为 PCL2 默认新闻源，其存活影响"PCL2 新闻体验"的评估完整性。

### F12. 中文游戏资讯站 RSS 可得性未确认（置信度：待复验）
- MCBBS `forum.php?mod=rss` 本次无输出；游民星空/3DM 经搜索未发现公开 RSS 端点（其站点以 HTML+SEO 为主）。
- **未下"中文源不可行"结论**：夜间网络+bing 不可用双重限制。若 2.1 需中文资讯源，建议白天复验 MCBBS RSS，或评估 RSSHub 类中间层（未本次实测，不采信）。

### 议题②初步回答（无需账号看内容，靠什么实现）
已验证可行路径：
1. **官方匿名 API**：ISteamNews/GetNewsForApp（F1，本次实测）——主通道。
2. **官方 RSS**：store app 新闻 RSS（F2）——降级通道。
3. **第三方 RSS**：GameSpot（F3）等公共 RSS。
4. **静态文件+镜像分发**：PCL2 社区源生态（F6：含 gh-proxy/gitcode 等 GitHub 镜像绕原站）。
已验证不可行/弯路：
5. SteamDB（F4，站方声明无 API+CF 挑战）。
既有研究补充限制：IPublishedFileService/GetDetails 匿名 401（需 key）、steamcmd 部分 Workshop 内容需拥有游戏的账号、steamcommunity 页面有 429 指纹门控（Accept-Language 必带）。
**结论**：SWDM 新闻模块完全可以做成"零账号、零 key"的匿名体验——这是 2.1 新闻功能对非 Steam 用户的核心价值主张，且本次已有实测证据支撑。

---

## 四、对 SWDM 2.1 新闻模块的可迁移建议（功能点 × 来源 × 一句话可行性）

| # | 功能点 | 来源 | 一句话可行性（三原则标尺：精简/用户体感/基本功能） |
|---|---|---|---|
| D1 | 新闻列表数据源=ISteamNews/GetNewsForApp（按关注游戏 appid 拉取，支持 count/maxlength/tags 过滤） | F1 实测 | 高：官方、匿名、结构化（gid+HTML+date+feedlabel+tags）；C# HttpClient 直接消费；与 IA 重构"游戏为中心"天然对齐。 |
| D2 | 双通道降级：API 失败→store RSS（同 appid） | F2 | 高：两源同构异构备份，失败不报死路；符合"基本功能"标尺。 |
| D3 | 更新提醒=版本轮询模式：轻量版本端点对比→命中缓存/未命中拉全文→内容哈希变化才刷 UI | PCL2 F7 源码 | 高：模式已被 PCL2 大规模验证；但参数（轮询间隔）必须重标定（P1），不可照抄 10min。 |
| D4 | 新闻收藏/已读：gid 作稳定主键，本地状态（收藏=已在 2.0 库体系存在的概念） | F1 gid 字段 | 高：无需新基础设施，复用本地收藏态机制。 |
| D5 | 新闻与 mod 联动：同一 appid 串起新闻分区与工坊分区（选定游戏→新闻/工坊/价格下级分区） | F1 + 白板 IA 支柱① | 高：appid 是现成关联键；"某游戏更新了→其 mod 可能更新"的提醒链路天然成立（如 patchnotes 标签的更新新闻）。 |
| D6 | 呈现=既有 SwdmCard+动画套件：新闻卡=enclosure 图+标题+来源徽章（feedlabel）+相对时间 | F2 enclosure + pcl2_xaml_patterns | 高：全部复用 2.0 已交付的卡片/列表/动画；不引入新控件成本。 |
| D7 | 更新提醒频率可配置+起评保守 | PCL2 F7 + 经验复验纪律 | 中：参数类（P1）；先问"能否更长"，再实测标定；默认给用户可见的刷新间隔设置（精简：一个设置项）。 |
| D8 | 不做：SteamDB 源、bangumi/B站/网易云等非游戏源、远程 XAML 下发执行 | F4/F10 | 判定为弯路/噪声：聚焦 Steam 官方+游戏维度，与"精简"标尺一致；远程 XAML 执行偏离定位且有安全风险。 |
| D9 | 请求头纪律沿用：Accept-Language 必带等既有 429 结论应用到新 api.steampowered.com 路径 | 既有 429 研究 + F1 路径差异 | 中：门控边界既有结论只覆盖 /sharedfiles/filedetails/；新域名路径需小批量复验（P6）。 |
| D10 | 离线缓存回落：上次新闻列表持久化，启动时先显缓存再后台刷新 | PCL2 F7 缓存模式 | 高：无网/限流时用户体验不空白；缓存需 TTL 兜底（P8，PCL2 只按版本失效，无 TTL）。 |
| D11 | 三档通知强度（前台弹出/最小化显示/不显示）映射到新闻更新提醒 | idm_download_kernel §2 | 中：仅适配"有新更新"提示，不做每条新闻推送（避免打扰=用户体感）。 |
| D12 | 刷新协议统一：IRefreshable 式"页面统一刷新"入口（刷新按钮强制清缓存） | PCL2 F7 | 高：与 2.0 既有刷新模式一致，按键有效性纪律可直接测。 |

---

## 五、待重标定参数清单（交 captain 转相关域）

| # | 参数 | 既有值 | 来源 | 迁移到 2.1 新闻路径的复验要求 |
|---|---|---|---|---|
| P1 | 新闻轮询间隔 | 10 min（PCL2 主页 LoaderTask ReloadTimeout） | F7 源码 | **必须重标定**：主页复用≠新闻更新提醒；按"新闻更新频率+限流"起评 15-30min，先问"能否更长"，实测用户感知延迟与 429 边界后定档。 |
| P2 | 版本字符串长度校验上限 | 1000 字符 | F7 源码 :164 | 参考值：防版本端点返回 HTML；SWDM 自有版本端点可放宽/收紧，实测定。 |
| P3 | UI 刷新节流 | 500ms–1s | idm_download_kernel §1.6 | 新闻列表进度/计数刷新沿用，实机观感复验。 |
| P4 | 动画时长族（90/150/200/250ms、stagger 25ms） | PCL2 令牌 | pcl2_xaml_patterns §7 | 已映射到 2.0 令牌；新新闻页用前需实机观感复验（既定流程：FlaUI+视觉校验）。 |
| P5 | 搜索防抖间隔 | 双档 75/50ms（实例页）；350ms（资源页） | pcl2_pages §3.2 | 新闻搜索（标题/标签过滤）用哪档需按结果量级实测；起评可用更长（新闻项数远小于 mod 项数）。 |
| P6 | 请求头指纹（Accept-Language 等） | 必带 AL=200，缺=429 | 既有 429 实测（steamcommunity 路径） | api.steampowered.com 新路径需复验门控边界（既有结论仅覆盖 filedetails 路径）。 |
| P7 | 限流参考值 | ~30 req/min；官方 API 10 万/天 | 既有研究 | 新闻拉取（每游戏一次 GET）天然低频；批量关注游戏时需小批量实测 429 触发点。 |
| P8 | 缓存 TTL | PCL2 无 TTL（仅版本失效） | F7 | 新闻模块需 TTL 兜底（发布站长期不更新版本号时缓存永不过期的风险）；TTL 长短实测定。 |
| P9 | 连接池/并发 | IDM 默认 8+主机例外表 | idm_download_kernel §1.1 | 新闻请求与下载共用 HttpClient 池时评估是否隔离（避免大下载占满 MaxConnectionsPerServer 拖慢新闻加载）。 |
| P10 | 内容延迟容忍 | 社区静态 XAML 5-30 min | F8 Tooltip | 参考值：新闻"更新提醒"的可达时延用户预期；实时性要求高的官宣路线（F1 API 是准实时）。 |

---

## 附：检索限制与诚实声明

1. bing 引擎全夜不可用（web_search/advanced_search 多次降级 exa 兜底），R1/R2/R16 未命中可能是引擎降级而非不存在，均标待复验。
2. mcnews.meloong.com 空响应（2 次）、MCBBS RSS 无输出（1 次）均未据此下"已死/不可行"结论，标待复验。
3. GitHub 检索结论（无成熟新闻聚合竞品）受搜索关键词与 unauthenticated search API（10/min）限制；不同关键词组合可能命中未覆盖项目。
4. SteamDB 结论为站方页面自述文本（Cloudflare 挑战页内嵌声明），引用其原文，未做二次探测（尊重站方要求停止请求的声明）。
5. PCL2 源码结论基于 raw.githubusercontent.com（main 分支快照，2026-10-08 经代理拉取），非运行时验证；PageLaunchRight 为静态实读。
