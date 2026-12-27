# 竞品研究域 · subagent A（工坊下载类竞品）消化摘要
> 日期：2026-10-08 22:40 · 研究员：research-lead 下 A 组（下载类）
> 工作区：`C:\Users\Lenovo\Desktop\程序设计\steam mod program`
> 范围：`docs/research2/csharp_steam_workshop.md`、`docs/research2/notes/sa1_top_tools.md`、`docs/research2/notes/sa5_launch_saves.md`、`legacy/research/`（1.x 实测研究，根目录 `research/` 实测不存在）
> 网络状态声明：本机夜间（21:50–22:40）网络不稳定。GitHub API 直查与 web_fetch 对 github.com / workshopfetch.com 全部超时，仅 platform_search(github)、advanced_search(ddg/exa) 可用。凡依赖直链抓取的结论一律标「待复验」，未据此下「死/活」结论。

---

## 一、已有研究地图

### 1.1 被读文件清单（一句话总结）

| 文件 | 一句话总结 |
|---|---|
| `docs/research2/csharp_steam_workshop.md` | 2.0 期 C# 工坊下载方法总账：steamcmd 封装是最低成本正解（含 SCA 源码级三件套），SteamKit2/DepotDownloader 是「IDM 体感」唯一真分段路线，Web API 匿名元数据不可靠（result:9/空字段）。 |
| `docs/research2/notes/sa1_top_tools.md` | PCL2 顶层页面+PageTools 的 UI/XAML 精读（属 B 组内容域，本次仅泛读）；对 A 组的价值＝零动画 XAML + ModAnimation 代码侧动画模式、`AniControlEnabled` 计数器、`PageChangeRun` 130ms+30ms 切页。 |
| `docs/research2/notes/sa5_launch_saves.md` | PCL2 主页启动+存档页精读（B 组域）；对 A 组无直接下载类结论。 |
| `legacy/research/competitor_analysis.md` | 1.x 期最完整的竞品全景：SteamCMD/网页下载器/WorkshopDL/包装器/管理器五类矩阵 +「无人做 下载+管理+免账号 组合」空白结论 + P0–P3 功能清单。 |
| `legacy/research/workshop_api_research.md` | 1.x 实测：GetPublishedFileDetails/GetCollectionDetails 匿名可用；QueryFiles 需 key；browse 页正则提取法；steamcmd 匿名下载 GMod 成功实证。 |
| `legacy/research/steam_429_403_research.md` | 34 请求本机实测：429 唯一开关＝缺 `Accept-Language`（指纹层）；403 本机无法复现（判为 IP/边缘层）；`IPublishedFileService/GetDetails` 匿名 401。 |
| `legacy/research/steam_429_download_research.md` | 429 规避竞品篇：社区安全速率 ~30 req/min（steam-user `Quota::per_minute(30)`）；官方 API 10万/天；Storefront API 限流更狠；依赖解析无纯 API 替代。 |
| `legacy/research/steam_429_research.md` | 最早期 429 研究；其「XRW 单独豁免」「匿名 GetDetails 可用」两条**已被后续实测推翻**（superseded，见待重标定清单）。 |
| `legacy/research/provider_research.md` | 1.x 第三方 provider 实测：GGNetwork 唯一可用匿名代理（返回官方 CDN 直链）；steamworkshop.download HTTP-only 半废弃；Nether 无 API + 账号爬虫；steamwebapi.com 非下载服务（排除）。 |
| `legacy/research/provider_adaptation.md` | 1.x provider 抽象+链式回退设计文档（ABC 基类/registry/回退不消耗重试/should_fallback 等）；2.0 已有 provider router，设计思想可直接对照。 |
| `legacy/research/steam_game_search.md` | 游戏搜索实测：storesearch 首选（中位 ~550ms，返回封面图）；SearchApps 降级；appdetails 校验 type=game。 |
| `legacy/research/steam_tag_filter_research.md` | Wayback 三快照实证：浏览页 requiredtags 链接从未存在；2026 新版 React SSR 标签在 `window.SSR.loaderData` → `declaredTags`；需新旧两套兼容。 |
| `legacy/research/bypass_ownership_research_1.4.1.md` | 正版边界总账：所有权三层设防（license/file_url 签名/depot key）；DayZ 官方 issue 证匿名不可用；代下服务持续被封堵；SWDM 折中＝匿名优先+受限提示登录。 |
| `legacy/research/speed_usability_research_1.4.1.md` | 三家速度源码精读（SWTools C#/Monitor/Husko）：持久化缓存/批量 POST/健康门/增量比对可迁移；剪贴板自动入队＝最高性价比采纳项。 |
| `legacy/research/husko_bot.py` | Husko 下载机器人源码（节点池探活+轮询），其设计要点已在上条报告中概括，未逐行精读。 |

### 1.2 已覆盖竞品/工具清单

| 名称 | 类型 | 一句话关键结论 | 来源文件 |
|---|---|---|---|
| SteamCMD（Valve） | 官方 CLI | 事实标准底层引擎；匿名可用但无 GUI/无浏览/无队列；随机超时需重试 | competitor_analysis |
| WorkshopDL (fidget77/imwaitingnow) | GUI 下载器 | 多后端按大小切换（小文件 WebAPI/大文件 steamcmd）是最成熟折中；.mfa 闭源是生态弱点 | competitor_analysis / csharp_steam_workshop |
| SteamCollectionDownloader (Grzeho1) | C# WPF | 最贴近 SWDM 2.0 的源码级参考：进程参数/正则/sweep 磁盘校验/DPAPI/Steam Guard 两阶段登录 | csharp_steam_workshop |
| DepotDownloader / SteamKit2 (SteamRE) | C# 库+CLI | `-pubfile` 匿名下载可行；`CDNClientPool` chunk 并发（-max-downloads 8）＝IDM 体感唯一路线 | csharp_steam_workshop |
| SteamCmdWrapper (SyntacticFlow) | C# 垫片 | 下载前备份目录为 zip 解决 steamcmd 不删除已下架文件 | csharp_steam_workshop |
| Streamline (dane-9) | pywebview GUI | 队列化管理（queue/manage/download）；2024-10 后更新放缓 | competitor_analysis / exa 检索 |
| PyShopDL / SteamCMD_GUI2 / SCMD2 / SCMDAutomated / VSE | 包装器 | 子进程托管+stdout 正则+自动部署+自动重试是通用模式；VSE 多 profile | competitor_analysis |
| Arma 3 Launcher / Vortex | 管理器 | 管理能力完整（preset/profile/加载顺序/冲突检测）但强依赖订阅或 Nexus | competitor_analysis |
| NetherWorkshopDownloader | 闭源桌面 | 专有爬虫+公共账号池+Family Sharing；合规风险高，不可接入 | provider_research |
| steamworkshop.download / steamworkshopdownloader.io | 网页代下 | 2018–2026 持续倒闭史（io 2022-05-28 关 API、2026-03 域名售出）；反面教材 | bypass_ownership / provider_research |
| GGNetwork (ggntw.com) | 第三方 API | 唯一匿名可用的 PROXY 型 provider（JSON API、官方 CDN 直链、ToS 灰区）；1.x 已验证 | provider_research |
| SWTools 2.0.8 / Monitor / Husko | 速度对照 | 持久化缓存+批量 POST+健康门+增量比对四件套可迁移 | speed_usability |
| Husko's / Geam / SegoCode/swd 等轻量工具 | 轻量包装器 | README 级信息、无限流设计，靠请求量低存活，不可效仿 | steam_429_download_research |

### 1.3 未覆盖 gap 清单（同类重要工具中从未研究过的）

| gap | 说明 | 优先级 |
|---|---|---|
| **workshopfetch.com** | 本轮新出现的网页下载器，混合策略（有公开直链给直链，否则给 steamcmd 命令让用户自跑）——**不代下、不出借账号池**，属合规新范式；FAQ 涉及 collections/SteamCMD，细节待白天复验 | 高 |
| **Hikkywannafly/steam-workshop-download** | 2026 新项目（54★）：「无需拥有游戏直接下载」，主打 Wallpaper Engine；其前作 wallpaper_engine_workshop_break 已于 2025-03-19 停更声明「no longer working」——实现机制（steamcmd？CDN 解析？）未读源码 | 高 |
| **SteamDownloaderAPI（SyNdicateFoundation/IzomSoftware）** | Go 写的 Workshop 反向代理：在工坊页面**动态注入下载按钮**，指向 steamcmd 直链下载 items+collections——浏览器侧注入是 SWDM 未涉足的形态 | 中 |
| **SteamAutoCracks/WallpaperEngineWorkshopDownloader** | Wallpaper Engine 专项下载器（中文 README），未研究 | 中 |
| **serbinskis/steam-workshop-downloader** | 2026-02-06 新建：贴 URL 得下载链+预览信息（title/size/更新时间），机制未读 | 中 |
| **steam-workshop-ts（npm v1.2.0，3 周前发布）** | 活跃维护的 TS 库（GetDetails 无 key 声明来源）；作为 API 层对照可补 | 低 |
| **Valve 工坊浏览页重写** | 新闻报道 Valve 完全重写浏览页（beta）、加 mod 版本兼容——与本组「React SSR 新版结构」实测吻合；页面结构变化对解析路径的影响需跟踪 | 中 |
| **RimWorld/单游戏 mod 管理器新生态** | VSE 更新至 2026-04；单游戏垂直工具与 SWDM 通用定位的边界未对照 | 低 |
| **PCL2 之外的 WPF 启动器类 UI 标杆** | （B 组域，A 组不展开） | — |

### 1.4 可直接复用结论清单（区分事实类/参数类）

**事实类**（架构与机制，直接可采信）：
1. steamcmd 命令形态 `+force_install_dir <dir> +login anonymous +workshop_download_item <appid> <pubfileid> +quit`，`force_install_dir` 必须在下载命令之前（来源：csharp_steam_workshop §1.1）。
2. 成功三元判定：输出行 Success + bytes>0 + 磁盘递归非空；退出码不可信（来源：csharp_steam_workshop §1.4，SCA 源码）。
3. C# 进程封装要点：`UseShellExecute=false/CreateNoWindow=true/UTF8/WorkingDirectory=自身目录`；stdin 立即 Close 防卡死；Kill 前排空 stdout 防死锁（来源：csharp_steam_workshop §1.2）。
4. Steam Guard 两阶段登录范例（SCA SteamAuth.cs）：三路监听 stdout/stderr/日志尾随 → Kill → WPF 弹窗收码 → 二次带码登录；错误分类 InvalidPassword/InvalidGuardCode/RateLimited（来源：csharp_steam_workshop §1.6）。
5. steamcmd 自动部署 zip：`steamcdn-a.akamaihd.net/client/installer/steamcmd.zip`（来源：csharp_steam_workshop §1.7）。
6. `ISteamRemoteStorage/GetPublishedFileDetails` 与 `GetCollectionDetails` 匿名可用（无 key）；`IPublishedFileService/GetDetails`/`QueryFiles` 匿名 401/403 需 key；`GetFileSize` 端点已 404 不存在（来源：workshop_api_research + steam_429_403_research 实测）。
7. 浏览页 `/workshop/browse/` 不受指纹门控，仅 `/sharedfiles/filedetails/` 受限（来源：steam_429_403_research 实测）。
8. 429 响应从不带 `Retry-After`；响应体 ~340KB；`Server: nginx` 无 CF-RAY（来源：steam_429_403_research 实测 10/10）。
9. `X-Requested-With` 单独**不再**豁免 429（推翻 steam_429_research §3.2 旧结论）；匿名 cookie/Referer/Origin 全无效（来源：steam_429_403_research 实测）。
10. 匿名 `GetPublishedFileDetails` 返回的 `file_url` 恒空（Valve 2017-12 删除该字段）；无 key 时依赖解析无纯 API 替代（来源：csharp_steam_workshop §3.2 + steam_429_download_research §4）。
11. 浏览页卡片提取稳健正则 `<a href=".../sharedfiles/filedetails/?id=(\d+)"...><img src="..." alt="..."`（不依赖混淆类名）；新版结构走 `window.SSR.loaderData`→`declaredTags`（来源：workshop_api_research §3.2 + steam_tag_filter_research）。
12. 所有权三层设防：license 检查（steamcmd）/ file_url 签名（CDN，匿名恒空）/ depot key 解密（DepotDownloader）；DayZ(221100) 匿名官方 confirmed 不可用（steam-for-linux#13474，2026-07-31 仍开）（来源：bypass_ownership_research）。
13. 游戏搜索：storesearch 首选（中位 ~550ms），count 参数被忽略最多返 10 条；appdetails 校验 type=game（来源：steam_game_search 实测）。
14. GGNetwork 端点 `POST api.ggntw.com/steam.request`（body=工坊 URL）匿名返回官方 CDN 直链；解析直链会过期需立即下载（来源：provider_research 实测）。
15. 速度优化可迁移四件套：解析结果磁盘持久化缓存、一次批量 POST 全部 id、健康门（GetServerInfo 先行）、time_updated 增量比对（来源：speed_usability 源码精读）。

**参数类**（全部标注「待重标定」——移植到 2.1 新 C# 请求路径前必须实测复验，不得照单全收）：

| # | 参数结论 | 原值/原结论 | 来源 | 待重标定理由 |
|---|---|---|---|---|
| P1 | 详情页 429 唯一开关=缺 `Accept-Language` | 补 AL 即 200（8s 慢速仍 429） | steam_429_403_research（本机 34 请求实测） | 本机 fake-IP 香港出口；2.1 新请求路径（C# HttpClient 默认无 AL）须在真机+本机两环境复验；规则曾两度收紧（2022-10、2026-07） |
| P2 | 端点差异化节流间隔 | sharedfiles 6s / browse 2s | csharp_steam_workshop §3.3（引 1.x throttle.py） | 2.1 新栈待重标定；旧报告自己建议 3s→2s 需回归验证 |
| P3 | 429 基准退避 | 20s 偏短，建议 30–45s；重试 4→2 次 | steam_429_403_research 建议 3 | 指纹正确时 0 次 429，退避仅在规则变化时触发；数值从未在新栈验证 |
| P4 | 冷却窗口 | 坏指纹冷却 >24s | steam_429_403_research P1–P3 | 单一环境单 IP，样本 n=3 |
| P5 | 社区安全速率 | ~30 req/min（steam-user `Quota::per_minute(30)`） | steam_429_download_research | 第三方库保守值非官方上限；2.1 并发模型不同 |
| P6 | 并发边界 | browse 2–3 并发 / 详情页 3s 基准 + AIMD | speed_usability §二 | 未在 2.1 环境实测 |
| P7 | 熔断参数 | 3 次连续失败熔断 / 15s 冷却 / 半开 | csharp_steam_workshop §6.1（引 1.x circuit.py） | 403 长退避 30–60s 是推论未实测 |
| P8 | storesearch 防抖 | 400ms 可能偏快，建议观察或 1s+ | steam_429_download_research §6 P1 | 「Storefront API 限流更狠」是检索片段（🔍）未实测 |
| P9 | steamcmd 超时 | 绝对 8 分钟 + 60s 无输出 + 取消令牌 | csharp_steam_workshop §1.6（SCA） | SCA 场景值，2.1 队列模型不同需重标定 |
| P10 | truststore/证书 | 本机 certifi 不可用须走系统证书 | workshop_api_research §1 | 1.x Python 栈；C# 栈证书链完全不同（Schannel），须重验 |
| P11 | 缓存 TTL | browse 3 分钟 / 依赖 30 分钟 / 详情磁盘 24h | 多报告建议 | 均为建议值或 1.x 实践，未做命中率验证 |
| P12 | HTTP/2 / ETag | 不推荐换栈；Steam 不带 ETag | speed_usability §二 | 1.x 栈结论；C# HttpClient 默认 HTTP/1.1，行为一致待确认 |

---

## 二、新一轮调研清单

**检索时间**：2026-10-08 22:05–22:40（夜间，bing 质量差、github.com/web_fetch 直抓全超时；可用的 = platform_search(github)、exa、ddg）

| # | 检索式 | 引擎 | 命中 |
|---|---|---|---|
| Q1 | `Steam Workshop downloader steamcmd` | platform_search github | NetherWorkshopDownloader(110★)、SteamDownloaderAPI(SyNdicateFoundation)、Blanco142/SteamCMDDownloader、yuhtgyju/WorkshopDownloader、Jackzmc/SteamWorkshopDownloader(GUI+collection)、Bumer-32/Simple-Steam-Workshop-Downloader 等 10 项 |
| Q2 | `SteamCMD GUI wrapper workshop` | platform_search github | chadlrnsn/workshop-downloader（1★，结果稀疏） |
| Q3 | `"workshop downloader" github steamcmd 2025 2026 maintained release` | ddg | imwaitingnow/WorkshopDL Releases 页、**workshopfetch.com**（新混合式网页下载器）、两条 steamcmd gist、一条社区求助帖（GMod 服务器自动化） |
| Q4 | `Steam Workshop downloader tool new project 2026`（timeRange=year） | exa | **Hikkywannafly/steam-workshop-download**(54★)、**serbinskis/steam-workshop-downloader**(2026-02-06 新建)、steam-workshop-ts v1.2.0（3 周前发布）、Vijabei/SteamWorkshopManager、gmm89m/Vanilla-SteamCMD-Expanded(2026-04-02 更新)、Streamline(139★,2024-10-04)、**IzomSoftware/SteamDownloaderAPI** |
| Q5 | `Hikkywannafly steam-workshop-download Wallpaper Engine how it works` | exa | Hikkywannafly 主页：steam-workshop-download(49★)+wallpaper_engine_workshop_break(37★，**2025-03-19 声明停更不再工作**)、SteamAutoCracks/WallpaperEngineWorkshopDownloader(中文) |
| Q6 | `Valve Steam Workshop policy change 2025 2026 download API terms` | ddg | Valve 工坊大改：mod 版本兼容性更新（避免 game update 后 mod 失效）、**浏览页完全重写 beta（重写浏览页/改善移动与 Steam Deck/快速预览）**、CS2 补充条款（固定付费收购）、工坊法律协议（分成条款）。未发现针对下载器/API 的新封禁政策 |
| Q7 | （失败）GitHub API 元数据批量查询（Grzeho1/fidget77/SyNdicate 三个仓库 push_at/star/archived） | web_fetch + curl 代理 | 22:25–22:36 全部超时/空响应 → **待复验**（未下「不活跃」结论） |
| Q8 | （失败）workshopfetch.com/faq 直抓 | web_fetch | 超时 → 细节待白天复验 |

---

## 三、核心发现（来源 + 置信度）

1. **网页代下路线已死、混合范式兴起**：workshopfetch.com 的模式是「能给公开直链就给直链，否则给 item 专用 steamcmd 命令让用户在自己电脑跑」——**不设账号池、不中转文件**，规避了 2022 封号潮/2026 域名出售的代下死法。来源：ddg Q3 片段（workshopfetch.com 首页文案）。置信度：**中**（仅首页文案，FAQ 直抓超期待复验；但与 bypass_ownership 记录的倒闭史方向一致）。
2. **「注入下载按钮」形态出现**：SteamDownloaderAPI（Go 反向代理，SyNdicateFoundation/IzomSoftware 两份）在工坊页面动态注入下载按钮，支持 items+collections 的 steamcmd 直链下载。来源：Q1/Q4 检索片段。置信度：**中**（未读源码；与 1.x userscript（Greasy Fork GGNetwork 脚本）同构）。
3. **Wallpaper Engine 专项工具前仆后继但寿命短**：wallpaper_engine_workshop_break 2025-03-19 停更声明「不再工作」；继任 steam-workshop-download(54★) 打「无需拥有游戏」旗号；SteamAutoCracks/WallpaperEngineWorkshopDownloader 中文版跟进。来源：Q5 exa。置信度：**中**（停更声明有明确日期，继任者机制未读源码）。
4. **2026 新项目的共同定位＝「无需账号/无需拥有游戏」**：Hikkywannafly、serbinskis(2026-02-06)、workshopfetch 全部以此为核心卖点——与 SWDM 1.x 以来的产品定位**完全重合**，即 SWDM 的核心差异化已被多个新项目同时占据，2.1 必须在体验（PCL2 UI + IDM 体感）和内容（新闻聚合，B 组域）上拉开差距。来源：Q3–Q5。置信度：**高**（多条独立检索一致）。
5. **Valve 侧变化在浏览页与兼容性，不在下载封锁**：本轮未发现 2025–2026 针对 Workshop 下载器的新封禁政策；但浏览页完全重写（beta）+ mod 版本兼容性更新意味着 **SWDM 的页面解析路径（browse/标签/详情）必须持续适配**——与 steam_tag_filter_research 的 2026 React SSR 实测互相印证。来源：Q6（games.gg / studioatticsalt 报道）+ 本组 1.x 实测。置信度：**中**（新闻报道 + 本地快照实证；beta 版面最终形态待跟踪）。
6. **DepotDownloader/SteamKit2 路线仍是唯一「真分段」路径**：2026-10 时点无新竞品提供 chunk 级并发下载；`-max-downloads 8` + `CDNClientPool` 仍是 IDM 体感的唯一可参考实现。来源：csharp_steam_workshop §2（2026-10-02 GitHub API 直查，当时活跃）。置信度：**高**（本次未取到反证；直查超时标待复验）。
7. **SCA（SteamCollectionDownloader）仍是 C# WPF 最贴近的源码级参考**：进程参数/输出正则/成功三元判定/DPAPI/Steam Guard 两阶段登录全部源码可读。来源：csharp_steam_workshop §1/§4.1。置信度：**高**（源码级精读，2026-07 活跃）。star 排名靠前的 shadoxxhd(361★) 未做源码级研究（gap）。
8. **失败原因不可读是公认痛点**（跨年持续）：steam-for-linux#13474（2026-07-31 仍开）记录 `workshop_download_item` 报 `I/O Operation Failed` 时不区分 entitlement/auth/Guard/限流；Q3 新社区求助帖（GMod 服务器自动下载工坊）仍在问同一问题。来源：bypass_ownership + Q3。置信度：**高**。
9. **被推翻的旧结论必须回写**：① XRW 单独豁免 429（现 429）；② 匿名 IPublishedFileService/GetDetails 可用（现 401）。来源：steam_429_403_research 实测。置信度：**高**（本机多请求实测，旧记忆 mem_2e185069 已 superseded）。
10. **夜间 GitHub 直抓不可用**（工具层事实，供 lead 排期参考）：22:25–22:36 GitHub API（含代理）、github.com HTML、workshopfetch.com 全部 30s 超时；platform_search/exa/ddg 正常。_REPO 状态复核（active/archived/star）宜白天重做。置信度：**高**（本会话实测）。

---

## 四、对 SWDM 的可迁移建议（功能点 × 来源 × 一句话可行性）

> 三原则标尺：精简 / 用户体感 / 基本功能。与 2.1 既定方向（IA 重构+价格模块，见 DEV_PLAN 四支柱）逐条对照——下载类建议**不新增大模块**，只打磨既有下载链。

| # | 功能点 | 来源 | 一句话可行性（含三原则评估） |
|---|---|---|---|
| A1 | **成功三元判定 + 失败残留目录清理**（Success 行 + bytes>0 + 磁盘递归非空；失败删空目录） | SCA（csharp_steam_workshop §1.4） | 2.0 已有 0 字节假成功改判（1.x downloader.py:504-512 迁移）；残余目录清理小工作量，**建议补**——基本功能防线，精简无新增 UI |
| A2 | **「steamcmd 只覆写不删已下架文件」对策**（更新前备份+清除选项） | SteamCmdWrapper + SCA | 中等可行（mod 更新场景才用）；做成设置项默认关，符合精简；与 2.1 库管理可合并 |
| A3 | **Steam Guard 两阶段登录（三路监听+Kill+弹窗收码）** | SCA SteamAuth.cs（§1.6） | 2.1 私人账号 provider 方案（bypass_ownership 行动项①）的核心实现；C# 同语言移植成本低；**建议纳入 2.1**（账号=用户自己的，合规绿） |
| A4 | **受限 item 失败原因枚举 + 登录引导文案** | DayZ issue #13474 + WorkshopDL 分层策略 | 零新通道、纯体验补齐；「匿名失败→提示登录」直接照抄 WorkshopDL 定位；**建议纳入**（对应 R-toast 与诚实标注风格） |
| A5 | **解析结果磁盘持久化缓存**（重启零网络） | SWTools parse.json（speed_usability） | api_cache 已是内存版，加磁盘层即可；注意深拷贝纪律；**建议纳入 2.1 性能包**（首屏/搜索体感直接收益） |
| A6 | **time_updated 增量比对做「检查更新」** | Monitor（speed_usability）+ steamcmd 增量校验特性 | 库已存 mod 的更新检查直接可用；UI 已有更新红标机制历史（1.x），**建议评估纳入**（不含云服务，精简） |
| A7 | **批量 POST 合并 id 查元数据** | SWTools/Monitor + SO#56018823 | GetPublishedFileDetails 支持 itemcount=N；2.1 enrich 首屏 12 条优先+其余后台补全；**建议纳入**（无新 UI，纯提速） |
| A8 | **剪贴板监听自动入队** | speed_usability B1（最高性价比采纳项） | 1.x 结论为小工作量+三原则全过；2.1 C# WPF 同样有 Clipboard 监听；**建议纳入 2.1**（需 obey 用户「按键有效」纪律：开关项默认开、设置可关） |
| A9 | **steamcmd 命令链「同会话重试」** | 社区实践（重贴直到成功） | 对应 2.1 downloader 的「同一登录会话内重试 N 次」而非重启进程；小改动；**建议评估**（失败原因不可读痛点 A4 的兜底） |
| A10 | **GGNetwork 作为可选 PROXY provider**（默认链外） | provider_research 实测 + provider_adaptation 设计 | 2.0 已有 provider router，移植设计思想即可；ToS 灰区+无 SLA ⇒ 做成显式选项默认关、失败静默回退 steamcmd；**弯路嫌疑标注**：与 2.1「官方链路为主」原则部分冲突，建议 2.1 维持不默认启用，仅保留配置位 |
| A11 | **指纹头集合常量化/可配置** | steam-user 限流器可配置 + 1.x 实测（规则两度收紧） | `_COMMUNITY_HEADERS` 提为常量（AL 承重、XRW 仅扩宽）；规则变化时一处改；**建议纳入**（零风险，P0 级） |
| A12 | **详情/依赖解析有 key 时走 GetDetails(includechildren) 绕开详情页** | steam_429 研究建议 5 | 有 key 用户 0 次社区网页请求；children 语义未实测（无 key）⇒ 落地前用真 key 比对；**建议保留为 2.1 可选增强，不阻塞主干** |
| A13 | **DS AppID 回退规则**（不在 sub 17906 的游戏用专用服务器 AppID 下同款 mod） | WorkshopDL README Note 2 | 1.x 已有 55 条别名体系；规则化「DS AppID 回退」属纯数据层增强；**建议评估**（中工作量，收益面窄） |
| A14 | **不做**：浏览器注入按钮形态（SteamDownloaderAPI）、Wallpaper Engine 破解路线、账号池/代下中转 | 本轮 Q1/Q5 + bypass_ownership | 与 SWDM 公开仓库+合规定位冲突，且注入形态需要浏览器扩展/油猴分发链，违反精简原则——**明确不做** |
| A15 | **不做**：自建镜像站/Nexus/ModDB 多站点 provider | bypass_ownership §五方案 4/5 | 投入产出比低、核心痛点（受限 app 工坊独占 mod）解决不了——**2.1 不采纳** |

### 与 2.1 既定方向的对照结论
- 本域发现**不要求新增 2.1 大模块**：A1–A9 全部落在既有下载链/库/设置的打磨，与「IA 重构+价格模块」四支柱不抢资源。
- 唯一战略级提醒（发现 4）：**「无需账号下载工坊」的定位差异化已被 2026 新项目群占据**，2.1 的竞争筹码须落在体验（PCL2 UI / IDM 体感 / 速度 + A5–A8 性能包）与内容（新闻聚合，B 组域）上，而非「免账号」本身。
- 待复验清单（白天网络恢复后）：workshopfetch.com FAQ 细节、Hikkywannafly/serbinskis/SteamDownloaderAPI 源码级机制、Q7 仓库活跃度复核（push_at/archived）、P1/P2/P5 参数在 C# HttpClient 栈的真机复标定。

---

## 附录：本组与 B 组的边界声明
- A 组只读：`csharp_steam_workshop.md`（跨域引用文档，其姊妹篇 `idm_download_kernel.md` 属 B 组未读）；sa1/sa5 为 B 组域文件，本次仅做存在性确认与一句话总结，未深入。
- A 组未读（防重叠）：`pcl2_pages.md`、`pcl2_modules_controls.md`、`pcl2_xaml_patterns.md`、`wpf_stack.md`、`wpf_ui_testing.md`、`idm_download_kernel.md`。
- legacy/research/ 下其余文件（husko_bot.py 全文、steam_game_search.md 后 544 行、steam_tag_filter_research.md 全文、speed_usability 后 42 行）未逐行精读，其结论已由本组记忆与报告交叉覆盖；如 lead 需要原始细节可指名补读。
