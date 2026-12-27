# PCL2 源码实现原理研究 · S1（资讯生态 + 更新检查）· 2026-10-09

> 执行者：竞品研究域 subagent S1 · 上级：research-lead
> 源码基：`C:\Users\Lenovo\Desktop\程序设计\PCL2_ref`（**只读克隆，未做任何修改**）；主代码目录 `Plain Craft Launcher 2\`；本快照版本号 VersionCode=408（正式版）/410（快照版）（ModBase.vb:12,14）；Clone 为**开源分支**（VersionBranchMain="OpenSpace"，见 FormMain.xaml.vb:431 弹窗声明），更新与联网通知等模块为**桩方法**（ModSecret.vb）——这是本轮最重要的前提发现（见三、更新检查）。
> 方法：read/grep/findstr 直接对本地克隆做源码级精读（无网络依赖）；二手结论逐条对照 digest_2026-10-08_B_content_benchmarks.md F5-F7；参数类结论一律标"待重标定"。
> 纪律声明：PCL2_ref 全目录只读未改、无 git 操作、swdm2/ 下未写任何文件；仅写本 part 文件。

---

## 一、二手结论逐条复核表（F5/F6/F7）

判定标尺：**符合** = 事实+细节均正确；**部分符合** = 结论方向正确但存在源码级偏差或遗漏；**不符** = 结论错误。差异一律保留记录，不删除原结论。

### F5：PCL2 龙腾猫跃版无独立资讯页 —— 【符合】

| 二手结论 | 源码复核 | 证据 |
|---|---|---|
| Pages/ 无 News 命名页面 | Pages/ 目录仅有 8 个页面域：PageDownload、PageInstance、PageLaunch、PageLink、PageOther、PageSetup、PageSelect(L/R)、PageSpeed(L/R)，无任何 News/资讯命名 | `Pages/` 目录枚举（dir /b） |
| 资讯 = 主页远程 Custom.xaml 生态 | 主页右栏 PageLaunchRight = 远程 XAML 主页；PageLaunchLeft 为版本选择/登录/启动列（821 行全读，无任何新闻逻辑） | PageLaunchRight.xaml.vb 全文；PageLaunchLeft.xaml.vb 全文 |

**差异记录**：无。结论采信。

### F6：主页机制 = 远程 Custom.xaml XAML 生态 —— 【部分符合】

| 二手结论 | 源码复核 | 证据 |
|---|---|---|
| 作者自建 mcnews.meloong.com | ✅ 存在，为 `UiCustomPreset=2` 预设 | PageLaunchRight.xaml.vb:65 |
| ~16 社区源 URL 表在 PageLaunchRight.xaml.vb | **部分符合（计数偏差）**：源码预设共 20 个（UiCustomPreset 0–19）：预设 0/1 为内联 XAML（"你知道吗"/"回声洞"）；其余 18 个为 URL 型（预设 2–19）。URL 型 = 1 作者源（mcnews）+ 17 社区分发源。二手"~16"的计数与源码不符（源码 18 个 URL） | PageLaunchRight.xaml.vb:44-117 |
| 本地兜底 `Paths.Base & "PCL\Custom.xaml"` | ✅ 路径正确（UiCustomType=1 分支读取）。**但二手遗漏两点**：①`Resources/Custom.xaml`（345 行教学模板）随包作为内嵌资源，设置页"生成教学文件"按钮 `ExtractResources(Paths.Base & "PCL\Custom.xaml", "Custom")` 落盘；②拖入 .xaml 文件可作为主页安装（FormMain.xaml.vb:1037-1051：复制到 PCL\Custom.xaml + 置 UiCustomType=1 + ForceRefresh） | PageLaunchRight.xaml.vb:38；PageSetupUI.xaml.vb:287-292；FormMain.xaml.vb:1035-1052；Resources/Custom.xaml 全文 |
| 呈现 = 拉到 XAML 文本后动态编译加载 | ✅ 核心机制正确：`GetObjectFromXML(Content)` → `Markup.XamlReader.Load`。**安全面细节二手未覆盖**（对 M7 判定至关重要，见下） | PageLaunchRight.xaml.vb:240；ModBase.vb:1106-1138 |

**差异记录（保留）**：
1. 计数差异：二手"~16 社区源" vs 源码 18 个 URL 预设（17 社区 + 1 作者源）。可能因 digest 基于 main 分支快照（2026-10-08 经 GitHub raw 拉取）与本地克隆的预设增减不同所致；口径以本地源码为准。
2. 二手漏"本地兜底"的另一形态：Resources/Custom.xaml 内嵌教学模板 + 拖入安装入口。
3. 二手"XamlReader 语义，Markup.XamlParseException 有兜底分支"正确但严重低估了安全设计：GetObjectFromXML 在 Load 前用 XamlXmlReader 预扫，做**类型黑名单**（WebBrowser、Frame、MediaElement、ObjectDataProvider、XamlReader、Window、XmlDataProvider、SettingService）+ **成员黑名单**（Code、FactoryMethod、Static）检查，违例抛 UnauthorizedAccessException（"基于安全考虑，不允许使用 X 类型"）；PageLaunchRight 剥除远程内容全部 xmlns 声明后注入**固定命名空间集合**（presentation/sys/x/local:PCL/core:MeloongCore/corewpf:MeloongCore.Wpf），并兼容旧版 EventType/EventData 写法改写为 local:CustomEventService.EventType（ModBase.vb:1107-1115）。主页 Measure/Arrange 阶段的 XamlParseException 也由 DispatcherUnhandledException 兜底并清空页面（PageLaunchRight.xaml.vb:266-271）。

### F7：主页更新机制 —— 【部分符合（主体符合，三处偏差/遗漏）】

| 二手结论 | 源码复核 | 证据 |
|---|---|---|
| 版本探测 `.xaml.ini` | ✅ 但**不完整**：`Address.Contains(".xaml")` → `Address.Replace(".xaml", ".xaml.ini")`；**否则**剥离 query → 补 `/` → 追加 `version`（保留 ?query）。二手只写了前一分支 | PageLaunchRight.xaml.vb:152-159 |
| GET 版本字符串与 CacheSavedPageVersion 对比；一致→用缓存 | ✅ 精确语义：`Version = NetRequestByClientRetry(VersionAddress)`；版本非空且等于缓存版本 → `Return`（跳过全文下载）；**版本探测抛异常或版本为空均不阻断**（Warn 后继续下载全文） | PageLaunchRight.xaml.vb:161-174 |
| 缓存 = Cache\Custom.xaml + 双键 CacheSavedPageUrl/CacheSavedPageVersion | ✅ 精确语义：缓存**命中**条件 = `Url = CacheSavedPageUrl` **且**缓存文件存在（两键并非都参与命中判定——Version 只用于"跳过下载"）；命中时显示缓存并后台更新；ClearCache 清三样（LoadedContentHash + 两键） | PageLaunchRight.xaml.vb:121-135, 207-213 |
| LoaderTask "下载主页" ReloadTimeout = 10min | ✅ 字面值正确（10*60*1000 ms）。**语义补正**：ReloadTimeout 是"输入相同时使用原有结果的超时"（注释原文），判定在 ShouldStart：输入不同或强制重启→必重跑；状态 Loading/Finished 且距 LastFinishedTime 未超时→跳过。**潜在绕过**：OnlineLoader 的输入是 (Address, ShouldRefresh) 元组，(Url,False)≠上次(Url,True) 时输入比较先于超时比较，可绕过 10min 门 | ModLoader.vb:287-289, 312-334；PageLaunchRight.xaml.vb:143 |
| GetStableHashCode 内容哈希对比才刷 UI | ✅ 但有两道门：①下载完成后 `LoadedContentHash <> FileContent.GetStableHashCode() AndAlso ShouldRefresh` 才 Refresh()——**后台缓存更新路径（ShouldRefresh=False）不触发刷新**；②LoadContent 内部哈希相同直接 Return（相同内容不重绘） | PageLaunchRight.xaml.vb:182, 223-225 |
| IRefreshable 统一刷新协议 + ForceRefresh | ✅ 接口定义 `Controls\Behaviors\Interfaces.vb:6-7`（单方法）。ForceRefresh = ClearCache + 滚顶 + Refresh()/切回 Launch 页。**统一事件入口**：EventType.刷新主页→FrmLaunchRight.ForceRefresh()；EventType.刷新页面→当前右页 IRefreshable.Refresh()，页面不支持刷新时红字提示"当前页面不支持刷新操作！" | PageLaunchRight.xaml.vb:192-202；ModEvent.vb:239-252 |
| 版本字符串 1000 字符上限 | ✅ `Version.Length > 1000` 抛异常（防版本端点返回网页 HTML） | PageLaunchRight.xaml.vb:164 |
| 失败弹窗"加载主页失败/重试/取消" | **部分符合（重要偏差）**：弹窗 + 重试**仅在 ModeDebug 或 UiCustomType=1（本地文件模式）**出现；常规联网主页的加载失败只是 Toast（LogBehavior.Toast），网络层下载失败同样是 Toast。二手"失败弹窗"高估了用户可见的重试交互面 | PageLaunchRight.xaml.vb:184, 254-262 |

**差异记录（保留）**：
1. 失败交互分层被二手抹平：联网失败/联网主页解析失败=Toast（不打断）；本地主页/调试模式=弹窗可重试。
2. 二手漏：**缓存命中先显缓存再后台刷新**（126 行：Content=缓存内容 load 之 + `OnlineLoader.Start((Url, False))` 后台更新）——这是 D10"离线缓存回落"的 PCL2 原型，且**清空页面（LoadContent(Nothing)）只发生在缓存不可用路径**（131 行）。
3. 二手漏：慢加载防护——实例化耗时 >3000ms 给用户 Toast"主页加载过于缓慢，请向主页作者反馈"（PageLaunchRight.xaml.vb:244）。
4. 二手漏网络层参数：NetRequestByClientRetry 三档超时 10s/30s/4s + 重试间 sleep 500ms + 429 sleep 10s + 403/404 立即抛出不重试 + "前两次耗时 >5.5s 才进行第三次快速重试"（ModNet.vb:44-87）。

---

## 二、新闻/资讯生态实现机制（文件/类/方法级 + 数据流）

### 2.1 类与方法地图

| 位置 | 类/方法 | 职责 |
|---|---|---|
| Pages/PageLaunch/PageLaunchRight.xaml.vb | `PageLaunchRight`（实现 IRefreshable, IDispatcherUnhandledException） | 远程主页容器与全部生命周期 |
| 同上 :20-31 | `Refresh()` + `RefreshLock`（Loaded 事件触发，SyncLock 串行化） | 主页刷新入口（后台线程） |
| 同上 :32-139 | `RefreshReal()` | 来源分发（本地/联网/预设 20 档） |
| 同上 :143-186 | `OnlineLoader As LoaderTask(Of (Address,ShouldRefresh), Integer)`（名"下载主页"）+ `OnlineLoaderSub` | 联网拉取：版本探测→跳过/下载→写缓存→哈希变化才刷 |
| 同上 :192-213 | `ForceRefresh()`（=IRefreshable.Refresh）/ `ClearCache()` | 强制刷新（清缓存三件套） |
| 同上 :219-250 | `LoadContent()`（UI 线程 + LoadContentLock） | XAML 预处理 + 实例化（哈希门） |
| 同上 :254-271 | `OnLoadContentFailed` / `DispatcherUnhandledException` | 解析失败两路兜底（弹窗仅本地/调试） |
| Modules/Base/ModBase.vb:1106-1138 | `GetObjectFromXML(Str)` | 安全预扫（类型/成员黑名单）+ Markup.XamlReader.Load |
| Modules/Base/ModLoader.vb:263-369 | `LoaderTask(Of TIn,TOut)` / `ShouldStart` / `ReloadTimeout` | 加载器框架（输入比较+结果复用超时+线程中断语义） |
| Modules/Base/ModNet.vb:10-88 | `NetRequestByClient` / `NetRequestByClientRetry` | HTTP 层（三档超时梯度、JSON 完整性检查、重试策略） |
| Controls/Behaviors/Interfaces.vb:6-7 | `Interface IRefreshable` | 单方法统一刷新协议 |
| Modules/ModEvent.vb:147-334 | `CustomEventService` / EventType 枚举（打开网页/刷新主页/刷新页面/检查更新…） | 自定义事件协议（远程 XAML 里的按钮声明式驱动） |
| Modules/ModEvent.vb:416-427 | `EventSafetyConfirm` | 高危事件（下载文件等）用户确认门，可"继续且今后不再要求确认"（HintCustomCommand 键） |
| Resources/Custom.xaml | 内嵌教学模板（345 行） | Custom XAML 能力清单文档 + 落盘默认主页 |
| FormMain.xaml.vb:1035-1052 | 拖入 .xaml 安装主页 | 复制到 PCL\Custom.xaml + UiCustomType=1 + ForceRefresh |

### 2.2 完整数据流（远程主页）

```
触发：页面 Loaded（Refresh:20）/ ForceRefresh（:192）/ 拖入 xaml（FormMain:1048）
  │
  ├─ RefreshReal() :34 读取 UiCustomType（1=本地文件 / 2=用户自填 URL / 3=预设 0–19）
  │    预设分支给出硬编码 URL 表（:44–117：mcnews.meloong.com 等 18 个 URL）
  │
  ├─ 有 Url 时（:120）：
  │    if Url == CacheSavedPageUrl 且 缓存文件存在：      ← 缓存命中
  │        Content = 读 PathTemp\Cache\Custom.xaml        ← 立即显示缓存
  │        OnlineLoader.Start((Url, False))               ← 后台静默更新（不刷 UI）
  │    else：                                             ← 缓存不可用
  │        Hint("正在加载主页……") + LoadContent(Nothing) 清空页面
  │        Settings.Set("CacheSavedPageVersion", "")
  │        OnlineLoader.Start((Url, True))                ← 全新下载（完成后会刷新）
  │
  ├─ OnlineLoaderSub()（LoaderTask 工作线程，ReloadTimeout=10min 结果复用）:
  │    1. ArgumentReplace（Html 编码替换自定义变量）
  │    2. 版本探测：.xaml → .xaml.ini；否则 +"/version"（保留 query）
  │    3. NetRequestByClientRetry(VersionAddress)（≤1000 字符校验 :164）
  │       版本==CacheSavedPageVersion → Return（跳过下载）:166-169
  │       版本探测异常 → Warn 并继续下载（不阻断）:171-174
  │    4. NetRequestByClientRetry(Address) 拉全文
  │    5. 写 Settings(CacheSavedPageUrl/CacheSavedPageVersion) + 文件 Cache\Custom.xaml
  │    6. LoadedContentHash <> GetStableHashCode(全文) 且 ShouldRefresh → Refresh() :182
  │
  └─ LoadContent(Content)（UI 线程，LoadContentLock）:219
       1. 哈希门：与 LoadedContentHash 相同 → Return（防重复重绘）:223-225
       2. ArgumentReplace（XML 转义）
       3. 剥除全部 xmlns 声明（Do While Contains("xmlns")）:235-237
       4. 包裹 StackPanel 根 + 注入固定命名空间（presentation/sys/x/local:PCL/core:MeloongCore/corewpf）
       5. GetObjectFromXML：XamlXmlReader 预扫黑名单（8 类型 + 3 成员）→ Markup.XamlReader.Load
       6. PanCustom.Children.Add(结果) ；>3000ms 给慢加载 Toast
       异常：OnLoadContentFailed（本地/调试=弹窗重试/取消；否则 Toast）
       Measure/Arrange 阶段异常：DispatcherUnhandledException 兜底 → 清空 + 提示
```

### 2.3 刷新触发面（按键有效性相关）

- 自定义事件 `EventType="刷新主页"`：远程 XAML 内按钮（如预设 0/1 的 MyIconButton）声明式触发 → FrmLaunchRight.ForceRefresh()（ModEvent.vb:239-244），Arg 非空时不弹"已刷新"提示。
- `EventType="刷新页面"`：当前右页若实现 IRefreshable → Refresh()；否则红字"当前页面不支持刷新操作！"（ModEvent.vb:246-252）。
- 页面 Loaded 事件（PageLaunchRight:20）+ 页面切换回 Launch。
- 拖入 .xaml（FormMain:1048）。

### 2.4 远程 XAML 的能力边界（Resources/Custom.xaml 文档实证）

远程主页可声明：MyCard/MyHint/MyImage（Source/FallbackSource 双源回退链 + EnableCache 7 天本地图片缓存）/MyButton/MyTextButton/MyListItem/MyIconTextButton/MyIconButton + EventType 事件（打开网页/弹出窗口/启动游戏/打开文件/复制文本/内存优化/下载文件 etc.）+ `{variable:...}` 替换标记 + `{DynamicResource ColorBrushN}` 主题色绑定 + pack://application 内置图片。命名空间只能使用默认声明的 4 个（Custom.xaml:338-343 明示"除此之外，不能声明其他命名空间"）。联网主页指南（Custom.xaml:264-271）指引作者添加版本号检查以省流量，并可"通过检查 Referer 和 User Agent 来确定对方的 PCL 版本"（GitHub discussion #2528）。

---

## 三、更新检查实现机制

### 3.1 首要事实：克隆为开源分支，启动器自更新逻辑被整体桩化

- `Modules/ModSecret.vb`（202 行）"更新"区（:145-165）全部为空方法/桩：
  - `UpdateCheckByButton()` → 仅 `Hint("该版本中不包含更新功能……")`（:147-149）
  - `UpdateRestart(TriggerRestartAndByEnd As Boolean)`、`UpdateReplace(ProcessId, OldFileName, NewFileName, TriggerRestart)` 空体（:152-155）——签名即设计意图：下载新 exe → 进程替换 → 重启。
  - `DownloadLatestPCL`（:161-163）：确保 PathTemp/Latest.exe 为最新正式版，供整合包打包；注释提示自实现者换路径以免与官方冲突。
- `ServerLoader As New LoaderTask(Of Integer, Integer)("PCL 配置更新", …日志…)` ReloadTimeout=1 小时（:175-176）——**联网配置/更新通知的加载器壳**，Body 桩化。
- 开源版声明（FormMain.xaml.vb:431-433，VersionBranchMain="OpenSource" 时弹窗）："该版本中无法使用以下特性：CurseForge API 调用（需自填 Key 到 ModSecret.vb 开头）/ 正版登录（需自填 Client ID）/ **更新与联网通知：避免滥用隐患** / 主题切换（赞助纪念功能）/ 百宝箱"。
- **结论（对二手体系的增量）**：digest_B F5-F7 未涉及更新检查；本轮源码级结论是——**PCL2 启动器自更新的实质实现（服务器端、版本协议、下载替换）不在公开源码中，只能从保留的脚手架与消费侧推断**。SWDM 的更新路线应对照既有 wpf_stack.md 的 Velopack 选型，PCL2 仅供接口设计参考。

### 3.2 公开源码中可见的更新检查组件

| 位置 | 组件 | 机制 |
|---|---|---|
| Pages/PageSetup/PageSetupSystem.xaml:124-130 | `ComboSystemUpdate`（SettingService.Key=SystemSystemUpdate） | 启动器更新**四档**：①有新版本时自动下载 ②有新版本时显示提示 ③仅有重大漏洞更新时显示提示 ④关闭更新提示；选第 4 档（:92-101 )弹 MyMsgBox 警告"即使严重问题也无法获取更新……极度不推荐"并可回退 |
| PageSetupSystem.xaml:131-136 | `ComboSystemActivity`（SystemSystemActivity） | 启动器公告三档：显示所有/仅重要通知/关闭（选第 3 档同样弹警告，:82-91） |
| PageSetupSystem.xaml:153 + .vb:102-104 | BtnSystemUpdate"检查更新" | → UpdateCheckByButton()（当前开源版=桩提示）。另外入口：PageOtherAbout:31（关于页）、PageOtherLeft:136、ModEvent EventType.检查更新→UpdateCheckByButton()（:330-331） |
| PageSetupSystem.xaml.vb:109-120 | `IsLauncherNewest() As Boolean?` | **版本判定的实质逻辑**：读 `PathTemp\Cache\Notice.cfg`（服务端公告缓存，"｜"分隔），字段数<3 → Nothing；按 BuildType 取索引（Release→索引 2，非 Release→索引 1），`字段值 <= VersionCode` → True（最新）。VersionCode=408/410（ModBase.vb:12/14） |
| PclLogger.vb:29-42 | 错误处理行为门 | AlertThenFeedback/AlertThenCrash 分支：非最新版时隐藏"反馈"按钮，改为"将 PCL 更新至最新版或许可以解决这个问题" |
| PageOtherLeft.xaml.vb:134-137 | 反馈门 | 非最新版 → 禁止提交反馈（"更新后再确认问题存在"），确定按钮 → UpdateCheckByButton() |
| ModCrash.vb:1118-1119 | 崩溃分析建议 | 崩溃分析结果附带"你正在使用老版本 PCL"建议（IsLauncherNewest 为 False 时） |
| FormMain.xaml.vb:411-427 | 启动时序 | EULA 同意后：JavaInit → DlClientListMojangLoader.Start(1) → RunCountSub → **ServerLoader.Start()**（BelowNormal 优先级）→ 清理自动更新残留文件 `Paths.Base & "PCL\Plain Craft Launcher 2.exe"`（:422-427，自更新文件落点证据）→ Telemetry("启动") → 开源版声明 |

**注意**：Notice.cfg 的下载者（写入 Cache\Notice.cfg 的代码）即被桩化的 ServerLoader 实现——公开源码不可见其版本轮询频率；ReloadTimeout=1 小时是加载器层的结果复用超时（**待重标定**：这是"配置/公告更新"节流，严格说不能等同于"新版本检测间隔"）。

### 3.3 游戏版本更新提醒（内容更新检查，源码完整，可作 D3/D11 对照）

- 数据源：`DlClientListMojangLoader`（version_manifest.json 官方源；LoaderTask **未设 ReloadTimeout**，默认 -1=不复用结果）与 BMCLAPI 镜像源（ModDownload.vb:232, 277）。
- 提醒逻辑（ModDownload.vb:252-267）：解析 `latest.snapshot`/`latest.release` → 与注册表持久化键 `ToolUpdateReleaseLast`/`ToolUpdateSnapshotLast`（默认关，Settings.vb:126-128，Source=Registry）不同且未提示过 → `McDownloadClientUpdateHint(Version, Json)`。
- 弹窗（ModMinecraft.vb:2385-2416）：MyMsgBox"新版本：X / 更新时间或更新于 Xh"（>1 天显示绝对时间），按钮 [确定][下载][更新日志]——**"更新日志"按钮仅在发布 >3 小时才出现**（防打扰的人因设计）；[下载] → 跳转下载安装页并预选版本。
- 资源（mod）更新检查缓存键（LocalResourceFile.vb:192,247）：`{启用名}-{LastWriteTime}-{文件长度}-C/M` 的 GetStableHashCode——"名称+修改时间+大小"三元组哈希作为新鲜度判据。

### 3.4 更新检查数据流（推断的完整路径——含桩化部分标注 ★）

```
启动 → FormMain 初始化线程（EULA 后）→ ServerLoader.Start() ★桩体
     ★ 推断（公开源码不可见）：请求服务端 → 得到 Notice.cfg（"｜"分隔，含正式/快照版本号字段）
     → 写 PathTemp\Cache\Notice.cfg
消费侧（公开源码可见）：
  IsLauncherNewest() 读 Notice.cfg → 字段(n) <= VersionCode(408/410)?
  ├─ 是 → 日志/错误处理门开放反馈入口
  └─ 否 → 反馈被拒 + 错误弹窗建议更新 + 关于/其他页"检查更新"入口
手动：检查更新按钮（4 处入口）→ UpdateCheckByButton() ★桩 → 实际版应有：版本比较→下载→UpdateReplace→UpdateRestart
清理：启动时删除旧自动更新 exe（PCL\Plain Craft Launcher 2.exe）
游戏版本更新（完整实现）：DlClientListMojangLoader → latest 字段 vs Registry Last 键 → MyMsgBox 三按钮（>3h 才有更新日志按钮）→ 可跳下载页
```

---

## 四、可迁移建议（映射 SWDM 2.1 C# WPF/.NET 8 栈）

| # | 建议 | PCL2 源码依据 | SWDM 落点（不照抄） |
|---|---|---|---|
| T1 | **版本轮询协议**：GET 轻量版本端点（字符串）→ 相等跳过全文下载 → 不等才拉全文 → 内容哈希变化才刷 UI。两道内容哈希门（下载完成门 + 实例化门） | PageLaunchRight:166-182, 223-225 | 新闻列表用 ETag/Last-Modified（HTTP 缓存语义，PCL2 未用，是复验机会）+ 版本端点；哈希用 System.IO.Hashing.XxHash64。TTL 兜底必须有（见 T2） |
| T2 | **双键缓存 + 先显后更**：缓存命中（URL 键 + 文件存在）→ 立即显示缓存 → 后台静默更新；清空页面仅发生在缓存不可用路径 | PageLaunchRight:121-135 | 新闻列表持久化 + 启动先显缓存；**P8 TTL 兜底理由成立**：版本字符串相等即 Return（:166-169），若源长期不换版本号则缓存仅 ForceRefresh 可破 → SWDM 加 TTL 强制过期 |
| T3 | **统一刷新协议**：单方法 IRefreshable 接口；页面不支持刷新时给明确提示而非死按键 | Interfaces.vb:6-7；ModEvent.vb:246-252 | C# `interface IRefreshable { void Refresh(); }` + RelayCommand；刷新按钮在所有页面有作用或禁用（贴合用户按键有效性纪律） |
| T4 | **失败降级分层**：网络失败=Toast 保留旧缓存（不打断）；数据解析失败=提示；仅本地自定义内容给重试弹窗 | PageLaunchRight:184, 254-262 | 新闻请求失败静默回退缓存（D10），解析失败才用户可见 |
| T5 | **通知强度四档 + 关闭需警告**：自动下载/提示/仅重大/关闭，选关闭二次确认 | PageSetupSystem.xaml:124-130 + .vb:92-101 | D11 建议从三档升四档并抄"关闭需警告确认"人因设计；可选"更新日志按钮延迟出现"（>3h）模式 |
| T6 | **防滥用桩化教训**：PCL2 把更新与联网通知整体桩化进开源版（"避免滥用隐患"），VersionCode 常量 + 双分支编译 | ModSecret.vb；FormMain:431-433 | SWDM 开源/发布版本拆分时同此分层；敏感端点（如价格 LLM）走配置注入而非硬编码 |
| T7 | **慢加载用户提示**：实例化 >3000ms 给 Toast 向内容作者反馈 | PageLaunchRight:244 | 新闻页列表渲染慢时同类提示（阈值待重标定） |
| T8 | **版本字符串防御**：1000 字符上限防版本端点返回网页 HTML | PageLaunchRight:164 | 版本/指纹端点同样限长 + JSON 完整性检查（NetRequestByClient:23-30 的 RequireJson 思路） |

**参数清单（一律待重标定）**：主页 ReloadTimeout 10min；版本字符串上限 1000 字符；慢加载阈值 3000ms；NetRequestByClientRetry 超时梯度 10s/30s/4s、重试 sleep 500ms、429 sleep 10s、二阶段门 5.5s；ServerLoader ReloadTimeout 1 小时；MyImage 图片缓存 7 天；游戏更新提示"更新日志"按钮 >3h、绝对时间 >1d；IsLauncherNewest 的 Notice.cfg 字段数 <3 判 Nothing。

---

## 五、对 research.md D/M 矩阵的更正建议

| 条目 | 现状 | 更正建议 | 源码证据 |
|---|---|---|---|
| **D3**（版本轮询+内容哈希） | 留（参数 P1/P8 重标定） | **留，补两细节**：①版本端点失败不得阻断主流程（PCL2 Warn 后直接拉全文，健壮性证据）；②内容哈希实际有两道门——下载完成门（且需联动 ShouldRefresh 标志，后台静默更新不刷新）+ UI 实例化门。另补：PCL2 无 HTTP 缓存语义（无 ETag/304），SWDM 用 HTTP 条件请求是**超越项**而非照抄 | PageLaunchRight:171-174, 182, 223-225 |
| **D7**（刷新频率可配置） | 留（单设置项） | **留，但诚实标注**：PCL2 主页刷新**没有用户可见设置项**——10min 是 LoaderTask 结果复用超时（工程常量），用户面只有手动刷新按钮/页面重进。D7"默认保守值+单设置项"是 SWDM **新增设计**（优于 PCL2），不应继续挂靠"PCL2 F7"为既有功能依据；参数照经验复验纪律重标定 | PageLaunchRight:143（唯一的 ReloadTimeout，无设置项）；ModLoader.vb:287-289 语义 |
| **D10**（离线缓存回落+TTL 兜底） | 留 | **留，证据升级**：先显缓存再后台静默更新是 PCL2 显式设计（缓存命中分支），清空页面仅缓存不可用时。TTL 兜底的**必要性得到新证据**：版本字符串相等 → 直接 Return 不下载（:166-169）——若源端长期不更新版本号，缓存理论上永不过期（仅 ForceRefresh 可破），P8 风险形态确认 | PageLaunchRight:121-135, 166-169 |
| **D11**（三档通知强度） | 评估纳入（仅"有更新"级） | **建议升档为四档+确认门**：PCL2 启动器更新设置本身就是四档（自动下载/提示/仅重大漏洞/关闭）且选"关闭"需二次确认警告（人因防误关）；"更新日志"按钮 >3h 才出现亦是防打扰设计，可映射到新闻"有新更新"提示的档位设计 | PageSetupSystem.xaml:124-130；PageSetupSystem.xaml.vb:92-101；ModMinecraft.vb:2401 |
| **D12**（IRefreshable 统一刷新入口） | 留 | **留，补一条**：接口定义在 Controls\Behaviors\Interfaces.vb:6-7（单方法）；不支持刷新的页面给红字提示"当前页面不支持刷新操作！"——即刷新协议必须包含"页面不支持时的可见反馈"，直接对应用户按键有效性纪律（按键在每个页面必须有作用或明确提示） | ModEvent.vb:246-252；Interfaces.vb:6-7 |
| **M7**（自定义主页嵌网页，已判"去"） | 去（安全面） | **维持"去"，证据从"安全面"细化为三条源码实证**：①PCL2 **自己把 WebBrowser 列入远程 XAML 黑名单**（ModBase.vb:1120）——作者主动禁止主页嵌网页控件，M7 判"去"得到 PCL2 源码佐证；②远程 XAML 执行=**黑名单式防护而非真沙箱**：剥除 xmlns 后注入固定命名空间，local:PCL / core:MeloongCore 全部控件可被远程内容实例化；高危事件另需用户确认门（EventSafetyConfirm）。SWDM 若需"远程内容生态"：走**数据驱动**（JSON/RSS → DataTemplate），动态 UI 仅限**白名单控件集** | ModBase.vb:1116-1138；PageLaunchRight:235-240；ModEvent.vb:416-427；Resources/Custom.xaml:338-343 |

---

## 附：本轮新增的、digest_B 未覆盖的源码结论

1. **开源分支前提**：本地克隆为 VersionBranchMain="OpenSource" 分支，更新与联网通知整体桩化（"避免滥用隐患"）；凡涉及 PCL2 更新检查的后续结论必须标注"开源脚手架级，非运行实现"。
2. Notice.cfg 协议（"｜"分隔，索引 1=快照版、2=正式版版本号）与 VersionCode 常量比较——这是公开源码中唯一可见的"版本判定"实质逻辑。
3. 游戏版本更新提醒（ToolUpdateRelease/ToolUpdateSnapshot + Registry Last 键 + 三按钮弹窗 + >3h 更新日志门）为 D3/D11 提供了完整实现的对照样本。
4. 远程 XAML 能力边界与安全设计全套（黑名单/命名空间锁定/事件确认门/Measure 异常兜底）——M7 的最终证据链。
5. 拖入 .xaml 装主页入口（FormMain:1035-1052）。
