# 摘要 C：game-centric 信息架构 + 价格/史低展示设计 + WPF 实现线索

**子域**：C（启动器类 IA + 价格展示设计 + WPF 桌面实现技巧线索）
**日期**：2026-10-08（夜间 22:00–22:50，本机网络不稳定，bing 引擎整夜不可用，exa/tavily/keenable 可用）
**上级**：research-lead（parent dc6f014b）
**纪律声明**：本文所有"待复验"标记 = 该来源当夜未取到一手内容，**不构成"不存在/不可行"结论**。参数类数值一律标"待重标定"。

**跨域校对注记（2026-10-08 23:55，steam-net 实摸定案）**：ITAD 旧 v01/v02 端点已全部 404 关停；真实 API 迁移到新路径（`games/overview/v2`、`games/prices/v3`、`lookup/id/shop/{shopId}/v1` 等 48 端点，OpenAPI 2.11.0）。本文核查结论：① **无 v01/v02 基路径旧写法**；② 保留的新路径引用（与实摸一致）：`POST /games/overview/v2`、`POST /games/prices/v3`、`POST /lookup/id/shop/{shopId}/v1`；③ 下列带版本后缀端点引用属 **OpenAPI 2.11.0 文档口径，存活与否未经实摸，待 steam-net 核验**（最终存活判定与新路径清单见 steam-net 域契约文档）：`GET /games/lookup/v1`、`GET /games/search/v1`、`POST /games/historylow/v1`、`POST /games/storelow/v2`、`GET /games/info/v2`、`GET /games/history/v2`（后者见本文"待复验"第 7 项）。字段黄金集 obj.deal 与 ToS 四约束不涉及端点版本，结论不受影响。

---

## 〇、调研环境纪要（影响证据强度）

- bing 全夜返回 0 结果（fallback exa 成功）；`web_fetch` 成功率约 1/2：成功 = Playnite Desktop 手册、ITAD OpenAPI raw GitHub；失败（30s 超时）= Playnite Fullscreen 手册、DeepWiki Game Views、context7 llms.txt。
- 结论强度分级：**A 级**（一手官方文档/规范全文：ITAD OpenAPI 2.11.0、Playnite Desktop 手册、ScottPlot 官方 FAQ）；**B 级**（官方仓库文件/官方帮助页：Prism MainWindow.cpp、Prism Wiki、Steam Big Picture 官方 FAQ）；**C 级**（二手/摘要/站点首页片段：Deku Deals、SteamDB、Epic、PCL2 仓库目录）；**D 级**（检索未命中、凭公开界面常识描述并明确标注待复验：GOG Galaxy 游戏页、Steam 库详情页、ITAD 网站视觉）。

---

## 一、调研清单（工具/站点 + 来源 + 强度 + 时间）

### 启动器类（IA）
| 工具 | 来源 | 强度 |
|---|---|---|
| Playnite（Desktop Mode） | https://api.playnite.link/docs/manual/gettingStarted/playniteDesktopMode.html （官方手册，HTTP 200 全文） | A |
| Playnite（Fullscreen） | https://api.playnite.link/docs/manual/gettingStarted/playniteFullscreenMode.html （**超时未取**）；GitHub: `Playnite.FullscreenApp/Themes/Fullscreen/Default/Views/GameDetails.xaml`（存在性已证） | C（全文待复验） |
| Playnite Game Views | https://deepwiki.com/JosefNemec/Playnite/3.4-game-views （**超时未取**，摘要：Details/Grid/List 三视图定义） | C（待复验） |
| Prism Launcher | https://prismlauncher.org/ ；https://github.com/PrismLauncher/PrismLauncher/blob/803115cf/launcher/ui/MainWindow.cpp ；https://prismlauncher.org/wiki/help-pages/loader-mods/ | B |
| GOG GALAXY | https://www.gogalaxy.com/zh-cn/download （仅下载页）；游戏详情页结构未取到 | D（待复验） |
| Epic Games Launcher | https://eathealthy365.com/a-guide-to-the-epic-games-store-launcher （二手导览）；mac.softpedia 评测（"sidebar provides quick access to your library"） | C |
| Steam 库 / Big Picture | https://help.steampowered.com/en/faqs/view/3725-76D3-3F31-FB63 （官方 FAQ）；https://store.steampowered.com/bigpicture （官方页）；flyawaysimulation 问答（Library/Store/downloads/friends/settings/Steam Input 分区列举） | B |
| PCL2（轻量，深度细节等 B 摘要） | https://github.com/Meloong-Git/PCL 仓库目录（`Pages/PageDownload/Comp/PageComp.xaml` 等）；CVE-2025-31488（自定义主页 WebBrowser 加载网页）；pcl2.ijinshan/aoe.top 官网 | C |

### 价格/史低类
| 站点/API | 来源 | 强度 |
|---|---|---|
| IsThereAnyDeal API（OpenAPI 2.11.0） | https://raw.githubusercontent.com/IsThereAnyDeal/API/master/dist/openapi.yaml （**全文已取**，HTTP 200）；https://docs.isthereanydeal.com/ （**超时未取**） | A |
| IsThereAnyDeal 网站 | https://isthereanydeal.com/ + /welcome/ （摘要：game 详情页=price history + reviews + player count；Waitlist 通知） | C（页面字段视觉待复验） |
| SteamDB | https://steamdb.info/ （摘要："Player charts, price history across all regions"）；https://www.steamdb.com/en/tools/steam-price-history （摘要：7 区每日价格记录 + 12 区 live check） | C（图表形态待复验） |
| Deku Deals | https://www.dekudeals.com/ （首页片段实证：`$59.99 $34.99 -42% Lowest price ever`）；androidauthority 介绍文（wishlist 邮件/推送通知，2018 至今） | C |

### WPF 实现
| 主题 | 来源 | 强度 |
|---|---|---|
| ScottPlot | https://scottplot.net/faq/mvvm/ （官方 FAQ：**不做 MVVM 绑定**，原始数组访问、用户控制重绘时机）；GitHub Issue #2716（>3M 点 resize 慢）；Discussion #1057（WPF 控件=offscreen Bitmap 重定向） | A |
| LiveCharts 2 | https://www.livecharts.dev/docs/WPF/2.0.4/samples.lines.autoupdate （官方样本：CommunityToolkit.Mvvm + LineSeries + 自动更新） | A |

---

## 二、game-centric 信息架构发现

### 2.1 Playnite（Desktop Mode，A 级）
- **导航层级**：侧栏（Sidebar，L0 视图切换/快捷软件启动）→ 库面板（Library Panel，L1）→ 选中游戏 → Details 面板（L1 内联，**非独立页**）。
- **面板构成**：① Sidebar；② Top panel（筛选/面板开关/视图切换/动作）；③ Explorer panel（按任意属性过滤库）；④ Library Panel（Details/Grid/List 三视图）；⑤ Filter panel。
- **三视图差异**：Details=左列紧凑列表+右列详情与媒体；Grid=封面网格，**悬停后点 ℹ️ 开 compact 详情面板**（1 步）；List=可排序表格（右键列头配置列）。
- **交互路径**：Grid 视图 = 封面 → 悬停显露 ℹ️ → 点击开详情（≈1.5 步）；Details 视图 = 选中即显（0 额外步）。返回=侧栏常驻。
- **模式名**：**侧栏枢纽 + 库内选中即显（Sidebar-Hub + In-place Detail）**。
- **键位**：Enter=启动/安装；F3=编辑元数据；CTRL-F 搜索；F11 切 Fullscreen。

### 2.2 Playnite Fullscreen（C 级，待复验）
- 控制器支持、客厅/主机式体验；视图结构存在 `GameDetails.xaml`（全屏主题独立游戏详情视图）。推断：选中游戏 → **独立 GameDetails 页**（与 Desktop 的 In-place 相反）→ 返回靠手柄 B/Back。
- **模式名**：**Hub-Spoke（10-foot）**。
- 待复验：GameDetails 内分区清单（截图/成就/链接等）。

### 2.3 Prism Launcher（B 级）
- **核心概念**："instance"=独立 Minecraft 安装（独立版本/mods/设置）。实例即"游戏对象"。
- **导航层级**：主窗口=实例列表（L0）+ 实例工具栏（重命名/启动按钮插入 LaunchInstance 前，MainWindow.cpp 实证）→ 选中实例 → **实例内分区页面**（Version / Mods / Settings / Screenshots / Notes 等，多页或 tab）。
- **Mods 页**：镜像实例 mods 文件夹，显示 mod 的 name/version/description/authors，支持拖放加入（Prism Wiki）。
- **交互路径**：实例列表 → 双击/启动 → （实例页/直接进游戏）。分区在实例页内切换。
- **模式名**：**Master-Detail + per-instance 分区页（对象作用域分区）**。
- 这是与 SWDM 2.1"游戏下级分区"最同构的样本：**分区不挂在全局导航上，而挂在被选中的对象上**。

### 2.4 GOG GALAXY（D 级，待复验）
- 侧栏/顶栏全局区（库/商店/朋友）→ 游戏库 grid → 点击游戏卡 → 游戏页（公开界面常识分区：概览/新闻/论坛/截图/云存档/成就）。
- **模式名**：**全局侧栏 + 游戏详情页（对象页）**。分区清单待白天复验。

### 2.5 Epic Games Launcher（C 级）
- 左侧栏：Store / Library / Friends（+ Unreal Engine 市场）。Library=个人集合（安装/启动/更新/管理）。
- 游戏卡 → 详情/启动；商店页与库页分离。
- **模式名**：**全局侧栏 + 库 grid → 游戏卡**（Epic 的"游戏下级分区"很薄：商店属性强，游戏内分区远少于 Steam/GOG）。

### 2.6 Steam 库与 Big Picture（B 级）
- **桌面库**：库 grid/list → 单击游戏 → 游戏详情页（分区公开常识：公告/创意工坊/社区中心/截图/DLC/成就/好友活动；上栏全局=商店/库/社区/视图）。详情页结构待复验。
- **Big Picture**：官方 FAQ 定位=电视+手柄；console-like、大图标、简单菜单；分区=Library / Store / downloads / friends / settings / Steam Input（flyawaysimulation 列举）；新版 BPM 复用 **Steam Deck 同套 UI**（YouTube 教程述）。
- **模式名**：**10-foot Hub-Spoke**；选游戏 → 大细节页（启动为首键，其余分区平铺）。

### 2.7 PCL2（C 级，深度细节留给 B 摘要 digest_2026-10-08_B_content_benchmarks.md，尚未生成）
- 仓库结构实证：`Plain Craft Launcher 2/Pages/PageDownload/Comp/PageComp.xaml`、`PageDownloadCompDetail.xaml.vb`——**Pages/ 分目录 + Comp/ 页面内组件拆分**，与 SWDM `Ui/Pages` + `Ui/Controls` 结构同构。
- 自定义主页可嵌入 WebBrowser 控件加载网页（CVE-2025-31488 记录该能力）→ PCL2"主页"=可定制内容容器。
- ~15 MB 安装包；下载/MOD 管理/皮肤定制/整合包。
- 待 B 摘要到手后补：主页→各功能页过场具体参数、页面切换动画细节。

### 2.8 对 SWDM 2.1 IA 的映射（对照既定方案）
既定方案：启动=选一款游戏（球体主页=入口）；工坊/新闻/价格=该游戏下级分区；下载/库/设置=全局；不做多游戏横向比较。
- **SWDM 本质模式 = Steam 库/Big Picture 的 Hub-Spoke 骨架 + Prism 的"对象作用域分区"语义**：球体=L0（对象选择器）；游戏主页=L1（二级主页）；工坊/新闻/价格=L2? 或 L1 内分区 → 取舍点见 §五。
- 交互路径基线（跨样本归纳）：**选游戏 1 步（球体贴面选中即提交，参考 Steam 库单击直达详情；若学 Playnite Grid 悬停 ℹ️ 预览则多 0.5 步）→ 游戏主页 1 步 → 分区切换 0 步（主页内 tab/横条）**。主路径最短 2 步到工坊。
- 返回方式：样本一致采用"侧栏/常驻全局区 + 通用返回"；SWDM 已有球体 L0 → **每个游戏分区页必须有"回球体"可达按键**（贴合用户 2026-10-04 按键有效性纪律：每个按键每页真实有效，禁止死按键）。
- Playnite Details 视图"选中即显"提醒：**球体本身可承担"选中即预览"**（贴面聚焦=预览态，确认键=进入），不必额外加预览页——利于精简原则。

---

## 三、价格/史低信息展示设计发现

### 3.1 IsThereAnyDeal API（A 级，OpenAPI 2.11.0 全文）
**接入与合规（直接影响 SWDM 渠道一设计）**：
- Base `https://api.isthereanydeal.com`；注册应用得 API key（isthereanydeal.com/apps/my/）；key 可作 query `key` 或 header `ITAD-API-Key`。部分端点匿名可调（lookup 类 security 列空 `{} | ApiKey...`）。
- **ToS 要点**（SWDM 必须遵守）：
  1. 商业用途允许，前提是 App 对公众可用；私人个人使用允许。
  2. **应提供指向 ITAD 的链接或提及 ITAD API** → SWDM 价格分区应挂"数据来自 IsThereAnyDeal"可见标注（与 SWDM 既定"字段来源诚实标注"完全一致，无冲突）。
  3. **不得改变数据**（URL 里的 affiliate tag 不得删除、价格不得改）→ 必须**原样**存 ITAD 返回价；LLM 渠道字段只能"叠加"不能"替换" ITAD 值。
  4. **可用自有数据扩充部分数据**（原文："You MAY use only part of data provided and enrich them from your own sources"）→ **LLM 渠道合规依据**：LLM 填充的字段必须独立标注来源（LLM+模型+时间+置信），与 ITAD 字段分立。
  5. **不得做出可能被视为与 ITAD 竞争的 App** → SWDM 是 mod 下载器，价格是附加信息，不构成竞争；但若演变为比价工具则越界（弯路嫌疑预警）。
- **限流**：窗口节流，验证邮箱账户默认 **1000 请求 / 5 分钟窗口**；超限 429 + `Retry-After` header；要求"实现恰当缓存"、不得长期打满。→ **SWDM 缓存层必需；具体 TTL 待重标定**。

**数据模型与端点（价格分区字段的最小完备集）**：
- `GET /games/lookup/v1?appid=` / `?title=` → `{found, game{id,slug,title,type,mature,assets{banner145/300/400/600,boxart}}}`；`GET /games/search/v1?title=` 模糊搜索（必填 title，results≤100）。
- **`POST /games/overview/v2`（Price Overview，核心）**：批量（**requestBody gids-200 = 至多 200 个 game id**）；参数 `country`（ISO alpha-2，默认 US）、`shops`、`vouchers`；返回每游戏 **当前最优价（可限商店）+ 全网史低（所有覆盖商店）+ 当前有效 bundle**。
- `POST /games/historylow/v1`（史低，country 过滤）；`POST /games/storelow/v2`（**单商店史低**，country+shops）。
- `POST /games/prices/v3`（详细价：`capacity`=每游戏价位数、`deals`=仅折扣价、`shops` 过滤）。
- `GET /games/info/v2`：rich info——`reviews[{score,source,count,url}]`、`players{recent,day,week,peak}`、`releaseDate`、`developers/publishers`、`tags`、`stats{rank,waitlisted,collected}`、`urls.game`、`tradingCards/achievements/earlyAccess`。
- **`obj.deal`（字段黄金集）**：`shop{name}`、`price{amount,amountInt,currency}`、`regular`（原价）、`cut`（折扣%）、`voucher`、`storeLow`、**`flag`（H=Historical Low / N=New Historical Low / S=Store low）**、`drm`、`platforms`、`timestamp`、`expiry`、`url`。
- Shop↔game id 桥接：`POST /lookup/id/shop/{shopId}/v1`（商店 id → ITAD id，例 `app/220`）。
- Waitlist/Collection/Notifications 端点 + Webhook（`notification-waitlist` 事件）存在 → 降价提醒能力可挂同一 API 家族。
- Steam 的 shop id 数值待查（OpenAPI 截断段，标待复验：可用 `/shops` 端点或 lookup 实测）。

### 3.2 ITAD 网站（C 级，视觉待复验）
- 游戏详情页含 **price history + reviews + player count**（welcome 页摘要）；Waitlist=愿望单降价通知。
- 站点存在 `/game/price/history/` 路径形态（搜索结果实证）→ 独立价格历史视图。
- **视觉细节（折线/颜色编码）当夜未取到 → 待复验**；但 API 的 `flag(H/N/S)` 已证明其**徽章式史低标记**而非纯颜色。

### 3.3 SteamDB（C 级）
- 定位：免费、独立、非官方，覆盖全 Steam 目录；玩家图表 + **全区服价格历史**。
- steam-price-history 工具：2026-07-02 起七区每日记录 + 12 区 live check（摘要级，图表形态待复验）。
- **对 SWDM 的取舍**：SteamDB 无公开价格 API → **仅作视觉参照，不作数据源**（弯路嫌疑：抓页面=脆弱且无授权）。价格数据源维持 ITAD（既定渠道一）。

### 3.4 Deku Deals（C 级，首页片段实证）
- 展示格式实证：`$59.99 $34.99 -42% Lowest price ever` = **原价（划线）+ 现价 + 折扣% + 史低文字标签**四件套——可直接迁移为 SWDM 价格分区的"卡片头部"信息密度。
- 通知：wishlist → 邮件/推送（androidauthority）。
- Deku Deals 为 Switch 平台 → 展示模式可迁移，数据不可迁移。

### 3.5 来源/时效标注设计（跨样本归纳 → SWDM 落地建议）
样本做法：ITAD 用结构化 `timestamp` + `flag` 徽章 + 明确 shop 归属；Deku 用文字标签。
SWDM 建议字段层统一（诚实标注，贴合既定方案）：
```
价格字段 = { value, currency, source: "ITAD"|"LLM:<model>", fetchedAt, confidence?, notes? }
  - ITAD 渠道：confidence 可缺省（权威源），fetchedAt=API 返回 timestamp
  - LLM 渠道：必须带 model 名 + 生成时间 + 置信度（自评分或可及性标注），且 **不覆盖** ITAD 同名字段
  - 展示层：来源徽章（ITAD / LLM·模型名 · HH:mm）+ 时效（fetchedAt 相对化："3 小时前"）
```
颜色编码：折扣绿 + 史低徽章（H/N/S 式）；**不只靠颜色**（色觉无障碍 + 徽章可读）。

---

## 四、《UI 设计可迁移矩阵》

| # | 模式 | 来源 | 对 SWDM 架构兼容性 | 三原则（精简/体感/基本功能） | 建议去留 |
|---|---|---|---|---|---|
| M1 | 球体=L0 对象选择器（选中即进游戏主页） | Steam 库单击直达 + Playnite Details 选中即显 | 高：SphereHomePage+SphereGameTile 已有；GameSelectPage 语义被球体吸收 | 精简✔（减一层选择页）/体感✔（过场延续 130ms 交换）/基本功能✔ | **留**（就是既定方案本体） |
| M2 | 游戏主页（L1 二级主页）承载分区 | Prism per-instance 分区 + Big Picture 细节页 | 高：PageNavigationService 加 GameId 参数化即可（无需嵌套 Frame） | 精简✔/体感✔（主路径 2 步达工坊）/✔ | **留** |
| M3 | 分区=主页内 tabs/横条，不进全局导航 | Prism 实例页分区 + Steam 库详情页分区 | 高：TabControl/ContentControl 区域切换皆可 | 精简✔（全局只有 3 个全局项）/体感✔（切换无过场负担）/✔ | **留** |
| M4 | 全局区=下载/库/设置常驻侧栏/顶栏 | Epic 侧栏 + Big Picture 顶部分区 | 高：现有 Chrome + 页面集合不变 | ✔/✔/✔ | **留**（沿用现状即可，勿扩） |
| M5 | 封面悬停预览（ℹ️ 先预览再进入） | Playnite Grid | 中：球体贴面聚焦已等于预览态 | 精简✘（重复造预览态）/体感～/✔ | **去**（球体聚焦已覆盖该语义） |
| M6 | 10-foot 大图标/手柄导航整套 | Big Picture / Playnite Fullscreen | 低：需整套交互重设计 | 精简✘/体感～（桌面用户无收益）/✘ | **去**（弯路嫌疑：SWDM 是桌面 mod 工具，非客厅启动器；仅字号对比可有限借鉴） |
| M7 | 自定义主页嵌入网页容器 | PCL2 WebBrowser 主页 | 中：WPF WebBrowser2 可行 | 精简✘（安全面+维护面）/体感～/✔ | **去**（2.1 不做；记入远期提议） |
| P1 | 价格卡片=原价划线+现价+折扣%+史低徽章 | Deku Deals 首页实证 | 高：普通 XAML 绑定 | ✔/✔/✔ | **留** |
| P2 | 史低徽章 H/N/S 式标记 | ITAD obj.deal.flag | 高：枚举→徽章转换器 | ✔/✔（明确"新史低"）/✔ | **留** |
| P3 | 价格历史折线图 | ITAD /game/price/history/、SteamDB | 中：数据点少（几十~几百），自绘 Path 或 LiveCharts2 皆可 | 精简✔（自绘零依赖）/体感✔/✔（史低趋势=既定"价格变化"字段的可视化） | **留**（MVP 可先静态曲线后加交互） |
| P4 | 降价提醒（Waitlist 式通知） | ITAD Waitlist/Webhook + Deku 邮件推送 | 中：ITAD 通知端点要 OAuth；本地提醒可轮询 overview | ✘（2.1 范围外，增加状态机）/体感✔/～ | **缓**（2.2 提议；避免拖累 2.1 主线） |
| P5 | 多区服/多店比价表 | SteamDB 全区价格、ITAD storelow | 低-中：与"不做多游戏横向比较"精神一致但单游戏多区服表格超 2.1 字段范围 | 精简✘/体感～/✘ | **去**（弯路嫌疑：超"现价/史低/价格变化"三字段；单区服=本地 country 足够） |
| P6 | ITAD 数据源 + 双渠道叠加（LLM 补充） | ITAD ToS 明文允许"部分使用+自有源扩充" | 高：Steam 模块已有成熟 HTTP 层 | ✔/✔（LLM 填补冷门游戏）/✔（ITAD 覆盖不到时的保底） | **留**（严格分立字段来源，LLM 不覆盖 ITAD 值） |

**弯路嫌疑清单**（与原方案目标不符或超出 2.1 范围，需复验后才能写入结论）：
1. P5 多区服比价（上表）。
2. 抓取 SteamDB 页面作数据源（无官方 API、无授权、结构易变）。
3. P4 降价提醒 OAuth 集成（2.1 范围外）。
4. 把价格分区做成全局独立页（违背 game-centric：价格属于游戏，不属于全局区）。
5. M6 Big Picture 化。

---

## 五、WPF 实现技巧线索（给 gui-lead 互证用，只列名称与取向，不给代码）

### 5.1 分层导航的实现抉择点（核心决策）
- **抉择 A：单 NavigationService + 页面参数化（GameId）** vs **嵌套 Frame/区域导航**。
  取向：参数化页面更贴近现有 PageNavigationService+PageTransitionOrchestrator（130ms 交换+30ms 进入过场可直接复用于 球体→游戏主页），且无需引入 Frame 嵌套的历史栈复杂度。参考 Prism 的"对象作用域分区"语义可用 GameId 参数化表达。
- **抉择 B：分区的承载控件**：TabControl（系统样式可控，与 SwdmCard 体系需重写模板）vs ContentControl 区域切换（更自由、更贴自绘体系）vs 横向横条+内容区（Big Picture 式）。
  取向：ContentControl + 分区按钮组——与现有自绘控件（SwdmCard/动画件 Overshoot/StaggeredEntrance）一致，动画可控。
- **抉择 C：返回路径**：游戏分区→球体的返回必须每页真实有效（用户纪律）；取向：分区页统一"回游戏主页"+"回球体"两级返回，且球体常驻快捷键。

### 5.2 图表呈现方向（价格曲线）
- **ScottPlot 5**（Avalon/Beta WPF 控件）：官方明示**不做 MVVM 数据绑定**——原始数组直访、调用者控制重绘时机（性能优先）；WPF 控件=offscreen Bitmap 渲染 + 输入重定向；已知 >3M 数据点 Resize 卡顿（Issue #2716，价格曲线远达不到该量级）。
- **LiveCharts 2 / LiveChartsCore**：原生 MVVM（官方样本用 CommunityToolkit.Mvvm + LineSeries + INotifyCollectionChanged 自动更新）、带动画、WPF 习惯写法。
- **手绘 Canvas/Polyline/Path**：价格历史点数小（几十~几百），自绘完全够——零外部依赖、与主题（Light/Dark/Accent）和自绘 Chrome 体系一致。
- **取向**：自绘 Path 优先（精简、主题一致、无依赖）；如需交互缩放/悬停读数再加 LiveCharts2；ScottPlot 专为大数据交互，本场景**偏重**（弯路嫌疑：为小数据引重库）。

### 5.3 其他可迁移结构线索
- PCL2 仓库 `Pages/PageDownload/Comp/` 式"页面 + 页面内组件"目录拆分 ≈ SWDM `Ui/Pages`+`Ui/Controls` 现状——无需结构改造，新增 `GameHubPage` + 分区组件即可。
- Playnite 三视图并存（Details/Grid/List）→ SWDM 球体只有一种选择器形态即可（精简），勿引入多视图切换。
- ITAD API 的批量特质（gids-200/country）→ UI 侧需要"币种/区服"偏好项进入 SettingsPage（全局），价格分区按所选 country 请求。

### 5.4 明确不给的东西
按任务约束，本节仅提供**名称与取向**；具体 XAML/C# 实现一概不写，由 gui-lead 落地。

---

## 六、待重标定 / 待复验清单

### 待复验（检索未命中，夜间网络，不得据此下"不存在"结论）
1. Playnite Fullscreen GameDetails 分区构成（手册超时；仅证 GameDetails.xaml 存在）。
2. GOG Galaxy 游戏详情页分区清单（检索纯噪声）。
3. Steam 桌面库游戏详情页分区清单（同上；BPM 仅有概述）。
4. ITAD 网站游戏页视觉布局（折线图形态、颜色编码细节）。
5. SteamDB 价格历史页图表具体形态（仅"全区价格历史"摘要级）。
6. ITAD Steam shop id 数值（OpenAPI 截断段未覆盖）。
7. `GET /games/history/v2` 端点完整 schema（context7 摘要提及，全文截断）。
8. PCL2 深度页面/过场细节 → 等 B 摘要 `digest_2026-10-08_B_content_benchmarks.md`（尚未生成）。
9. ITAD lookup 端点匿名可用性（OpenAPI security 列含空 `{}`，未实测）。

### 待重标定（参数类，移植到 SWDM 必须实测）
1. ITAD 限流 1000/5min → SWDM 的缓存 TTL 与请求节流（先问"能否更长缓存"再实测：价格数据分钟级变化对 mod 用户敏感度低）。
2. 单批 200 gid 上限 → 批量预取策略（库内游戏数量级）。
3. LLM 渠道置信度模型（自评分 vs 二次确认）与刷新频率。
4. 球体→游戏主页过场时长是否沿用 130ms/30ms（PCL2 参数来自 1.x 栈，用户纪律要求新栈实测）。

---

## 七、与 SWDM 2.1 既定方案的对照结论

| 既定方案条目 | 本次发现 | 采信判定 |
|---|---|---|
| 球体主页=入口，选中进游戏 | Steam 库单击直达 + Playnite 选中即显 为该交互提供样本背书 | 采信，且建议"贴面聚焦=预览、确认=进入"，不再加预览页 |
| 工坊/新闻/价格=游戏下级分区 | Prism per-instance 分区 = 最同构样本 | 采信；分区挂 GameId 参数化页面，不上全局导航 |
| 下载/库/设置=全局 | Epic 侧栏/Big Picture 顶栏同构 | 采信；沿用现有页面集合 |
| 不做多游戏横向比较 | P5 多区服比价样本超范围 | 采信"不做"；单区服（本地 country）足够 |
| ITAD 渠道一 | API 全文实证可行（key/限流/ToS） | 采信；ToS 四约束写入设计契约 |
| LLM 渠道二 | ToS 明文允许自有源扩充 | 采信；LLM 字段与 ITAD 字段分立，来源徽章可见 |
| 字段来源诚实标注 | ITAD `timestamp/flag/shop` 结构化 + 竞品徽章式标记 | 采信；落地为 source/fetchedAt/confidence 三元组 |

**一句话总结**：game-centric IA 的最佳同构样本是 **Prism Launcher 的"对象作用域分区"**（分区挂在游戏上而非全局导航）+ **Steam 库的"选定即达"路径**；价格分区的最小完备字段集已由 ITAD OpenAPI 实证（deal: shop/price/regular/cut/flag(H/N/S)/timestamp），Deku Deals 的"原价划线+现价+折扣%+史低徽章"四件套可直接迁移；WPF 侧图表建议**自绘 Path 优先**、分区导航建议 **ContentControl 区域切换 + GameId 参数化页面**，全部不与现有架构（PageNavigationService/Sphere/自绘控件体系）冲突。
