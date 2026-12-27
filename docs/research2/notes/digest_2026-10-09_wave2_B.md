# 竞品研究摘要 · Wave-2 复验轮 · 子域 B（内容与视觉类）· 2026-10-09 白天

> 执行者：research-lead 下 subagent W2-B（3ec6b292）· 上级：research-lead
> 复验时间：2026-10-09 10:19–13:45（Asia/Shanghai）
> 网络条件：白天直连恢复（bing/github/isthereanydeal 200）；代理 127.0.0.1:7897 由 W2-C 于 ~10:48 手工拉起 verge-mihomo 后恢复（raw.githubusercontent.com 直连随时间漂移：10:24=200 → 11:11=000，须代理回退）
> 纪律声明：只调研只写文档，零产品代码零 commit。视觉类结论凡未经读图引擎验证的一律显式标注。与夜间 digest_2026-10-08_B/C 逐条对照。
> 并行去重说明：captain 13:18 判本会话异常停运后重派 W2-B2（3a5e87d8），其 13:20–13:41 在同目录留 `_` 前缀证据文件（`_steam_libraryupdate.html` 提供了 Steam 官方新库公告，已引用并标注来源；其余 `_itad_cyberpunk.html`/`_steamdb_*.html`/`_mcnews1-2.txt` 与本摘要证据独立一致，结论无冲突）。

---

## 一、启动器详情分区 IA（game-centric IA 支柱①对照样本）

### 1.1 Playnite Fullscreen GameDetails 分区构成 — ✅复验通过（源码级）

- 来源：`https://raw.githubusercontent.com/JosefNemec/Playnite/master/source/Playnite.FullscreenApp/Themes/Fullscreen/Default/Views/GameDetails.xaml`（白天 GitHub 直抓 200，8.5KB；本地副本 `evidence_w2b/playnite_gamedetails.xaml`，10:24）
- 布局事实（XAML 逐行实读，声明式源码即权威）：
  - 根 Grid：4 列（`*`,`350`,`6*`,`*`）× 2 行（`3*`,`4*`）
  - 背景：`FadeImage` 全屏封面背景（`Grid.ColumnSpan=4 Grid.RowSpan=2`）；其下 `GameDetailsBackgroundBrush` 半透明压暗层
  - 封面：`Image` 封面图，3px 边框（`BorderBrush=ControlBackgroundBrush`）、`CornerRadius=3`、`Margin=14`；平台图标 48px（`LibraryPlugin.LibraryIcon`）带白色 `DropShadowEffect BlurRadius=20 ShadowDepth=0`
  - 标题：`TextBlock` 38px、`FontTitilliumWebBold`、白字、`DropShadowEffect ShadowDepth=2` 黑色
  - 元数据横排 4 列（`StackPanel` 横排、列间距 50px）：**Time Played / Last Activity / Release Date / Platform**，每列=粗体标签+值（值经 `PlayTimeToStringConverter`/`DateTimeToLastPlayedConverter`/`ListToStringConverter`）
  - 操作行：`ButtonEx`×2（Context 按钮 + Options 按钮，`MinWidth=220`、`BorderThickness=2`）
  - 描述：`HtmlTextView`（HTML 富文本，`HtmlFontSize=16`）包在 `ScrollViewerEx`（`CustomScrollAmount=42`）内
- **IA 发现**：默认 Fullscreen 主题的"游戏详情"= 封面+标题+游戏元数据（游玩时长/最近活动/发行日/平台）+操作+HTML 富描述；**默认主题不含新闻/工坊/价格/成就独立分区**（分区内容委托给描述 HTML）。与夜间 C digest M1（对象作用域分区）一致。
- 对 SWDM 支柱①的落点：详情页挂"游戏元数据+富内容"的骨架可照抄参数级（38px 标题/50px 元数据列距/350px 封面列），但**工坊/新闻/价格子分区需 SWDM 自建**（Playnite 主题层不提供参照）。

### 1.2 GOG Galaxy 游戏页分区 — ⏳客户端级待复验（store 级✅）

- GOG 商店页实抓（`https://www.gog.com/en/game/the_witcher_3_wild_hunt`，200，215KB，10:58；本地副本 `evidence_w2b/gog_store_witcher3.html`）：分区= **About（关于此游戏）/ Reviews（评测）/ Forum discussion（论坛讨论）/ Languages（语言）/ System requirements（系统需求）** + 类型标签链 + 免费愿望单控件。
- GOG Galaxy **客户端**游戏页（任务书所列：概览/新闻/论坛/截图/云存档/成就）：未取得客户端级官方文档或截图。PCGamer 评测（200，已抓）不含分区级文字描述；gogalaxy.com 官网无客户端游戏页截图。
- **视觉形态未经读图引擎验证**（无可用客户端截图源，未发起读图）。
- 夜间对照：无对应项（wave-2 新增证据）。判定：store 级分区已坐实（About/Reviews/Forum/Languages/Requirements），客户端级（云存档/成就 tab）⏳仍待复验——建议由用户本机 GOG Galaxy 截图或官方更新日志补。

### 1.3 Steam 桌面库详情页分区 — ✅官方公告级证据

- Valve 官方公告 "The New Steam Library"（`store.steampowered.com` 新库发布公告；本地副本由并行 W2-B2 于 13:32 抓取 `_steam_libraryupdate.html`，58KB）官方原文要点：
  - 游戏详情页（game details page）顶部=**Post Game Summary**：最近一次游玩会话的**成就、截图、集换式卡牌** earning 汇总
  - 详情页底部=**Community Content**：fan art、game guides、videos、memes（社区内容落地分区）
  - **Friends Who Play**（好友在玩）分区
  - 库主页=游戏更新/最近游玩/好友动态/集合（collections）
  - 开发者新事件工具可把**事件与公告**推送到 store、community 页面及**库内**
- steamcommunity.com/app/730（代理 200，10:58；文本副本 `evidence_w2b/steam_community730_text.md`）：`apphub_sectionTab` 分区= **截图 / 创意工坊 / 新闻 / 指南**，另有"全球成就"链接、Announcement 卡片、工坊项目卡片流——即库详情页"社区中心"跳转的官方落地页。
- store.steampowered.com/app/730（直连 200，10:58；副本 `evidence_w2b/steam_store730.html`）：关于此游戏 / 评测 / 用户自定义标签 / 系统需求。
- 任务书清单对照：公告✅（events/announcements）、社区中心✅、截图✅、成就✅、工坊✅（社区中心 tab）、DLC❌（公告未提及，store 页有 DLC 链但未单独列分区——**部分**）。
- 桌面客户端本体（C++/VGUI）无公开源码；官方公告+社区中心页为可得的最接近官方证据。视觉形态未经读图（文本级官方证据）。
- 夜间对照：无对应项（新增）。判定：✅官方公告级。

---

## 二、ITAD 网站视觉（价格模块 P1/P2/P3 展示设计依据）— ✅结构级 / ⚠视觉未经读图

- 实抓游戏页 `https://isthereanydeal.com/game/wukong/info/`（200，10:40；副本 `evidence_w2b/itad_game_info.html`）与 `.../history/`（200，11:00；副本 `evidence_w2b/itad_game_history.html`）。
- 页面结构（HTML 实证，Svelte SSR）：
  - 游戏页 menu 分区= **Prices / History / Stats / Regions** 四 tab（图标 i-tag / i-chart-simple / i-chart-pie / i-earth-europe）
  - 控件行= **Wait**（等待降价，附计数 116）/ **Collect**（收藏，计数 0）/ **Ignore**（忽略）/ **Shop**（购物车）/ **Heat**（社区热度投票，火焰图标 + 0% 进度，文案"Cool deal? Heat it up!"）
  - 自动地理识别= Country: CN / Currency: CNY（`scale:5`）
  - 内容盒：类型标签链（3D Platformer/Runner/…，链到 browse 筛选器）、特性徽章（Achievements 成就支持）、Developers/Publishers 表、**Players 盒（Current/Peak，"Last two weeks · Tracked from Steam"）**
  - 外链区=SteamDB / PCGamingWiki / ProtonDB / SteamPeek / SteamLadder / Steam 250 / SteamBase / Wikipedia / YouTube
  - 主题资产走 `cdn.isthereanydeal.com`；站点用 Cloudflare Turnstile（sitekey 见内联配置）
- History 页：标题 "Price History - Wukong"；**主内容区只有 loading 占位 gif**——价格历史图为**客户端 JS 渲染**，数据经 API 异步加载，**初始 HTML 不含图表形态/颜色/数据点**。
- 文字佐证（appuals.com 教学文章，200，11:20）：原文"navigate to the **History** tab … you will find a **graph displaying the price variation** since the game's release"——History tab=价格变化图（graph）。
- **读图验证 4 次全部失败**：modlens 远程×2（200s 超时）、本地化×1（200s 超时）、`read_image` 视觉桥 1 次（Internal error）。失败截图已按用户读图纪律置于 **`docs/research2/notes/unread_shots/itad_hist_shot.png`**（来源 appuals CDN，2024-06 截图，232KB/1024×514）。
- 结论：**视觉形态未经读图引擎验证**（折线/区域形态、颜色编码、徽章式样不下定论）；页面分区 IA 与控件构成已由 HTML 实证（可作 P1/P2/P3 结构级设计依据，色彩/图表样式待读图或用户目检后采信）。
- 夜间 C digest 对照：§3.2"详情页含 price history+reviews+player count（welcome 页 C 级摘要）"→ 白天**坐实并细化**为主导航四分区（Prices/History/Stats/Regions），player count 在侧边 Players 盒；C digest P3"价格历史折线图"=留，其"自绘 Path 优先"实现建议仍成立。

---

## 三、SteamDB 图表形态 — ⏳仍待复验（CF 挑战白天复现）

- 白天直抓 `https://steamdb.info/app/730/`（10:40）= **403 + Cloudflare 挑战页**（`cf-error` + noscript "Enable JavaScript and cookies to continue"），与夜间 digest_B F4 完全一致。
- 并行 W2-B2 13:41 复试 `steamdb.info/graphs` 亦为同一 CF 挑战页（`_steamdb_graphs.html`）。
- 按任务书纪律：只取图表视觉形态、不做数据源探测；尊重站方"无 API"声明不重复轰炸。**图表形态未取得 → ⏳仍待复验**（用户浏览器目检或读图引擎恢复时补；P3 折线图参照退居 ITAD 侧）。

---

## 四、新闻 RSS 候选复搜（新闻模块数据源）

### 4.1 mcnews.meloong.com — ⏳仍待复验（修正：403 非空响应）

- 夜间 2 次空响应 → 白天重取：`https://mcnews.meloong.com`（浏览器 UA+AL）= **403 Forbidden**，空 body，`Server: SLT`（腾讯 CDN），`X-Cache-Lookup: Return Directly`（10:19、11:46 两次一致）；`http://www.mcnews.meloong.com` = 连接失败 000。
- **修正夜间结论 F11**：站点并非"无响应"，而是 CDN 层主动拒绝（403）。可能的解释：UA/IP 策略或站点访问策略变更——但**不下"已死/不可用"结论**（设计对照纪律：获取失败≠不存在）。⏳待用户浏览器或换出口复验。对 F11 评估完整性影响：PCL2 默认新闻源当前对本机不可读，生态评估维持等待。

### 4.2 MCBBS `forum.php?mod=rss` — ⏳仍待复验

- `https://www.mcbbs.net/forum.php?mod=rss` 与 `...&fid=47`（http/https 均试）= **000 连接失败**（DNS/连接层不可达），与夜间 R12 一致。未取得。⏳

### 4.3 游民星空 / 3DM 公开 RSS — 无原生端点；RSSHub 中间层源码级可得

- bing/exa 复搜"游民星空 RSS 订阅/gamersky feed"：仅站点自身栏目页，**无公开 RSS 端点**（站点 HTML+SEO 形态），与夜间 F12 一致。
- **RSSHub 路由源码级确认**（`api.github.com/repos/DIYgod/RSSHub/contents/lib/routes/gamersky` + raw 源码，11:10，经代理）：
  - 游民星空 `/gamersky/news/:type`：今日推荐（nodeId 11007）/ 单机电玩（129）/ NS（21160）/ 手游（20260）/ 网游（20225）/ 业界（21163）/ 硬件（20070）/ 科技 … — **中文游戏资讯中间层路由存在且文档化**。
  - 3DM：RSSHub 无 3DM 路由；未发现公开 RSS 端点 → 中文第二源候选维持空缺。

### 4.4 GitHub"Steam/游戏新闻+价格"竞品复搜 — ✅维持"赛道空白"（F9 强化）

- `api.github.com/search/repositories?q=steam+news+tracker`（11:05）：5 仓，最强 2★（TheHolyOneZ/ZSteamTracker=Discord cog；cmckee786/SteamNews=脚本；seifer8ff/steam-news=单页应用——均微型）。
- `q=steam+deals+price+tracker`：18 仓，最强 8★（steammarketscraper=CS2 皮肤市场；RowJCo/SteamDealsTracker=邮件提醒 web app；其余 0–2★）。
- **夜间 F9 修正与强化**：换两组关键词（夜间为"steam news aggregator"/"game news rss aggregator"），最强命中由 3★→8★ 但仍全为微型/玩具项目；**独立"Steam 新闻/价格聚合"桌面工具赛道空白结论维持**。价格侧商业站（ITAD/SteamDB/XD.deals）存在但 GitHub 开源生态无成熟竞品——SWDM 价格模块无直接开源对标，设计须自证。

### 4.5 RSSHub 公开 Steam 新闻路由 — ✅源码级可得（新增技术通道）

- 源码实读 `lib/routes/steam/news.ts`（11:10，经代理，全量）：
  - 路由 `/steam/news/:appid/:language?`（示例 `/steam/news/958260/english`），语言表含 **schinese（简体中文）**，默认 english，`limit` 查询参数
  - feature flags：`requireConfig=false`、`requirePuppeteer=false`、`antiCrawler=false` → **匿名、无需配置、可自建**
  - 底层数据源= `store.steampowered.com/events/ajaxgetpartnereventspageable/`（**partner events API，不是 ISteamNews**）：返回 announcement body（BBCode）→ bbobHTML 转 HTML、`{STEAM_CLAN_IMAGE}` 替换为 clan.fastly.steamstatic.com、标题图/胶囊图、posttime/updatetime、gid、tags
  - radar 源：steamcommunity.com/app/:appid（/allnews、/announcements、/news）
- 其他 steam 路由：`appcommunityfeed` / `curator` / `search` / `sharefile-changelog` / `workshop-search`。
- **公共实例 rsshub.app = 403 CF 挑战**（13:14，"Just a moment…"）→ 公共实例当前不可用；采信口径按任务书"只记录可得性"：**路由存在且自建可用（源码级），公共实例不可用**。
- 对 SWDM 新闻模块：与夜间 F1（ISteamNews）/F2（store RSS）构成**同数据第三通道**——store events API（公告级、含更新公告）。降级链建议：ISteamNews → store RSS → store events API。RSSHub 的 BBCode→HTML 解析逻辑（含 olist/list/previewyoutube/video 标签处理）可作自研解析器的参照实现。

---

## 五、与夜间结论对照总表

| # | 复验项 | 夜间结论（digest_2026-10-08_B/C） | 白天复验结果 | 判定 |
|---|---|---|---|---|
| 1 | Playnite GameDetails 分区 | （无对应项，wave-2 新增） | XAML 源码级全布局参数取得 | ✅新增通过 |
| 2 | GOG Galaxy 游戏页分区 | （无对应项） | store 级分区✅；客户端级（云存档/成就 tab）未取得 | ⏳部分 |
| 3 | Steam 库详情页分区 | （无对应项） | Valve 官方新库公告+社区中心页分区实证 | ✅新增通过（DLC 项部分） |
| 4 | ITAD 页面结构 | C §3.2：C 级摘要（price history+reviews+players） | HTML 结构级实证：Prices/History/Stats/Regions 四分区+Wait/Collect/Ignore/Shop/Heat 控件 | ✅坐实细化 |
| 5 | ITAD 折线图形态/颜色 | C 待复验清单 | 图表客户端渲染，HTML 不可得；读图 4 次失败 | ⏳视觉仍待复验 |
| 6 | SteamDB 图表形态 | F4 弯路（CF 挑战+无 API 声明） | 白天 403 CF 复现（两次探测） | ⏳图表形态待复验（弯路判定维持） |
| 7 | mcnews.meloong.com | F11 空响应（待复验） | 403 CDN（空 body，Server:SLT） | ⏳修正（存活但拒绝，未判死） |
| 8 | MCBBS RSS | R12 无输出 | 000 连接失败复现 | ⏳维持待复验 |
| 9 | 游民/3DM RSS | F12 未发现 | 无公开端点；RSSHub gamersky 路由源码级存在 | ✅修正（中间层路径明确） |
| 10 | GitHub 新闻聚合竞品 | F9 赛道空白（最强 3★） | 换关键词 max 2★/8★ 全微型 | ✅维持强化 |
| 11 | RSSHub Steam 新闻路由 | C/F12"未实测不采信" | 源码级确认（匿名自建可用；公共实例 CF403） | ✅新增可得 |

---

## 六、对 SWDM 2.1 的落点（交 captain 转 gui/steam-net 域）

1. **IA 支柱①**：Steam 官方库详情页=顶部 Post Game Summary（成就+截图+卡牌）+底部 Community Content+Friends Who Play——"成就/截图/社区内容挂游戏详情页"是 Valve 官方同构样本；SWDM 的工坊/新闻/价格子分区与 Steam 同为"游戏作用域分区"（Playnite 默认主题不含，需自建）。
2. **价格模块**：ITAD 四分区 IA（Prices/History/Stats/Regions）+ Wait/Collect/Ignore/Shop 控件族可作 P1/P2/P3 结构级设计依据；**折线图自绘 Path（C digest P3 建议）维持推荐**——HTML 无法佐证 ITAD 图表具体形态，颜色编码须待读图或用户目检后定档（不预设）。
3. **新闻模块**：三通道匿名降级链=ISteamNews（F1）→ store RSS（F2）→ store events API（RSSHub 同源，4.5）；events API 的 BBCode→HTML 解析可参考 RSSHub 实现。中文源路线=RSSHub 自建（gamersky 路由源码级可得）；mcnews/MCBBS 维持待复验，**不阻塞新闻模块主链路**（官方三通道已足够零账号体验）。
4. **读图纪律遗留**：`unread_shots/itad_hist_shot.png` 待读图引擎恢复后复读（或用户目检）；SteamDB 图表形态同此路径。

## 附：工具与环境教训（研究方法层）

- 本机直连可用性按主机+时间双漂移：api/store/isthereanydeal/bing 稳定直连；`raw.githubusercontent.com` 10:24 直连 200→11:11 直连 000（代理 200）——研究轮抓取须 curl+代理回退兜底。
- modlens 读远程 URL 不稳定（200s 超时）；下载本地化后仍超时；`read_image` 视觉桥同时报 internal error——读图引擎间歇性故障（与 qa-shot-B2r 13:23 的"间歇性判定"一致），非截图源问题。
- bing 中文检索对"页面分区/IA 构成"类查询命中率低（多为官网泛页）；exa 引擎对英文技术查询有效得多（ITAD/GOG/RSSHub 命中均来自 exa）。
- web_fetch 不走系统代理且对慢站 30s 超时（mcnews 超时而 curl 得 403）——研究轮抓取主通道=PowerShell curl.exe（W2-A 同日结论复现一致）。

---

## 附二：W2-B2（3a5e87d8）独立复验补遗 · 2026-10-09 13:16–14:05

> 本节为重派 subagent W2-B2 的独立复验结果，与 W2-B 正文**交叉对账**后追加（未改动 W2-B 原文；唯一新增内容）。全部证据为 W2-B2 独立重取。

### 交叉一致项（W2-B 结论独立复现，维持）

| 项 | W2-B2 独立证据 | 判定 |
|---|---|---|
| Playnite GameDetails | pwsh Invoke-RestMethod 直抓同一 raw 文件（8,532 字节，13:19），逐行实读结论与 §1.1 完全一致：根 Grid 4×2、FadeImage 背景、38px 标题、元数据横排 4 列（Time Played/Last Activity/Release Date/Platform，列间距 50px）、ButtonEx×2（Context/Options）、HtmlTextView+ScrollViewerEx（CustomScrollAmount=42）。默认主题无 tabs、无新闻/工坊/价格独立分区 | ✅ 双源一致 |
| ITAD 页面结构 | 独立抓 `/game/cyberpunk-2077/info/`+`/history/`（均 200）：主导航=Prices/History/Stats/Regions 四 tab；地理识别 CN/CNY；Svelte SSR+客户端渲染，History 页初始 HTML 无图表数据点（53 个 svg 全为图标，0 个 path/canvas） | ✅ 双源一致 |
| SteamDB | 白天 2 次探测（直连 403 9KB + 代理 403 10.6KB，13:32/13:41）CF 挑战复现 | ✅ 双源一致 |
| mcnews.meloong.com | HEAD 头级证据补强：`HTTP/1.1 403 Forbidden, Server: SLT, Content-Length: 0, X-Cache-Lookup: Return Directly, X-NWS-LOG-UUID`（直连+代理均 403，13:44）——腾讯 CDN 边缘主动拒绝，**非站点宕机**；维持"存活但拒绝"口径不下死结论 | ✅ 双源一致（证据更强） |
| MCBBS RSS | `forum.php?mod=rss` 与 `&fid=0` 直连均 000（40ms 内连接层失败，13:50） | ✅ 双源一致 |
| GitHub 赛道空白 | 第 3/4 组关键词复搜（13:48，GitHub API 经代理）：`steam+news+notifier`=4 仓最强 7★（Discord bot）、`steam+news+aggregator`=1 仓 0★、`game+news+desktop+reader`=0、`steam+announcements+tracker`=0 | ✅ F9 再强化 |

### W2-B2 新增证据（W2-B 未覆盖）

1. **ITAD Steam shop id = 61**（`_itad_cyberpunk.html` 内嵌 shops 映射 `"61":["Steam",0]`，13:28）：**解决 C digest 待复验第 6 项**（"Steam 的 shop id 数值待查"，原 OpenAPI 截断段未覆盖）；与 steam-net 域白天实测 `lookup/id/shop/61/v1` 匿名 200 互证。→
   P6/价格模块桥接端点可直接落 `POST /lookup/id/shop/61/v1`。
2. **ITAD /info/ 页内嵌数据 JSON 结构实证**：`reviews[{source,count,positive,neutral,negative,url}]`（Steam 评测 887,667 条 87% 好）、`stats{rank,waitlisted,collected}`、`players{current,day,week,peak,series:[date,count]…14 日序列]}`、`hltb`、MetaCritic 摘要外链、`Included in Steam Family Sharing` 徽章。→ 说明 ITAD 站点侧 rich info 与 C digest §3.1 `GET /games/info/v2` 字段一一对应（API 字段黄金集的站点呈现佐证）。
3. **GOG Galaxy 客户端级 tab 二手源佐证**（W2-B 仅 store 级）：
   - GOG 官方论坛答复（2021-07）：客户端点开游戏后顶部 **[My Progress] tab = 成就列表**（`gog.com/forum/general/is_there_a_way_to_see_an_achievement_list_for_games_on_gog`）
   - Neowin Euporie 更新报道（2019-11）：游戏库页 **Extras tab = goodies/离线安装包/云存档备份**（`neowin.net/news/gog-enhances-its-galaxy-20-closed-beta-with-the-euporie-update`）
   - GOG 官方 wishlist 反馈：库内游戏页当前分 **Headlines/Description** 两栏（`gog.com/wishlist/galaxy/...`）
   - 合成：客户端游戏页=**顶部 tabs（Headlines/概览 · Description · Extras · My Progress/成就）**，与 store 级分区互补。仍非官方一手文档 → 客户端级分区=**二手源佐证，⏳用户本机截图可终验**（读图纪律）。GOG support changelog 页（support.gog.com）代理 403 未得（Zendesk 防护）。
4. **Steam 官方新库公告完整分区清单**（`_steam_libraryupdate.html`，58KB，13:32 经代理 200——W2-B 引用即此本）：Game Pages 轮播 5 项完整提取=**Everything in One Place / Post Game Summary（成就+截图+集换卡牌）/ Friends Who Play / Friends' Posts（好友截图+成就+状态 feed）/ Community Content（fan art/guides/videos/memes 落地页底）**；库主页 7 架=Updates/Recent/Friends' Activity/Custom Shelves×2/Drag and Drop/Dynamic Collections；补丁注记含"Add screenshots section to pages for non-Steam games"。→ M3"分区=页内 section"在 Valve 官方样本形态=**纵向 feed 分区（非 tabs）**，与 ITAD 的 tab 形态构成两种正交参照。
5. **FeedX 3DM 全文 RSS 实测可用**（`feedx.net/3dmgame`，200，54KB，13:50）：第三方中间层（非 3DM 官方）；配合 RSSHub gamersky 路由 → 中文游戏资讯**中间层路线两条皆可得**（一条 RSSHub 自建源码级、一条 FeedX 公开实例级）。RSSHub 文档 game 页实读：Steam 节仅有 `/steam/search` 路由（docs 层），/steam/news 的源码级证据以 W2-B §4.5 为准（公共实例 rsshub.app/steam/news 实测 403，与 W2-B 13:14 观察一致）。
6. **读图桥 14:05 恢复 + 证据文件更正**：`read_image` 成功读取 `unread_shots/itad_hist_shot.png`——**该图实为 SteamDB 首页截图**（暗色主题；Most Played Games 与 Trending Games 双表格；Trending 列内嵌**迷你趋势 sparkline**；顶栏 Menu/SteamDB/Search/Sales/Charts/Calculator/Calendar/Patches/Discord），**并非 ITAD 价格历史图**。更正 W2-B §二对该文件的隐含假设：
   - ITAD 折线图视觉**仍未经读图验证**（该截图不能作为 ITAD 证据）；
   - 意外取得 **SteamDB 局部视觉实证**（暗色表格+sparkline 形态，读图级 B+ 证据）——SteamDB 价格历史**图表本身仍待复验**（CF 403+站方声明维持），但其站点视觉语言（暗色+表格+行内 sparkline）已可作 P3 的**弱参照**。
   - 读图引擎状态更正：13:20–14:00 间歇故障后 **14:05 恢复**（read_image 直接读本地 PNG 成功；modlens 远程/本地化路径仍 200s 超时）。
7. **ITAD History 页无 SSR 数据**：53 个 SVG 全为 FontAwesome 图标（viewBox 512/448/576/384 系），无 chart path/canvas/axis 元素 → 图表 100% 客户端渲染，HTML 途径不可得视觉形态（与 W2-B 结论一致，我侧为独立计数验证）。

### W2-B2 结论判定汇总

- ✅复验通过（白天取得证据）：Playnite GameDetails 源码级（双源）/ Steam 库详情页官方公告级 / ITAD 结构级 / ITAD shop id=61 + 数据 JSON 结构（新增）/ GitHub 赛道空白（4 组关键词）/ RSSHub gamersky + FeedX 中文中间层 / SteamDB 局部视觉（读图级，弱参照）。
- ⏳仍待复验：GOG Galaxy 客户端级分区（二手源佐证，待用户截图终验）/ ITAD 价格历史折线图视觉（读图不可达+HTML 无数据；该截图属 SteamDB 误标已更正）/ SteamDB 价格历史图表形态（CF 403 白天复现 2 次，尊重站方不重复轰炸）/ mcnews（403 CDN 拒绝，待换出口或浏览器）/ MCBBS RSS（000 连接层失败）。
- ❌推翻夜间结论：无（零推翻）。修正 1 项：W2-B 摘要内"unread_shots 待复读"的图被读图后确认为 SteamDB 首页而非 ITAD 历史图（证据归位更正，非结论推翻）。
- 视觉类读图标注：SteamDB 首页=**已读图验证**（暗色+表格+sparkline）；ITAD 折线图=**未经读图验证**；GOG 客户端=**未经读图验证**；Steam 库详情页=文本级官方证据（未读图，公告无配图可读）。
