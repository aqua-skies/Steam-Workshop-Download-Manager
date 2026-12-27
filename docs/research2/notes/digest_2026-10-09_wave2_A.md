# 竞品研究域 · Wave-2 复验轮 · subagent W2-A（工坊下载类）
> 日期：2026-10-09 10:20–10:55(+08:00) · 研究员：W2-A（上级 research-lead，代号 648978bc）
> 工作区：`C:\Users\Lenovo\Desktop\程序设计\steam mod program`
> 复验对象：`docs/research2/notes/digest_2026-10-08_A_download_competitors.md`（夜间轮）中标「待复验」的工坊下载类结论
> 网络状态声明：白天网络恢复。**工具层关键发现：`web_fetch` 工具不走系统代理（127.0.0.1:7897），对 github.com / api.github.com / workshopfetch.com 白天仍 30s 超时；改用 `pwsh Invoke-RestMethod`（原生走系统代理）后 GitHub API / raw 文件全部秒取成功。** 夜间「GitHub 直抓全超时」实为工具层限制而非网络中断。本轮全部结论有白天一手证据。

---

## 〇、工具层发现（供 lead 排期与后续研究轮复用）

| 方法 | 结果 |
|---|---|
| `web_fetch`（github.com/api.github.com/workshopfetch.com） | ❌ 白天仍全部 30s 超时（工具不支持系统代理） |
| `web_search`（bing 默认） | ⚠️ 质量差，返回 DeepSeek 等不相关结果 |
| `advanced_search`（engine=bing，timeRange=year） | ✅ 可用（自动降级 exa 执行 timeRange） |
| `advanced_search`（engine=exa） | ✅ 可用，且能返回目标站正文片段（workshopfetch FAQ 命中） |
| `pwsh Invoke-RestMethod`（api.github.com / raw.githubusercontent.com） | ✅ 全部成功，含仓库元数据/README/源码/主干树/issues |
| `curl.exe`（设 `$env:HTTPS_PROXY=http://127.0.0.1:7897`，workshopfetch.com） | ✅ 200 OK（Server: Vercel；首页 93130 字节；`-v` 可见 CONNECT 隧道正常） |
| `platform_search(github)` | 夜间已可用，本轮未再需要 |

**结论**：本机环境研究类抓取的推荐路径 = `pwsh Invoke-RestMethod`（GitHub/Steam API）+ `curl.exe` 带代理（普通网站）+ `advanced_search(engine=exa)`（正文检索）。

---

## 一、复验项 1：workshopfetch.com FAQ 细节 —— ✅ 复验通过（白天取得一手证据）

**取证人/时间**：curl.exe 代理直抓 + exa 正文检索，2026-10-09 ~10:45–10:50(+08:00)。首页 `https://workshopfetch.com/` HTTP 200（Server: Vercel；Content-Length: 93130；Age: 46738=CDN 缓存）；`/faq` HTTP 200 全文取得；另有 `/how-to-use`、`/about`、`/terms-of-service`、`/blog/steamcmd-workshop`、`/blog/steam-workshop-without-owning-game`、`/games`、`/blog`。

### 1.1 混合范式（夜间结论的核验对象）—— 维持，置信度 中→高

FAQ 原文（逐条对照）：

| FAQ 问题 | 答案原文要点 | 核验结论 |
|---|---|---|
| Does every mod get a download button? | "No. You only see the button when Steam returns a valid public link for that exact item. If it does not, the result can prepare a SteamCMD command when Steam provides the App ID." | 混合范式成立 |
| Can I download without SteamCMD? | "Only when Steam returns a valid public file URL for that item. If no public URL is returned, WorkshopFetch **does not invent** a browser download link." | 直链=仅 Steam 返回的公开 CDN 链接；不伪造 |
| Why am I seeing a SteamCMD command instead? | "Steam did not return a public direct link… WorkshopFetch prepares the matching command for you to **run on your own PC**. **The site never runs it or asks for your Steam login.**" | item 专用 steamcmd 命令给用户自跑 ✅ |
| Is WorkshopFetch trustworthy? | "WorkshopFetch **does not ask for Steam credentials, run SteamCMD, or proxy, store, unpack, and redistribute Workshop files**. It only shows limited Steam metadata, an approved Steam CDN URL when returned, or local SteamCMD guidance." | **无账号池、无中转、不代跑** —— 夜间「不代下、不出借账号池」判定 ✅ 证实 |
| Do I need another account or subscription? | "No. You can check one public Workshop item without creating a WorkshopFetch account or paying… SteamCMD access can still depend on Steam, the game, and your own Steam account." | 免账号免订阅 ✅ |
| Can I download without owning the game? | "**There is no universal answer.** Steam, the game, the item, and your account determine access. WorkshopFetch can show Steam's public response, but **it cannot bypass ownership or sign-in requirements**." | 限制诚实标注 —— 与 bypass_ownership 三层设防结论互证 ✅ |
| Can I paste a collection link? | "**Not as one download.** Open the mod, map, or other item you want from the collection, then paste that item's own Workshop link or Published File ID." | **修正夜间口径：FAQ「涉及 collections」≠ 支持集合下载——明确不支持集合批量下载，只能逐item** |
| Does this site host/scan/guarantee files? | "No… does not proxy, cache, store, unpack, scan, or redistribute Workshop files… does not guarantee third-party file safety." | 无文件接触，纯元数据+指引 ✅ |
| Why not working or disabled? | "The item may be unavailable, the ID may be wrong, Steam may be slow… A missing download button is **not something WorkshopFetch can bypass**." | 故障原因枚举诚实，明确不绕限制 ✅ |
| Are all items free? | "generally available without a separate item price, but Steam and game-specific terms can allow exceptions" | 分成/付费可能性预留 ✅ |

`/how-to-use` 工作流（原文）：①复制单个 item 链接或数字 ID → ②粘贴并 "Check download options" → ③结果页显示 Steam 返回的 title / file name / size / tags / last update time → ④有直链（approved CDN host）显下载按钮，否则生成该 item 专用 SteamCMD 命令 → ⑤本地装 SteamCMD（引 Valve 官方指南），先 `login anonymous`，粘贴生成的 `workshop_download_item` 命令；"If Steam rejects access, log in with **your own** Steam account that owns the game; **never enter credentials on this website**"。

技术栈（头部证据）：Vercel 托管（Server: Vercel）、CDN 缓存（Age 头）、静态 SSR 页面。内容站（/blog、/games 目录页）做 SEO，商业模式=免费工具+内容导流。

### 1.2 与夜间结论对照

- **维持**：混合范式（直链→直链；无直链→item 专用 steamcmd 命令用户自跑）；不代下、无账号池、无中转；合规新范式定位。
- **修正**：夜间「FAQ 涉及 collections/SteamCMD」暗示集合支持 → 实际 FAQ 明确**不支持集合下载**（逐 item）；夜间「限制说明待复验」→ 已取得完整限制口径（所有权/登录不可绕、单 item、无安全保证、missing button 不可绕）。
- **推翻**：无。
- **置信度升级**：中 → **高**（FAQ/how-to-use/ToS/about 四页正文级证据 + 一致互证）。

---

## 二、复验项 2：三仓库活跃度 + README 功能口径 + 源码级机制粗读

> 取证：`pwsh Invoke-RestMethod` 调 GitHub API（repos 元数据 / releases / issues / git trees）+ raw.githubusercontent.com 源码直取，2026-10-09 10:20–10:50(+08:00)。GitHub API 时间戳为 UTC，下文保留 UTC 原值并标注 +08 换算。

### 2.1 Hikkywannafly/steam-workshop-download —— ✅ 复验通过（含机制修正）

**活跃度（API 元数据）**：
- ⭐ 63（夜间 54 → 白天 63，约 12 小时内 +9，**仍在涨星**）；forks 3；open issues 14
- archived = **False**（未归档）
- created 2026-01-16；**pushed 2026-06-04T02:38:31Z**（最后提交 2026-06-04，其后无代码提交，但 issues 持续到 2026-10-02）
- 语言：TypeScript（实际 = Tauri(Rust) + React 混合栈）

**Release**：唯一 release **v1.0.0**，published 2026-01-21T07:00:49Z（非预发布；name/body 均空）。README 下载链接即指向 v1.0.0。

**README 功能口径**："Download Steam Workshop items directly **without owning the game**. Supports Wallpaper Engine and many other games."；Tauri + React 构建，uses **DepotDownloaderMod**；要求 .NET 9.0 Runtime；用法=复制工坊 item URL → 粘贴 → 自动识别游戏（可手动搜索）→ 选目录 → Download。Ko-fi 捐赠（nekozzuki）。

**源码级机制（src-tauri 树 + downloader.rs + download.rs 精读）**：
- **下载引擎 = 内嵌 .NET sidecar**：`src-tauri/assets/DepotDownloaderMod.exe`（+ DepotDownloaderMod.dll/.deps.json/runtimeconfig.json、**SteamKit2.dll**、protobuf-net.dll/ZstdSharp.dll/System.IO.Hashing.dll/QRCoder.dll）随应用打包。→ **修正夜间「steamcmd？CDN 解析？」的未读项：既非 steamcmd 也非 CDN 解析，是 DepotDownloader（SteamKit2 派生）改造版进程。**
- Rust 层包装：`spawn_download()` 以 tokio::process::Command 调起 sidecar，参数固定为
  `DepotDownloaderMod.exe -app <appid> -pubfile <pubfileid> -verify-all -username <account> -password <password> -dir <path>\<pubfileid>`
  `creation_flags(0x08000000)`=CREATE_NO_WINDOW；stdout/stderr piped + tokio 异步逐行流式读取；进度正则 `(\d+\.?\d*)\s*MB\s*/\s*(\d+\.?\d*)\s*MB` 解析后 emit Tauri 事件 `download-log`/`download-progress`。
- **成功判定仅看退出码**（`status.success()`）——**弱于 SCA 三元判定（Success 行+bytes>0+磁盘非空）**。
- .NET 9 运行时检查：`dotnet --list-runtimes` 含 `Microsoft.NETCore.App 9.`；清理用 `taskkill /F /IM DepotDownloaderMod.exe`。
- **支持账号登录**（AccountSelector UI + -username/-password 参数）：默认可匿名，受限内容让用户填自己的账号。→ 「无需拥有游戏」卖点的实质 = **DepotDownloader 匿名 -pubfile 仅对非受限 App 成立**（与 1.x bypass_ownership 实测一致）。
- 前端：React 19 + Tailwind + zustand + react-query + react-router；页面 DownloaderPage/NetworkPage/SettingsPage/AboutPage；UI 组件 AccountSelector/ConsoleOutput/DotnetModal/GameSelector/PathSelector/WorkshopPreview。
- **主干当前编译失败**：仓库根 `build_error.txt` 为已提交的构建报错——rustc **error E0716**（commands/system.rs:81 临时值悬垂借用）+ downloader.rs:77 未用导入告警。即 2026-06-04 最后推送的 main **无法编译**；用户可用产物= 2026-01-21 的 v1.0.0 二进制（对应 issue #2 "Build error" 2026-03-07、#14 "No .Net" 2026-10-02）。

**issues 活跃度（14 open，2026-01-30→2026-10-02 连续）**：#14 No .Net(10-02) / #13 Connection timeout(09-08) / #12 "Account have License, but **depot key denied**"(08-24) / #10 "unable to locate manifest id"(06-12) / #9 some wallpapers doesn't work(05-12) / #8 "**successful download-but downloads end up empty**"(05-10，0 字节假成功) / #4 i cant select directory(03-26) / #1 #2 #3 #5 #6 #7 …。→ 项目**在用且持续有人报障**；失败模式集中在 ① 所有权/depot key 墙 ② 0 字节假成功 ③ .NET 依赖摩擦 —— 三类均与 SWDM 既有研究（三层设防/成功三元判定）精确对应。

**与夜间对照**：维持「活跃、无需拥有游戏卖点、Wallpaper Engine 专项起家」；**修正**：机制已读（DepotDownloader sidecar，非 steamcmd）；星数 54→63；补：main 编译失败、v1.0.0 后无新 release、issues 暴露的失败模式。confidence：中→**高**（源码级）。

### 2.2 serbinskis/steam-workshop-downloader —— ✅ 复验通过

**活跃度（API 元数据）**：
- ⭐ 0；forks 0；open issues 0；archived = **False**
- created **2026-02-06T13:33:26Z**；pushed **2026-02-06T13:46:14Z**（创建后 13 分钟）→ **所有提交均在创建当天，其后零活跃**（单日个人项目，未删除但休眠）
- **release/tags：无**（releases API 404）
- 语言：TypeScript（Node.js 后端 + jQuery/Bootstrap 前端）

**README 功能口径**："paste a workshop URL and get a downloadable link along with preview info such as title, size, and last update date"；卖点：No login、Paste-and-Download、Item Preview、Fast & Lightweight。README 有复制粘贴模板错误（"set up the **UNO game** locally"——未校对的残文）。

**源码级机制（src/index.ts + helpers/steam.ts + transporter.ts + config.ts 精读）**：
- 自托管 express 服务（HTTP:84 / HTTPS:8447 自带证书），端点：`/info/<id>`（元数据预览）、`/prepare/<id>`（预下载）、`/download/<id>`（取文件流）。
- **混合策略（与 workshopfetch 同构的判定逻辑）**：`GetPublishedFileDetails` 匿名查 item → **若 `file_url` 字段存在（公开直链）→ 直接流式回传 Steam CDN 文件**；若无 → **服务端跑 steamcmd 匿名下载**（`steamcmd.exe +login anonymous +workshop_download_item <consumer_app_id> <publishedfileid> +quit`，steamcmd 自动下载自 `steamcdn-a.akamaihd.net/client/installer/steamcmd.zip`——与 SWDM 结论 #5 同一 URL）。
- steamcmd 下完后 **zip 压缩（archiver level 9）→ 上传到 litterbox.catbox.moe（72h 临时文件托管，multipart 流式上传，uploadZipArchive）**，DB（SQLite）按 `<steamId>_<time_updated>` 缓存 litterbox URL；用户从 litterbox 链接下载。
- 限流/约束：**单并发**（config.BUSY 全局标志，忙时 503）；MAX_FILE_SIZE 1GB；node-schedule 每周一 06:00 `process.exit()`（外部拉起式定时重启）；护栏：result≠1→404、缺 consumer_app_id→`error_unlisted`、**consumer_app_id ≠ creator_app_id → `error_not_downloadable`**（「跨 App 的 item 不可下」判据，可直接迁移）；do_zip/do_cleanup 选项；每 item 跑完清 steamapps/workshop 目录。
- **这是 2018–2026 倒闭史中的「旧代下+中转」范式**（服务端代下 + 第三方临时盘外链），与 steamworkshop.download/io 同类；2026 年新实例但零星标零活跃。

**与夜间对照**：维持「2026-02-06 新建、贴 URL 得下载链+预览信息」；**修正/补齐**：机制已读（file_url 直链 + steamcmd 匿名代下 + litterbox 中转）；活跃度判定 = **创建单日零后续**（夜间未下活跃结论，现补齐为「休眠型个人项目」）。confidence：中→**高**（源码级）。

### 2.3 SyNdicateFoundation/SteamDownloaderAPI + IzomSoftware/SteamDownloaderAPI —— ✅ 复验通过（含对夜间口径的修正）

**SyNdicateFoundation 上游**：
- ⭐ 2；archived = **True（已归档，上游已死）** ← 夜间未知
- created 2024-05-10；pushed **2025-11-13T12:46:48Z**（归档前最后提交）
- 语言 Go 1.22（gin + goquery）
- Release：**v1.0.2，published 2025-07-04T22:42:08Z**（有 .goreleaser.yml + GitHub Actions go-build.yml，工程化完整）

**README 功能口径 + 机制（README "How It Works" + 树结构）**：Go 反向代理 steamcommunity.com；`SteamProxyHandler` 转发请求 → `ModifyResponse` 拦截响应 → goquery 解析 HTML，在所有 "Subscribe" 按钮旁注入 Download / Download Collection `<a>` → API 端点 `GET /api/workshop/:app_id/:workshop_id`（单 item）与 `GET /api/collection/:app_id/:collection_id`（集合）；处理器调 steamcmd 包装执行 `workshop_download_item`；页面内所有 URL（href/src/srcset）重写为相对路径走代理。启动参数：`-listenhost`(0.0.0.0) / `-listenport`(8080) / `-steamcmdpath` / **`-installsteamcmd`（启动时自动装 steamcmd）** / `-debug` / `-steamuser` / `-steampassword`（默认 anonymous，"Required for downloading certain content"）。
- **关键修正（对夜间）**：夜间表述「指向 steamcmd 直链下载 items+collections」易读成「给用户 steamcmd 命令自跑」——**实际是：注入按钮触发的是代理服务器后端的 steamcmd，文件下载到服务器本机**（README：「download the workshop files to **your server**」）。即这是**自托管服务端代下**形态（与 workshopfetch 的「给命令让用户自跑」是两类范式），且主要面向服务器管理员（GMod 服 4000 为例）。

**IzomSoftware 分叉**：
- ⭐ 0；archived = False；created **2026-02-05T18:51:36Z**；pushed **2026-02-05T20:57:52Z**
- commit 史（main，全部 4 条）：`e3e4ffa4 Add files via upload`(19:11) → `235f7c2d Delete LICENSE`(19:13) → `7241d3c8 Create LICENSE`(19:14) → `b594ead7 **Sync up the name**`(20:57)
- 文件树与 SyNdicate 几乎一致（缺 `.github/workflows/` 与 `.goreleaser.yml`，即 CI 配置丢失）；**无 release**（API 404）
- → **判定：2026-02-05 一次性「改名重上传」快照，非活跃开发分叉**（"Sync up the name" = 最后一条 commit 就是改名）。夜间「另有 IzomSoftware 同名分叉」描述维持，但其性质已明确。

**与夜间对照**：维持「Go 反向代理、注入下载按钮、支持 items+collections」**功能描述** ✅；**修正**：① 上游 SyNdicate 已 archived（2025-11-13 后归档，最后 release v1.0.2@2025-07-04）——夜间把它当活跃竞品列为 gap，现修正为「上游已死」；② 下载发生在服务端（steamcmd 跑在代理服务器上），非用户侧 steamcmd 直链；③ IzomSoftware = 单日改名重上传，非持续开发。confidence：中→**高**（README 全文 + 树 + commit 史）。

---

## 三、复验项 3：Valve 工坊浏览页重写（beta）后续报道 —— ✅ 复验通过（含实质更新）

**取证**：advanced_search（engine=bing→自动 exa 执行，timeRange=year），2026-10-09 ~10:41(+08:00)。命中（含正文片段）：

1. **Steam Community 官方（steamcommunity.com/workshop）**："Steam Workshop browsing update **available for all** — The latest update to Steam Workshop has just **wrapped up the beta test period and is now deployed for everyone**. Thank you… over the past **seven-week beta period**!"
2. **PC Gamer（2026-05-27，Lincoln Carpenter）**："Steam Workshop now looks like it was designed in this decade"
3. **PC Gamer（2026-04-07，Andy Chalk）**："Browsing the Steam Workshop's 50 million mods just got better thanks to a redesign that loads faster and works better on mobile and Steam Deck"
4. **GamesRadar（2026-04-08）**："Valve admits it's 'time to make some bigger improvements' to Steam's mod system, drops massive Steam Workshop update with '**completely rewritten**' pages"
5. **Steam News（store.steampowered.com/news/app/593110/view/704394876188360836，2026-05-27）**："Steam Workshop Update: Browsing UI"
6. 补充报道：newgamenetwork（2026-04-08，含 05-12 更新）、consolepcgaming（2026-04-08，wider layout/smarter filters/Steam Deck+Big Picture）、insider-gaming（2026-04-08）

**实质更新（对夜间结论 5 的修正）**：夜间写「浏览页完全重写（**beta**）……beta 版面最终形态待跟踪」。**现确认：七周 beta 已于 2026-05-27 前后结束，重写已全量部署给所有用户**。即：
- steam_tag_filter_research 实测的 2026 React SSR 新版结构（`window.SSR.loaderData`→`declaredTags`）**不是即将到来的 beta，而是 2026-05-27 起的生产现行结构**——SWDM 的 browse/标签/详情解析路径**必须以新版为主目标**；「新旧两套兼容」仍合理（快照期内遗留+边缘页面），但新版为默认。
- 重写要点（多源一致）：加宽布局、更快的加载、更智能的筛选、移动端与 Steam Deck/Big Picture 适配、页面"completely rewritten"。
- 未发现 2025–2026 针对 Workshop 下载器/API 的新封禁政策报道（与夜间一致：Valve 侧变化在浏览体验与 mod 兼容性，不在下载封锁）。

---

## 四、复验结论对照总表（对 digest_2026-10-08_A）

| # | 夜间结论（2026-10-08 22:40） | 本轮判定 | 证据（+访问时间 2026-10-09） |
|---|---|---|---|
| 1 | workshopfetch.com 混合范式（直链→直链；否则 item 专用 steamcmd 命令自跑；不代下不出借账号池），置信度中 | ✅ **维持**，置信度→高 | [FAQ](https://workshopfetch.com/faq)、[how-to-use](https://workshopfetch.com/how-to-use)、[ToS](https://workshopfetch.com/terms-of-service)（curl+exa，~10:45-10:50） |
| 1b | FAQ「涉及 collections/SteamCMD」细节待复验 | ⚠️ **修正**：collections 明确**不支持**（逐 item）；limits 全口径已取得（不可绕所有权/登录、单 item、无安全保证） | 同上 FAQ 全文 |
| 2 | SteamDownloaderAPI「指向 steamcmd 直链下载 items+collections」 | ⚠️ **修正**：注入按钮触发**服务端** steamcmd，文件落到代理服务器（自托管代下形态，非用户侧直链）；上游 **SyNdicate 已 archived**；IzomSoftware=2026-02-05 单日改名重上传快照 | [SyNdicate README](https://github.com/SyNdicateFoundation/SteamDownloaderAPI)、API repos/releases/commits（10:20-10:50） |
| 3 | Hikkywannafly 54★，「无需拥有游戏」，机制未读 | ✅ 维持卖点；**修正机制**=DepotDownloader 改造版 .NET sidecar（非 steamcmd/CDN 解析）；星数 54→63；补：main 编译失败、v1.0.0@2026-01-21 后无新 release、issues 集中在 depot key 墙/0 字节假成功/.NET 摩擦 | [仓库](https://github.com/Hikkywannafly/steam-workshop-download)、[downloader.rs](https://raw.githubusercontent.com/Hikkywannafly/steam-workshop-download/main/src-tauri/src/services/downloader.rs)、issues API（10:25-10:50） |
| 4 | serbinskis 2026-02-06 新建，贴 URL 得下载链+预览，机制未读 | ✅ 维持；机制已读 = file_url 直链 + steamcmd 匿名服务端代下 + **litterbox(catbox) 72h 中转**；活跃度=创建单日零后续（休眠型个人项目） | [仓库](https://github.com/serbinskis/steam-workshop-downloader)、[src/helpers/steam.ts](https://raw.githubusercontent.com/serbinskis/steam-workshop-downloader/master/src/helpers/steam.ts)、transporter.ts/index.ts（10:30-10:45） |
| 5 | Valve 侧变化=浏览页重写（**beta**）+mod 兼容性，非下载封锁 | ✅ 维持「非下载封锁」；**修正**：beta 已于 2026-05-27 全量部署（七周 beta 结束，"available for all"），新版为生产现行结构 | [steamcommunity.com/workshop](https://steamcommunity.com/workshop)、[PC Gamer 05-27](https://www.pcgamer.com/software/platforms/steam-workshop-now-looks-like-it-was-made-in-this-decade/)、[GamesRadar 04-08](https://www.gamesradar.com/games/valve-admits-its-time-to-make-some-bigger-improvements-to-steams-mod-system-drops-massive-steam-workshop-update-with-completely-rewritten-pages/)（exa ~10:41） |
| 6 | 夜间 GitHub 直抓全超时（工具层事实） | ⚠️ **修正归因**：`web_fetch` 工具不走系统代理所致，非网络中断；白天用 pwsh/curl 完全可用 | 本轮 〇 节 |

**推翻（❌）项**：无（夜间因谨慎未下任何「死/不存在」结论，本轮亦无从推翻）。

---

## 五、对 SWDM 2.1 的可迁移建议更新（对照夜间 A1–A15）

> 三原则标尺不变：精简 / 用户体感 / 基本功能。本域发现仍**不要求新增 2.1 大模块**；以下为对夜间建议的增量修正。

1. **A14「不做清单」维持且证据加强**：浏览器注入按钮形态（SteamDownloaderAPI）上游已死、分叉无活跃；serbinskis 的服务端代下+litterbox 中转=旧代下范式的 2026 复刻（零星标）；workshopfetch 的「纯指引」模式=合规但对桌面应用无直接可迁移性。**SWDM 继续不碰注入/代下/中转。**
2. **Hikkywannafly 是 DepotDownloader 路线的同栈竞品实证**：63★ 且涨星、v1.0.0 二进制在用、issues 持续——说明「SteamKit2/DepotDownloader 匿名 -pubfile + 可选自己账号」路线在 2026 有真实需求与活跃竞品。SWDM 若走 csharp_steam_workshop §2 的 IDM 体感路线（CDNClientPool chunk 并发），**与该竞品同引擎但差异化在 GUI/库管理/新闻聚合**——定位结论与夜间发现 4 一致（体验+内容而非「免账号」本身）。
3. **可复用的失败模式清单（issues 实证）**：depot key denied（#12）、0 字节假成功（#8）、manifest id 找不到（#10）、.NET 运行时摩擦（#14）→ 强化夜间 **A1（成功三元判定）+ A4（失败原因枚举+登录引导）** 的优先级；Hikky 仅用退出码判定=前车之鉴（#8 的直接原因）。
4. **serbinskis 的 `consumer_app_id ≠ creator_app_id → 不可下载`护栏**可作为 SWDM 下载前校验规则之一（纯数据层，零 UI）。
5. **浏览页解析路径**：新版为生产现行（2026-05-27 全量），steam_tag_filter_research 的新版正则/SSR 适配应作为 2.1 的**主解析路径**，旧版兼容降为回退。
6. **workshopfetch 的诚实标注话术**（"cannot bypass ownership or sign-in requirements"、missing button 不可绕）与 SWDM 的诚实标注风格（R-toast、来源标注）同向，可作为受限 item 文案参考（非功能移植）。

---

## 六、仍待复验（ transferred）

| 项 | 说明 | 归属 |
|---|---|---|
| P1/P2/P5 参数在 C# HttpClient 栈的真机复标定 | 夜间参数类清单，本组未触碰（W2-C 参数实测域） | W2-C |
| Hikkywannafly 的 GUIDE.md / CLAUDE.md | 两次 raw 直取均瞬时连接错误（非阻塞：README+源码已覆盖功能口径与机制）；若 lead 需要"面向用户的完整指引文案"再补取 | W2-A 备查 |
| DepotDownloaderMod 相对上游 DepotDownloader 的「Mod」改了什么 | 本轮仅证其为 .NET sidecar（参数级证据 `-app/-pubfile/-verify-all/-username/-password`）；二进制 diff 未做（走逆向，非本域范围） | 不排期（需求驱动） |

---

## 七、来源清单（均在 2026-10-09 10:20–10:50 +08:00 访问）

- workshopfetch.com：`https://workshopfetch.com/`（200, Vercel）、`/faq`（200 全文）、`/how-to-use`、`/about`、`/terms-of-service`、`/blog/steamcmd-workshop`、`/blog/steam-workshop-without-owning-game`、`/games`、`/blog`（curl 代理 + exa 正文）
- GitHub API（pwsh Invoke-RestMethod）：`repos/Hikkywannafly/steam-workshop-download`、`repos/serbinskis/steam-workshop-downloader`、`repos/SyNdicateFoundation/SteamDownloaderAPI`、`repos/IzomSoftware/SteamDownloaderAPI`（含 releases/issues/git-trees/commits）
- raw 直取：Hikky README/build_error.txt/src-tauri/src/services/downloader.rs/src-tauri/src/commands/download.rs/package.json/tauri.conf.json；serbinskis README/src/helpers/steam.ts/transporter.ts/index.ts/config.ts/package.json；SyNdicate README/go.mod
- 检索：advanced_search(bing→exa, year) "Steam Workshop browse page rewrite beta Valve 2026" 与 "workshopfetch.com Steam Workshop downloader FAQ steamcmd command"

*唯一写入文件：`docs/research2/notes/digest_2026-10-09_wave2_A.md`；未修改任何产品代码（src/ tests/ swdm2/）、未执行 git 操作。*
