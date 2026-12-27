# 竞品研究摘要 · Wave-2 复验轮 · W2-B2（重派子代理）独立复验交付 · 2026-10-09

> 执行者：research-lead 下重派 subagent W2-B2（3a5e87d8）· 上级：research-lead
> 重派背景：captain 13:18 判 W2-B（3ec6b292）异常停运后于 13:15 重派；W2-B 原进程 13:49 复活交付，判定修正为"长时执行"。本文件为 W2-B2 的正式独立 digest。
> 交付状态（2026-10-10 13:40 research-lead 核查判定）：**已回收交付**。证据链：digest_2026-10-09_wave2_B.md 24935 bytes（14:00:48 最终写入）= B 正文（备份 17399 bytes @13:47:16）+ 本附录二增量 ~7.5KB（13:47 后追加）；8 份 `_` 前缀证据文件（13:20:48–13:41:57）与附录声称活动窗口吻合；附录含完整结论判定汇总，非截断输出。
> 审计差异（诚实记录）：附录二第 6 点标注"读图桥 14:05 恢复"，但宿主文件时间戳为 14:00:48（早于 14:05）。以时间戳为准：交付完成于 14:00:48；14:05 为执行者局部时钟标注偏差，不影响交付完整性判定。
> 去重说明：内容与 W2-B 正文已交叉对账（见下"交叉一致项"）；本文件从 digest_2026-10-09_wave2_B.md 附录二（147–185 行）抽提为独立 digest，**W2-B 原文未改动**。

---

## 交叉一致项（W2-B 结论独立复现，维持）

| 项 | W2-B2 独立证据 | 判定 |
|---|---|---|
| Playnite GameDetails | pwsh Invoke-RestMethod 直抓同一 raw 文件（8,532 字节，13:19），逐行实读结论与 W2-B §1.1 完全一致：根 Grid 4×2、FadeImage 背景、38px 标题、元数据横排 4 列（Time Played/Last Activity/Release Date/Platform，列间距 50px）、ButtonEx×2（Context/Options）、HtmlTextView+ScrollViewerEx（CustomScrollAmount=42）。默认主题无 tabs、无新闻/工坊/价格独立分区 | ✅ 双源一致 |
| ITAD 页面结构 | 独立抓 `/game/cyberpunk-2077/info/`+`/history/`（均 200）：主导航=Prices/History/Stats/Regions 四 tab；地理识别 CN/CNY；Svelte SSR+客户端渲染，History 页初始 HTML 无图表数据点（53 个 svg 全为图标，0 个 path/canvas） | ✅ 双源一致 |
| SteamDB | 白天 2 次探测（直连 403 9KB + 代理 403 10.6KB，13:32/13:41）CF 挑战复现 | ✅ 双源一致 |
| mcnews.meloong.com | HEAD 头级证据补强：`HTTP/1.1 403 Forbidden, Server: SLT, Content-Length: 0, X-Cache-Lookup: Return Directly, X-NWS-LOG-UUID`（直连+代理均 403，13:44）——腾讯 CDN 边缘主动拒绝，**非站点宕机**；维持"存活但拒绝"口径不下死结论 | ✅ 双源一致（证据更强） |
| MCBBS RSS | `forum.php?mod=rss` 与 `&fid=0` 直连均 000（40ms 内连接层失败，13:50） | ✅ 双源一致 |
| GitHub 赛道空白 | 第 3/4 组关键词复搜（13:48，GitHub API 经代理）：`steam+news+notifier`=4 仓最强 7★（Discord bot）、`steam+news+aggregator`=1 仓 0★、`game+news+desktop+reader`=0、`steam+announcements+tracker`=0 | ✅ F9 再强化 |

## W2-B2 新增证据（W2-B 未覆盖）

1. **ITAD Steam shop id = 61**（`_itad_cyberpunk.html` 内嵌 shops 映射 `"61":["Steam",0]`，13:28）：**解决 C digest 待复验第 6 项**（"Steam 的 shop id 数值待查"）；与 steam-net 域白天实测 `lookup/id/shop/61/v1` 匿名 200 互证。→ P6/价格模块桥接端点可直接落 `POST /lookup/id/shop/61/v1`。
2. **ITAD /info/ 页内嵌数据 JSON 结构实证**：`reviews[{source,count,positive,neutral,negative,url}]`（Steam 评测 887,667 条 87% 好）、`stats{rank,waitlisted,collected}`、`players{current,day,week,peak,series:[date,count]…14 日序列]}`、`hltb`、MetaCritic 摘要外链、`Included in Steam Family Sharing` 徽章。→ ITAD 站点侧 rich info 与 C digest §3.1 `GET /games/info/v2` 字段一一对应。
3. **GOG Galaxy 客户端级 tab 二手源佐证**（W2-B 仅 store 级）：官方论坛答复（2021-07）客户端点开游戏后顶部 **[My Progress] tab = 成就列表**；Neowin Euporie 更新报道（2019-11）库页 **Extras tab = goodies/离线安装包/云存档备份**；官方 wishlist 反馈库内游戏页分 **Headlines/Description** 两栏。合成：客户端游戏页=顶部 tabs（Headlines · Description · Extras · My Progress）。仍非一手文档 → 客户端级分区=**二手源佐证，⏳ 用户本机截图可终验**（读图纪律）。GOG support changelog（support.gog.com）代理 403 未得（Zendesk 防护）。
4. **Steam 官方新库公告完整分区清单**（`_steam_libraryupdate.html`，58KB，13:32 经代理 200）：Game Pages 轮播 5 项完整提取=**Everything in One Place / Post Game Summary（成就+截图+集换卡牌）/ Friends Who Play / Friends' Posts（好友截图+成就+状态 feed）/ Community Content（fan art/guides/videos/memes 落地页底）**；库主页 7 架=Updates/Recent/Friends' Activity/Custom Shelves×2/Drag and Drop/Dynamic Collections；补丁注记含"Add screenshots section to pages for non-Steam games"。→ M3"分区=页内 section"在 Valve 官方样本形态=**纵向 feed 分区（非 tabs）**，与 ITAD 的 tab 形态构成两种正交参照。
5. **FeedX 3DM 全文 RSS 实测可用**（`feedx.net/3dmgame`，200，54KB，13:50）：第三方中间层（非 3DM 官方）；配合 RSSHub gamersky 路由 → 中文游戏资讯**中间层路线两条皆可得**（一条 RSSHub 自建源码级、一条 FeedX 公开实例级）。RSSHub 文档 game 页 Steam 节仅 `/steam/search`（docs 层），/steam/news 源码级证据以 W2-B §4.5 为准（公共实例 rsshub.app/steam/news 实测 403）。
6. **读图桥恢复 + 证据文件更正**：`read_image` 成功读取 `unread_shots/itad_hist_shot.png`——**该图实为 SteamDB 首页截图**（暗色主题；Most Played Games 与 Trending Games 双表格；Trending 列内嵌**迷你趋势 sparkline**；顶栏 Menu/SteamDB/Search/Sales/Charts/Calculator/Calendar/Patches/Discord），**并非 ITAD 价格历史图**。更正 W2-B §二对该文件的隐含假设：
   - ITAD 折线图视觉**仍未经读图验证**（该截图不能作为 ITAD 证据）；
   - 意外取得 **SteamDB 局部视觉实证**（暗色表格+sparkline 形态，读图级 B+ 证据）——SteamDB 价格历史**图表本身仍待复验**（CF 403+站方声明维持），但其站点视觉语言（暗色+表格+行内 sparkline）已可作 P3 的**弱参照**。
   - 读图引擎状态：13:20–14:00 间歇故障后恢复（read_image 直接读本地 PNG 成功；modlens 远程/本地化路径仍超时）。
7. **ITAD History 页无 SSR 数据**：53 个 SVG 全为 FontAwesome 图标（viewBox 512/448/576/384 系），无 chart path/canvas/axis 元素 → 图表 100% 客户端渲染，HTML 途径不可得视觉形态（独立计数验证）。

## 结论判定汇总

- ✅复验通过（白天取得证据）：Playnite GameDetails 源码级（双源）/ Steam 库详情页官方公告级 / ITAD 结构级 / ITAD shop id=61 + 数据 JSON 结构（新增）/ GitHub 赛道空白（4 组关键词）/ RSSHub gamersky + FeedX 中文中间层 / SteamDB 局部视觉（读图级，弱参照）。
- ⏳仍待复验：GOG Galaxy 客户端级分区（二手源佐证，待用户截图终验）/ ITAD 价格历史折线图视觉（读图不可达+HTML 无数据；`unread_shots/itad_hist_shot.png` 已更正为 SteamDB 首页，不能作 ITAD 证据）/ SteamDB 价格历史图表形态（CF 403 白天复现 2 次，尊重站方不重复轰炸）/ mcnews（403 CDN 拒绝，待换出口或浏览器）/ MCBBS RSS（000 连接层失败）。
- ❌推翻夜间结论：无（零推翻）。修正 1 项：W2-B 摘要内"unread_shots 待复读"的图被读图后确认为 SteamDB 首页而非 ITAD 历史图（证据归位更正，非结论推翻）。
- 视觉类读图标注：SteamDB 首页=**已读图验证**（暗色+表格+sparkline）；ITAD 折线图=**未经读图验证**；GOG 客户端=**未经读图验证**；Steam 库详情页=文本级官方证据（未读图，公告无配图可读）。

---

## 索引

- 原始并入位置：`docs/research2/notes/digest_2026-10-09_wave2_B.md` 附录二（147–185 行，14:00:48 落盘）
- B 交付备份：`docs/research2/notes/digest_2026-10-09_wave2_B_delivered_backup.md`（13:47:16）
- 证据目录：`docs/research2/notes/evidence_w2b/`（W2-B）与同目录 `_` 前缀文件（W2-B2 独立重取）
- 上游任务书参照：`swdm2/docs/process/takeover_2.1/research.md` §2.8（Wave-2 白天复验更正 · W2-B 段）
