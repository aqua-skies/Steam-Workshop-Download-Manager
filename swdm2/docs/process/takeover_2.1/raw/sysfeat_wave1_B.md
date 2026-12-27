# SWDM 2.1 接手盘点报告 · sysfeat-B（系统小功能域：服务层+Boot/AppHost）

回收时间：2026-10-08 23:2x · 工作区 swdm2，基线 2.0.2（origin/main=925d0d9）。本轮纯只读：零产品代码/测试/commit 改动，未跑测试（夜间 FlaUI 挂死风险），唯一写盘=构建检查输出 swdm2/build_check.txt（非产品代码）。

---

## 一、文件清单与职责

| # | 文件 | 类/类型 | 实现接口 | 职责 | 构造依赖 | DI 注册/生命周期 | 行数 |
|---|------|---------|---------|------|---------|----------------|------|
| 1 | Boot/AppHost.cs | `static AppHost` | — | 装配根+全局访问点（Session/Shell/Connectivity/Navigation/HttpFactory 静态 getter） | — | **无容器**；App 级手工装配，静态字段持有，全进程单例 | 150 |
| 2 | Configuration/SwdmConfiguration.cs | `static SwdmConfiguration` | — | 加载 appsettings.json+可选运行时叠加；选项节绑定 | ConfigurationBuilder | **未注册**；AppHost.Start 仅调 LoadConfiguration()（#65）；ConfigureSwdmOptions **零生产调用** | 40 |
| 3 | Updates/IUpdateManager.cs | `interface IUpdateManager`+`record UpdateInfo` | — | 升级管理抽象（Check/Download/Apply+IsVelopackInstalled） | — | — | 34 |
| 4 | Updates/UpdateService.cs | `UpdateService` | INotifyPropertyChanged | 升级状态机（9 态：Idle/Checking/UpToDate/Available/Downloading/ReadyToApply/Applied/Error/OverwriteInstall） | IUpdateManager | **未在 AppHost 注册**；SettingsPageVM 构造（#285-286）；事实单例（仅 1 个 SettingsPageVM） | 182 |
| 5 | Updates/VelopackUpdateManager.cs | `VelopackUpdateManager` | IUpdateManager | Velopack 生产实现（feed file:///http 双通道；3 段版本 Trim） | string feed, IVelopackLocator? | SettingsPageVM.CreateDefaultUpdateManager 构造（#237-262） | 68 |
| 6 | Updates/NullUpdateManager.cs | `NullUpdateManager` | IUpdateManager | 覆盖安装降级桩（IsVelopackInstalled=false） | — | 上者 catch 兜底（#258-261） | 22 |
| 7 | Logging/SwdmLogging.cs | `static SwdmLogging` | — | Serilog→脱敏→按天滚动文件管道 | IPathService | **零生产调用**（全树仅定义处，见 §五） | 39 |
| 8 | Logging/RedactingTextFormatter.cs | `RedactingTextFormatter` | ITextFormatter | 两层脱敏（属性名黑名单+文本正则） | ITextFormatter, IRedactionPolicy | 仅 SwdmLogging.CreateLogger 内装配（#26-27）→同上不可达 | 85 |
| 9 | Session/WpfSteamGuardPrompter.cs | `WpfSteamGuardPrompter` | ISteamGuardPrompter(Steam.Cdn) | Steam Guard 收码（TCS+Dispatcher 模态窗） | — | AppHost#100 构造，#102 传入 Session；Start 内局部→被 SteamKitSessionManager 持有 | 46 |
| 10 | Games/DefaultGameService.cs | `DefaultGameService`+`record BoundGame` | INotifyPropertyChanged | 绑定默认游戏：JSON 节读写+Changed 事件即时通知 | — | **未注册**；MainShell#116 唯一构造+#117 Load；手工共享单例（Browse/Sphere/Settings 三 VM 共用，MainShell#175 注释自述"单例共享"） | 105 |
| 11 | Library/ILibraryScanner.cs | `interface ILibraryScanner` | — | 库扫描契约 | — | — | 13 |
| 12 | Library/LocalLibraryScanner.cs | `LocalLibraryScanner` | ILibraryScanner | 目录轻扫：content 根→AppId 数字目录→itemId 数字目录→ModLibraryEntry | IPathService, IEnumerable<int>? knownAppIds | MainShell#147 构造（knownAppIds 未传=null） | 78 |
| 13 | Community/CommunityCommentParser.cs | `static CommunityCommentParser`+`record WorkshopComment` | — | 社区详情页评论/描述/总数解析（1.x 直译） | — | ModDetailVM 使用 | 169 |
| 14 | Community/CommunityCommentSource.cs | `CommunityCommentSource`+`ICommentSource` | ICommentSource(本文件内) | 评论拉取：URL+Result 错误映射+可达门 | IHttpClientFactory, IConnectivityState?, IThrottler?, ICircuitBreaker? | AppHost#114 构造——**三个可选依赖全未传**（§三·装配断链） | 95 |
| 15 | Connectivity/ConnectivityStateService.cs | `ConnectivityStateService`+`IConnectivityController` | IConnectivityState, IConnectivityController, IDisposable | 端点探测+代理切换（重建工厂+重探+事件） | SteamOptions, IHttpClientFactory?, TimeSpan?, endpointOverrides? | AppHost#76→静态字段 _connectivity；App 级单例（经 AppHost.Connectivity 暴露） | 128 |
| 16 | ViewModels/SettingsPageViewModel.cs | `SettingsPageViewModel` | ViewModelBase | 设置页：代理/主题/默认游戏搜索/保存/升级三命令 | paths, connectivity, themeService, steamOptions?, downloadOptions?, updateManager?, releasesFeedUrl?, storeSearch?, defaultGame? | MainShell#204 构造；内自建 UpdateService（#285） | 431 |
| 17 | ViewModels/LibraryPageViewModel.cs | `LibraryPageViewModel`+LibraryRow/LibraryGroup | ViewModelBase | 库页：扫描加载/分组/更新检查/入队询问 | ILibraryScanner, IPathService, IWorkshopUpdateSource?, IDownloadQueue? | MainShell#147 构造 | 328 |
| 18 | ViewModels/ConnectivityBarViewModel.cs | `ConnectivityBarViewModel`+EndpointChipViewModel | ViewModelBase, IDisposable | 状态栏：三端点芯片+代理标签+失败引导 | IConnectivityState, IConnectivityController | MainShell#102 构造（双接口同一实例注入） | 179 |

目录覆盖核对：Games/ 仅 DefaultGameService.cs 一文件（与子域定义一致）；域内其余目录均无遗漏文件。

---

## 二、AppHost DI 装配审计

### 2.1 头号结论：**AppHost 无 DI 容器**
AppHost.cs#26-31 类注释原文："手工组装下载链（**无 DI 容器依赖**；D5 正式 UI 切 Generic Host + CommunityToolkit.Mvvm 时重构）"。全文件**零 AddSingleton/AddTransient/Configure 调用**（grep 全树 ConfigureSwdmOptions 仅定义处 1 匹配=死代码）。所有"注册"= `Start()` 内 `new` + 静态字段/局部变量传递。生命周期语义=**全手工 App 级单例**，无 transient/scope 概念。

### 2.2 Start() 装配逐条（AppHost.cs#63-129）
| #行 | 构造/赋值 | 下游消费 |
|---|---|---|
| #65 | `SwdmConfiguration.LoadConfiguration()`（**无参=不含 ConfigFile 叠加**） | 配置根 |
| #66-67 | `GetSection("Steam"/"Download").Get<SteamOptions/DownloadOptions>()` | 强类型选项快照 |
| #69-70 | `PathService.Detect()`+`EnsureDirectories()` | **唯一 PathService 实例** |
| #72 | `new RegexRedactionPolicy()` | →SteamCmdRunner(#82) |
| #73-74 | `new SteamHttpClientFactory(steam)`→`_httpFactory` | 静态暴露（#59） |
| #76-77 | `new ConnectivityStateService(steam)`→`_connectivity`+`Task.Run` 首探 | 状态栏/评论可达门（可达门实际未注入，见 §三） |
| #78-79 | `new CircuitBreaker(...steam.CircuitThreshold, steam.CircuitCooldownMs)` | provider 链 |
| #80-81 | `new SteamCmdDeployer(paths, httpFactory, new SteamCmdProcessProbe(), breaker:)` | **PathService 传入 Steam 域装配点** |
| #82 | `new SteamCmdRunner(redaction)` | steamcmd 兜底 |
| #84 | `new DownloadEventBus(ProgressThrottleMs)` | 事件总线 |
| #86 | `new TokenBucketSpeedLimiter(MaxSpeedBytesPerSecond)` | 限速器 |
| #88-93 | SteamCmdProvider/SteamKitSessionManager(10s)/SteamKitCdnClient/SteamKitCdnProvider/**DownloadProviderRouter** | provider 路由 |
| #94-96 | DownloadQueue/DownloadScheduler(MaxConcurrentDownloads) | 队列+调度器 |
| #100-103 | `new WpfSteamGuardPrompter()`→`new SteamKitSessionManager(prompter, logOnOverride: test2Fa? TestGuardLogOnStub : null)` | 会话+收码 |
| #105-108 | _bus/_queue/_scheduler/_navigation=`new PageNavigationService()` | 静态暴露 |
| #112-118 | `new SteamWebApiClient(httpFactory)`/`CommunityPageSource`/`CommunityCommentSource`(仅 httpFactory)/`WorkshopUpdateChecker(apiClient)` | 详情链 |
| #120-121 | `new MainShellViewModel(paths, queue, provider, scheduler, bus, _connectivity, apiClient, communitySource, commentSource, updateSource)` | 壳 VM（再派生我域全部 VM） |
| #123-128 | SWDM2_TEST_2FA 环境门→桩登录 | FlaUI #23 |
| #101 | `Environment.GetEnvironmentVariable("SWDM2_TEST_2FA")` | 容忍门开关 |

StopAsync（#142-149）：scheduler→queue→bus→shell→connectivity 顺序异步 Dispose。

### 2.3 「同一 PathService 实例贯穿」核对 = **一致**
PathService 在 AppHost **注册 1 次**（#69 `var paths = PathService.Detect();`）：→SteamCmdDeployer（#80 装配处，本体在 Steam 域只核对接收路径）→MainShellViewModel（#120）→MainShell 再分发：LibraryPageViewModel+LocalLibraryScanner（#147）、SettingsPageViewModel（#204）、Browse downloadTaskFactory `paths.WorkshopContent(app)`（#128）。配置/日志/库扫描消费方**同实例**（SwdmLogging.CreateLogger(paths) 签名存在但从未被调）。证据链闭合，但机制是"构造函数共享的手工单例"，非容器生命周期——交接措辞"贯穿"准确，"DI 注册"不准确。

### 2.4 数据根与双目录设计
- 数据根 `%APPDATA%\SWDM`：Core/PathService.cs#16 `AppFolderName="SWDM"`+#69-70 `Installed→Path.Combine(ApplicationData, AppFolderName)`；ConfigFile=`Root/config.json`（#27）；SteamCmd/`steamapps/workshop/content`（#23,#49-51）。
- exe 侧 `%LOCALAPPDATA%\Swdm2\current`（Velopack 安装位）：AppHost 层**不显式出现**；体现为 App.xaml.cs#19 `VelopackApp.Build().Run()`（升级钩子消费）+ SettingsPageVM 的 artifacts 上溯（#242-252 从 AppContext.BaseDirectory 找 RELEASES）。**双目录=PathService（数据独立可迁移）×Velopack 定位器（程序位）两个正交机制**，AppHost 只装数据侧——与记忆"有意双目录设计"一致，非分叉。

### 2.5 启动流程
App.xaml.cs（只读浏览）：OnStartup=VelopackApp.Build().Run()#19→base#20→**AppHost.Start()#21**→new MainWindow+Show#22-23；StartupUri 已移除（#12 注释）。OnExit=await AppHost.StopAsync()#28。AppHost 5 个静态 getter（Session#44/Shell#47/Connectivity#52/Navigation#55/HttpFactory#59）未启动即抛 InvalidOperationException。

---

## 三、交接声明逐条核对表

| # | 声明 | 结论 | 证据链（文件#行号） |
|---|------|------|-----|
| 1 | DefaultGameService 即时响应（t64） | **一致** | DefaultGameService.cs#19-21 Current+PropertyChanged；Load#29/Bind#40 触发；订阅方 SphereHomePageViewModel（MainShell#176-197 传引用）；测试 DefaultGameTests#73-91「Bind 后 Title/Tiles/Icon 立即变化」验证。设置页侧=SelectGameCommand 手动 RaisePropertyChanged（SettingsPageVM#327-328）非订阅，命令式即时 |
| 2 | SettingsPageVM 更新检查+OneWay 只读（bdaa9c8 崩溃根因） | **一致** | git show bdaa9c8 逐字核实：commit「SettingsPage UpdateDownloadProgress 只读属性改 OneWay 绑定，修启动即崩（v2.0.0 release 实测 APPCRASH 根因）」，diff `Value="{Binding UpdateDownloadProgress, Mode=OneWay}"`（SettingsPage.xaml#142）；VM 侧 `UpdateDownloadProgress=>_updates?.DownloadProgress ?? 0`（#212）get-only 无 setter。检查流程=CheckUpdateCommand#301-306→UpdateService.CheckAsync#82-109→**RaiseUpdateMirrors 手动批量刷新#334-340**（注意：未订阅 UpdateService.PropertyChanged，命令期间无中间态，返回后才镜像——OneWay 目标达成，响应性为批量式） |
| 3 | UpdateService/Velopack/Null 链路 | **一致** | 状态机 9 态#17-28 单向转移；Check#82-109/Download#112-132（SyncProgress#153-157 同步回调避 post 假阴性）/Apply#135-150；Error 保留 Message#48-49,104-107「不吞异常」；覆盖安装=构造期前置降级#74-78；Velopack 集成=包装 UpdateManager#16/29，delta-full 由 Velopack 内管；NullUpdateManager#8-21 通道不可用抛 InvalidOperationException。用途：**测试可注入桩+覆盖安装降级**（两用成立） |
| 4 | LocalLibraryScanner | **一致**（一处断链） | 扫描根=`Path.GetDirectoryName(_paths.WorkshopContent(AppId(0)))`=…\steamcmd\steamapps\workshop\content（#28-29，即 %APPDATA%\SWDM 下）；数字目录=AppId#36→数字子目录=PublishedFileId#45→ModLibraryEntry#49-55（title=id 兜底#50，InstalledAtUtc#53，FileSize#54）；刷新=RefreshCommand#122→LoadAsync#220-249 手动触发（无文件监视/无下载完成事件联动——模板注释 D6.1 待真实库管理）。**断链**：`ItemLastUpdatedUtc` 扫描器从不产出（仅 InstalledAtUtc），VM 侧 `r.ItemLastUpdatedUtc ?? r.InstalledAtUtc`（LibraryPageVM#147）恒走兜底——t59"安装时记录值优先"声明当前空转（D6.1 富化 TODO）。knownAppIds 过滤#38 AppHost 未用 |
| 5 | ConnectivityStateService+BarVM | **一致** | Reachability（Direct/ViaProxy/Blocked/Unreachable/Unknown）+EndpointKind（Api/Store/Community）；初始全 Unknown#53-59；RefreshAsync#72-89（SemaphoreSlim+同值快照不重触发#79-83）；SwitchProxyModeAsync#91-111 校验 Custom 必填#93-94→改 options→**重建工厂**#102→重探#109→双事件；VM 订阅 Changed+ProxyModeChanged#73-78，线程池回调 Dispatcher marshal#87-92；失败引导=GuidanceText/Visibility#105-120 |
| 6 | SwdmLogging+RedactingTextFormatter | **部分一致**（管道未装配） | CreateLogger#21-38：脱敏+按天滚动+shared+UTF8 无 BOM；RedactingTextFormatter 两层防线（属性名黑名单#21-26/49-52+RegexRedactionPolicy 文本层#66，异常边界#71）；RegexRedactionPolicy 在 AppHost#72 实例化并给 SteamCmdRunner#82（steamcmd 日志链生效）。**但 SwdmLogging.CreateLogger 全树零生产调用**（logscan2.txt：src 全树仅 1 处=定义）→Serilog 文件日志管道在 App 启动链未挂载，RedactingTextFormatter 生产不可达，仅测试覆盖（RedactingTextFormatterTests 4 测） |
| 7 | WpfSteamGuardPrompter | **一致** | TCS(RunContinuationsAsynchronously)#19→Dispatcher.InvokeAsync 弹 SteamGuardDialog 模态#27-37（Owner=MainWindow#33，Closed→TrySetResult#35）→后台 await 唤醒#44；AppHost#100-103 装配+SWDM2_TEST_2FA 桩门#101；取消=null→AuthRequired 不重试（注释#13）；FlaUI 特性测 SteamGuardDialogFeatureTests 1 测（SWDM2_TEST_2FA 桩首次拒→真弹窗链路） |
| 8 | CommunitySource+Parser 复用/URL/输出 | **不符（装配断链）** | 走 `IHttpClientFactory`（SteamHttpClientFactory，指纹头 Accept-Language 承重）#59-63；URL 模式=`https://steamcommunity.com/sharedfiles/filedetails/?id={id}&l=schinese`#54；输出=Result<IReadOnlyList<WorkshopComment>,SteamError>#24，429→RateLimited/403→Blocked/404→NotFound/其他→Network#65-72（429/401 学费对照：研究域实测一致）；可达门#87-94。**断链**：AppHost#114 `new CommunityCommentSource(httpFactory)` 未传 connectivity/throttler/breaker——类注释#14-18 声明的"共享 community-detail 节流桶+熔断器+可达门"**全部失效**：`_connectivity==null`→IsCommunityReachable 恒 true（#89），ResiliencePipeline 收 null 桩=直通。装配与自身契约矛盾 |

---

## 四、测试覆盖矩阵（域内 10 文件，共 37 测）

| 测试文件 | 被测 | 测法数 | 覆盖要点 | 缺口 |
|---|---|---|---|---|
| Tests/Settings/SettingsPageViewModelTests.cs | SettingsPageVM | 6（[WpfFact]） | Custom 必填/URL 校验、Save 写 JSON+重探、A2 抽屉、ProxyMode 双射、主题即时预览 | 游戏搜索防抖合并链、更新三命令（Check/Download/Apply VM 转发）、**DefaultGame×Save 交错（§五 clobber）** |
| Tests/Settings/Games/DefaultGameTests.cs | DefaultGameService+Settings/SphereHome 集成 | 4 | 空配置 null、Bind 持久化闭环、Settings 选中绑定显示、SphereHome 即时响应+CDN 图标 URL | WriteConfigured 的保留逻辑（死代码区#68-78）、损坏文件降级路径 |
| Tests/Library/LibraryPageViewModelTests.cs | LibraryPageVM | 4 | 行+分组呈现、空态诚实文案、扫描失败降级、未知大小"未知" | — |
| Tests/Library/LibraryUpdateTests.cs | LibraryPageVM 更新链 | 6 | 角标/Hint/行标记/失败诚实/空库禁用/入队询问手势（不自动下载 1.x 学费） | LocalLibraryScanner 真实扫描路径（Stub 替代） |
| Tests/Updates/UpdateServiceTests.cs | UpdateService | 5 | 全路径状态转移、feed 空 UpToDate、下载错误诚实+Error 后禁用、覆盖安装前置降级、进度 percent | — |
| Tests/Updates/VelopackFeedIntegrationTests.cs | VelopackUpdateManager | 1（[WpfFact]，feed 缺失早退） | file:// feed 检查+真 nupkg 下载（TestVelopackLocator 模拟 0.5.0） | feed 缺失时零断言；ApplyUpdatesAndRestart 不测（会退进程） |
| Connectivity/ConnectivityStateServiceTests.cs | ConnectivityStateService+BarVM | 5 | 三端点三态+事件一次、切代理重建+重探+双事件、Custom 无 URL 拒绝、BarVM 快照/引导、Custom 坏代理全 Unreachable | Kestrel fixture 本地化已禁公网✓ |
| Logging/RedactingTextFormatterTests.cs | RedactingTextFormatter | 4 | 结构化属性脱敏、拼接模式脱敏、非敏感直通、**完整 WriteTo.File 管道落盘无明文** | — |
| Tests/Feature/StatusBarConnectivityFeatureTests.cs | FlaUI 状态栏 | 1（[WpfFact]，ENV-DOWNGRADE 门） | Layer1 存在性+三芯片+代理文本；Layer2 真实点击桌面复跑 | 沙箱无桌面合成=全黑降级 |
| Tests/Feature/SteamGuardDialogFeatureTests.cs | FlaUI 2FA 弹窗 | 1（[WpfFact]） | 弹窗模态阻塞+真输入链路（SWDM2_TEST_2FA 门） | 同上环境门 |

**零测试域内文件**：AppHost（装配根，仅冒烟间接）、SwdmConfiguration、SwdmLogging.CreateLogger、CommunityCommentSource（可达门/节流/熔断全路径）、WpfSteamGuardPrompter（仅 FlaUI）、LocalLibraryScanner（真实目录扫描+knownAppIds+权限降级）、NullUpdateManager（仅经 UpdateService 间接）。CommunityCommentParser **有间接测**（ModDetailPageViewModelTests#228-264 解析+CommentTotal+ParseDescription）。

---

## 五、健康度·遗留·技术债

### 5.1 空 catch/吞异常（17 处全扫，catchscan.txt）
**真正静默（无日志无用户可见信号）**：
- DefaultGameService.cs#59-62（配置读失败→null，与"未绑定"不可区分——注释"诚实不崩"但用户无法区分损坏与未配置）
- DefaultGameService.cs#80（JSON 解析 catch{}——纯死代码区残留）
- DefaultGameService.cs#94-97（**配置写失败静默**：Current 已设+注释"下次保存重试"，但实际无重试机制）

**降级为用户可见文案（有 in-line 注释，可接受但无诊断日志）**：
- LibraryPageVM#175-180（更新检查异常→失败 Hint）、#240-244（扫描失败→Hint）、#265-269（explorer 启动失败→Hint）
- SettingsPageVM#418-423（OperationCanceledException=防抖取消预期吞；在线搜索失败→Hint"别名表兜底"）
- LocalLibraryScanner#73（UnauthorizedAccessException→FileSize=null 诚实）、CommunityCommentParser#164（时间戳越界→null）
- UpdateService#104/127/145（catch→Message+Error 态=显式不吞✓）、WpfSteamGuardPrompter#38-41（SetException 传播✓）、RedactingTextFormatter#60-63（渲染失败退原文+再脱敏 by-design）、SettingsPageVM#258（ctor 失败→NullUpdateManager 降级 by-design）

纪律对照：**Result<T,TErr> 显式传播铁律在 CommunityCommentSource（Result 双参）贯彻；UpdateService=Message+Error 状态显式；VM 层=降级文案。唯一系统性违反=DefaultGameService 三处静默 catch。**

### 5.2 TODO/FIXME
域内 18 文件 grep TODO/FIXME/HACK = **0 匹配**（catchscan.txt 同批扫描）。注释型待办（非标记）：LocalLibraryScanner#8「D6.1 阶段 6 替换真实库管理」、SettingsPageVM#231「D7 发布前配置化 feed」。

### 5.3 死代码/装配失联（4 项实证）
1. **SwdmLogging.CreateLogger**（SwdmLogging.cs#21）——全 src 树零调用（logscan2.txt 仅 1 行=定义）。D1.5 日志管道整套（含 RedactingTextFormatter 的生产使用）未挂载。AppHost 无任何 Serilog 装配。
2. **SwdmConfiguration.ConfigureSwdmOptions**（#33）——全 src+tests 零调用（gap1.txt 仅定义）。Generic Host 迁移时预留。
3. **CommunityCommentSource 装配断链**（AppHost#114）——可达门恒通+无节流+无熔断（§三·8），与该类自身 docstring 契约矛盾。CommunityPageSource（Steam 域，AppHost#113 同样仅 httpFactory——是否同样缺注入由 steam-net 域核对）。
4. **DefaultGameService.WriteConfigured 死区**（#68-78）：payload 字典构建后从未被读（#88 序列化的是新匿名对象）；#76 `payload[p.Name] = p.Name == "DefaultGame" ? null : null;` 两分支同值（显然的半成品）。

### 5.4 配置序列化问题（重要——latent bug，2.1 前建议处理）
**三写者互擦**：DefaultGameService.WriteConfigured 全量重写**仅 DefaultGame 节**（#88-92）；SettingsPageVM.SaveAsync 全量重写**仅 Steam+Appearance**（#360-375）。两者都**不 merge**：
- 序列 A：SelectGame（Bind 写 DefaultGame-only）→ Save（写 Steam/Appearance-only）→ **DefaultGame 从磁盘抹除**，下次启动 `Load` = null（主页回空态）。
- 序列 B：Save → SelectGame → Bind 亦抹掉 Steam/Appearance（代理/主题下次启动回默认）。
- 运行时不爆炸（内存对象已设），但**重启丢数据**。无测试覆盖（DefaultGameTests 只测 Bind→reload 与 Settings 独立路径，无交错序列）。且 SaveAsync 注释#359 声称"持久化=JSON 写 ConfigFile"，与互擦事实矛盾。

### 5.5 配置热更新脱钩
AppHost#65 `LoadConfiguration()` **无参调用**——D1.3 声明的"运行时配置（IPathService.ConfigFile）叠加"（SwdmConfiguration#26-27）**从未接入启动链**；reloadOnChange 只 watch exe 同级 appsettings.json（#23-24）。Settings 写 config.json 后 IOptionsMonitor 热更新无源（生效的是 SwitchProxyModeAsync 内存改 SteamOptions+重建工厂 #100-102——热更新实际走对象突变而非文件监视）。appsettings.json#30 __configNote 的声明与实现脱钩。

### 5.6 生命周期隐患
- AppHost 静态字段+`_ = Task.Run` 火忘首探（#77）：异常无人接（RefreshAsync 内吞=不抛，尚可）；进程退 StopAsync#148 Dispose。
- SettingsPageVM 内自建 UpdateService（#285）——每 VM 实例一个；当前仅 1 实例（MainShell 唯一构造#204），可接受，违反"服务在 AppHost 装配"惯例。
- UpdateService 异步命令重入靠 CanCheck 状态门（#62-63）而非锁；连续点击 Check 有竞态窗口（状态机吸收，低险）。
- WpfSteamGuardPrompter 的 ct 未接 TCS（#17-45，取消不传播给弹窗）。
- Velvet:CreateDefaultUpdateManager 上溯 artifacts（#242-252）在驱动进程/覆盖安装下 fallback BaseDirectory（#256）→VelopackUpdateManager ctor 静默失败→NullUpdateManager（#258-261）——降级链正确。

---

## 六、2.1 新闻模块基础设施分析（服务侧）

### 6.1 收藏持久化候选对比
- **现有配置体系**：config.json（PathService.Root=%APPDATA%\SWDM，PathService#27），手写 JsonSerializer（SettingsPageVM#369-375），保存时机=用户手势（Save 命令）；schema=JSON 节（Steam{Proxy,CustomProxyUrl}/Appearance{Theme}/DefaultGame{AppId,Title,IconUrl}），无 schema 版本号、无单写者（**互擦 bug §5.4**）。
- **库扫描体系**：LocalLibraryScanner=**纯读取器**，目录存在性即数据真相（content/数字/数字），ModLibraryEntry 仅运行时产物，**不持久化自身**（无 favorites 语义）；ItemLastUpdatedUtc 断链（§三·4）说明"扫描产出富字段"路线本身未落地。
- **结论与建议**（只描述不写码）：新闻收藏（ID 列表）应走**配置体系**而非库目录——库扫描=文件系统真相映射，收藏=用户态偏好，概念误置会污染扫描器责任边界。但**不能直接加第三节**（§5.4 互擦），需先统一为**单写者 merge 语义**（读-改-写全量，或引入 ConfigStore 单服务）；建议新闻收藏独立节 `News.Favorites`（appid+newsId/gid 列表），随统一 ConfigStore 落地。改动量：两写者合并逻辑+第三节=中；或独立 favorites.json 文件=低但多一个落盘点。**2.1 建议借机还债（统一写者），否则三写者互擦更糟。**

### 6.2 AsyncCache 复用与 TTL
- **App 层零引用**（findstr 全 App 树 AsyncCache/IAsyncCache=0 匹配）；Core 有 AsyncCache/IAsyncCache（TTL 为逐调用参数语义——core-lead 纠正记录在案）。Browse VM 缓存现状=无（数据源直拉+VM ErrorMessage 状态）。
- 新闻缓存建议：引入 Core 的 IAsyncCache，TTL **不照搬 300s**（经验复验纪律：参数须实测重标定）——ISteamNews/新闻源更新频率低（研究域参考 1.x LoaderTask ReloadTimeout=10min），建议 10min 起步、白天实测命中率/新鲜度后收敛；缓存 key 必须**含 AppId**（IA 重构 per-game 作用域）。

### 6.3 更新提醒机制复用
- UpdateService 现状=**纯被动**：用户手势 CheckAsync（SettingsPageVM#301-306），**无定时器、无后台轮询、无事件广播**——直接用于"新闻更新提醒"复用度低（需加调度器+通知事件）。
- **更高复用样本=LibraryPageVM 更新检查**（LibraryUpdate 链）：角标源 UpdateCount/HasUpdates（#61-94）、非阻塞 Hint、失败诚实文案、"检查只刷新不自动行动"（1.x 学费）——新闻红点应复制此模式；UpdateService 可复用的是**状态机骨架**（Idle→Checking→Available/Error，#17-28） SyncProgress 同步进度避 post 假阴性（#153-157）与"错误保 Message"诚实态（#104-107）。

### 6.4 Community 解析器复用
- CommunityCommentParser 锚定 `commentthread_comment`/`commentthread_author_link`/`data-timestamp`/`workshopItemDescription`+`highlightContent`（#38-65）——**Steam 新闻/公告页 DOM 不同**，ParseComments/ParseDescription 直接复用率低。
- **可复用件**：SliceBalancedDiv 块配对（#119-141）、CleanContent 去标签+实体还原（#143-149）、FormatTimestamp unix→本地（#154-168）、CommentTotal 计数提取（#68-75）——工具方法级复用；新闻页解析器新写锚定新闻结构（研究域 D 矩阵有同类方向）。URL/错误映射/可达门框架=CommunityCommentSource 的 Result 映射（#65-72）可直接克隆。

### 6.5 新增 NewsService 的 AppHost 注册建议（遵循现有惯例，只描述）
1. **位置与生命周期**：AppHost.Start 线性新增 `var news = new NewsService(...)`+静态字段 `_news`（对齐 ConnectivityStateService#76-77 模式）——App 级手工单例，勿在 VM 内自建（吸取 UpdateService 在 SettingsPageVM#285 自建的教训）。
2. **依赖注入**：SteamHttpClientFactory（共享指纹头+代理切换重建语义）、**IConnectivityState（可达门——务必传入，吸取 CommunityCommentSource 装配断链教训#114）**、节流桶（对齐 ThrottleBuckets 模式）、DefaultGameService（当前游戏=appid 键）。
3. **配置挂载点**：appsettings.json 新增 `"News"` 节（结构对齐 Steam/Download，#2-24 惯例）+ PathService 新增 NewsCacheDirectory（对齐 LogDirectory/EnsureDirectories#57-64 模式）。
4. **VM 侧**：NewsPageViewModel 平铺 ViewModels/ 根目录（研究域同向建议）；加载状态机复用 Browse/ModDetail 的空/载/错/内容四态。
5. **IA 重构对齐**：NewsService API 以 AppId 参数化（per-game 缓存键），呼应"游戏为中心"DEV_PLAN 支柱①；GUI 壳分区导航（gui 域）构造点在 MainShellViewModel（A 域）——需 A 域配合新增构造参数（§八·6）。

---

## 七、构建基线检查结果
命令 `cmd /c "dotnet build Swdm2.sln -warnaserror > build_check.txt 2>&1"`（workdir=swdm2，超时 120000ms，实际 2.63s 完成，未超时）。**结果：0 警告 0 错误，10 项目全产出**（build_check.txt#1-18：Core/Steam/Downloads/App+Core.Tests/Steam.Tests/Downloads.Tests+两 driver+UiTests）。诚实标注：本次为**增量 Debug** 构建（"所有项目均是最新的"复用缓存，#2）；权威发布门证据=qa-lead clean Release 双跑 0-0（qa.md，R1 7.26s/R2 3.96s）。与交接报告"必 0-0"声明一致。

---

## 八、跨域/跨子域议题（转交清单）

1. **[我域可自修，影响 Steam 域契约]** CommunityCommentSource 装配断链（AppHost#114 未传 connectivity/throttler/breaker）——需确认 IConnectivityState 在 #114 消费时已就绪（创建于#76，时序 OK）。同模式疑点 CommunityPageSource（Steam 域，AppHost#113）请 steam-net 域核对。
2. **[我域+Core]** IPathService.ConfigFile 叠加机制与 AppHost.Start 脱钩（LoadConfiguration 无参#65）——启动时序需 Configuration 域+可能 Core(PathOptions) 参与。
3. **[我域自修]** DefaultGame×Settings Save 配置互擦（§5.4，latent 重启丢数据 bug）——t64 与设置页均我域，但统一 ConfigStore 设计需 lead 定方向（避免新造轮子）。
4. **[Core 域]** AsyncCache App 层零使用；2.1 新闻缓存引入需 core-lead 确认 IAsyncCache 并发语义/TTL 参数约定。
5. **[subagent-A 转交]** A 域发现的 IA 断点（GameSelect 确认流不 Bind 默认游戏）、Resume 活死钮、9df149e CanExecute 断裂——如需我侧服务配合（DefaultGameService/RouteService/AppHost 暴露点）请 lead 转具体诉求。本机机制限制：subagent 间不可中途 send_message（"active teammate not found"已验证），只能报告转交。
6. **[A 域]** 2.1 NewsService 若按 §6.5 注册于 AppHost，MainShellViewModel（A 域#102-207）需新增 NewsPageViewModel 构造分发——跨域改动点预报。
7. **[qa 域]** 本域 FlaUI 两特性测（StatusBarConnectivity/SteamGuardDialog）受沙箱无桌面合成降级门约束——夜间不跑（本轮遵约未跑测试），白天桌面复跑通道由 qa 域排期。

---
**域结论**：子域 18 文件 2291 行全读；交接声明 8 条=6 一致/1 部分一致（日志管道未装配）/1 不符（CommentSource 装配断链）；构建 0-0（Debug 增量）；最高优先级三债：①配置互擦 ②CommentSource 三依赖缺失 ③SwdmLogging 生产零调用。全部结论附 `文件#行号` 证据如上。
