# SWDM 2.1 必要产品行为与剩余验收门（2026-12-12 更新）

## 2026-12-12 当前状态（Dec07Final证据与后续源码变更）

本节优先于下方历史矩阵及进行时描述；**尚未签收2.1，也未正式发布**。

- Dec07固定源码摘要（非12/12当前源码）：`34112E9DEA9BCFF9387BF03D897BC55130A15B6D36004D89C5026186D4BD58C2`，构建 `LeaderDec07Final`。`artifacts/leader-dec07-final-status.json` 记录四驱动严格构建与自检退出码均0；Steam/Core/Downloads完整两轮分别各 **600/0/0/0、148/0/0/0、223/0/0/0**，逐轮独立退出码均0。
- Dec07Final回归已结束：UI首轮 **559/0/0/0**、退出0；第二轮 **556/3/0/0**、退出1，status为 `finished-with-failures`、聚合退出1。三项失败为真实E2E STEP5完成详情路径NotNull（外层Assert.Empty失败）、`Feature.DownloadRowExperienceTests.Row_Speed_Eta_Segments_Refresh_And_Complete_Dialog_Path`完成详情NotNull，以及`SettingsSaveBehaviorTests.Only_Changed_Effective_Proxy_Probes_And_Repeated_Saves_Do_Not_Reprobe` Expected 2 / Actual 1；须定位并复验，不能称连续两轮全绿。逐轮证据为 `leader-dec07-final-UiTestsDriver-all-round{1,2}.log`及status对应退出码。
- Logo已补返回主页Command、可访问名称及ToolTip；Dec07摘要及候选仅证明旧快照。12/12定向冻结：`artifacts/leader-dec12-targeted-status.json`摘要 `14D33A5EE61159C5D2BB0DA9D2E59A6710706557878DFAC628DFABD221DC9284`。Config/Settings已修复，`leader-dec12-settings-result.json`保留3份source hash及RED/GREEN证据；9设置用例×21轮＋15存储用例×6轮＝279次执行（非279独立用例），均0fail/skip/inconclusive。Release严格构建0警告0错误；Shutdown全族两轮各18/0/0/0；Completion VM命令前缀16/0/0/0，不代替物理点击。当前摘要尚无四驱动完整两轮回归或新包，旧候选不覆盖。
- 本轮原生验证采用独立DeployerOnline及E2E fresh部署；RunnerOnline、Landing、RouterFallback复用已有官方fresh证据的专属引擎，再经生产probe并使用全新内容目录及真实落盘/hash断言。不能称每个用例都fresh引擎。
- `artifacts/leader-dec07-final-package-context.json` 记录同摘要本地2.1.0候选：Setup.exe、Portable.zip、full.nupkg三资产已有长度及SHA256。仅本地候选，不等同正式release/tag。
- `artifacts/leader-dec07-final-upgrade-applied.json`：真实安装版 **RC6→2.1.0**，Update退出0；已装DLL与候选SHA256一致（`6CD501E1BA990DA67E0915D1871EE9E3E01C047EBB16B1D572076050F86ABFEC`）。升级前后credentials密文hash一致；config升级前本来不存在、升级后仍不存在，**不能据DataUnchanged=true宣称已有配置保存验证**。该安装升级文件级证据不等于启动或已有配置读回验收。
- `artifacts/leader-dec07-final-portable-verified.json`记录新中文标准ZIP文件检查及RC6中文便携→2.1.0实际Update退出0，DLL匹配候选；升级前预置的是Dec06b实际GUI生成配置fixture，升级后hash不变、current下无config。仅文件级证据，不冒充RC6现场操作、新便携启动或升级后配置读回。
- 独立900ms/600ms hold对照 `artifacts/dec12-present-hold-control.mp4`（24.783333秒/693帧）显示卡片变暗至近消隐；仅诊断，原产品未清晰淡出反证保留。160ms硬上限产品修订已有下述定向验证，正式录像仍待验。
- 12/12桌面恢复经过：此前因12/7 Esc中断后未明确恢复控制而被自动审批拒绝；用户随后已明确允许恢复桌面验收，现已恢复，不再等待授权。
- 正式160ms关闭首轮尝试未验收：PID25076（中文Temp Review Root）虽UIA识别为SWDM，截图却是聊天，重新激活/选择仍错配，未发送close/click；`dec12-product-close-round1.mp4.json` encoder timeout、退出1，排除验收。进程仍存活；已请用户将SWDM切到前台并确认，当前等待可见状态回复（恢复桌面授权已获得）。三次正式录像及Completion实体点击仍待验，独立900/600阳性对照不升级为正式通过。

剩余必须门：完成详情两项失败继续定位及实体点击复验；设置修复按当前摘要纳入最终同源四模块完整两轮无fail/skip/inconclusive；当前窗口全页次级按钮与真实关联链、双主题/减少动态/快切中断及关闭录像客观审阅；当前同源候选安装/启动/便携与配置保持证据对账；三原则全范围终评、R16有效/反馈/截图矩阵、bug两轮；CHANGELOG/props/tag三同步及release/tag推送、交接文档收口。所有发布六门及实际发布完成前禁止关机。实现映射保留，不将历史“缺本轮证据”重新解释为当前缺功能。


依据 `plan_2.1/DEV_PLAN_2.1.md` §3–§11 与最新已核实日志更新头部状态；下文实现映射与旧证据按原快照保留，不覆盖历史失败，不宣称签收。源码路径相对 `swdm2/src/`，日志相对 `swdm2/artifacts/`。源码版号为 **2.1.0** 候选；当前安装升级实证与仍未完成的全量/GUI/发布门见上方Final节。

## 历史：2026-12-06 验证与未决门

- `leader-dec02a-status.json` 已结束，聚合退出 **1**。Core 两轮各 **148/0/0/0**、Downloads 两轮各 **223/0/0/0**、UI 两轮各 **546/0/0/0**；Steam 首轮 **566/0/0/1**，匿名 CM 登录 Timeout，第二轮未完成。该固定快照不覆盖之后的连接及关闭修改。
- `leader-dec06a-steam-cdn.log` **93/0/0/1**，在线清单连接达到总预算仍 Timeout；独立 `leader-dec06a-steam-manifest-isolated.log` **1/0/0/0**，实网匿名登录与清单成功，**files=1、size=16,127,258、depot=4000**。保留两次不同结果，不能据独立成功认定连接问题已解决或完整 Steam 回归通过。
- 关闭已有 **12 项定向通过**，但真实 160ms 诊断在 `rootOpacity≈0.418` 截断；剩余预算修订与实机复核仍在处理，完整关闭效果尚未签收。
- 最终同源四模块完整两轮须无 skip/inconclusive；真实 GUI 全旅程与动效、最终包安装/升级及 tag/正式发布仍为待验门。旧 24w/24z 运行已经结束；下方旧快照的进行时不代表当前仍运行。

用户当前优先级是**真实功能、蓝黑网络控制台和自然精良的交互**。沿用 `gui_console_direction_20261102.md`，动效与球面修订以 `gui_motion_direction_20261124.md` 为准，替代旧90/220ms等时间参数；旧 mint 配色、旧实体球布局、逐字照搬 PCL2 参数及旧团队排班不是新增产品需求。原计划编号保留，呈现方案有变更的项须记录对应关系，不默默删范围。

分类：**Implemented-Unverified（I）**＝实现路径在位，余项是当前快照验证/审阅；不表示“从未验证”。**Missing-Behavior（M）**＝有具体源码反证的行为差额。**ReleaseGate（R）**＝最终全量、范围裁决、文档或发布操作，不能伪装成缺功能。可选项另列，不无限扩展研究。

## 历史证据键（11/25 快照，最新状态见上）

11/25后续覆盖记录：24w完整UI首轮535/9，24y首轮544/1，均未启动第二轮，不能继续记作“完整两轮仍在执行”。旧测试/路径/输入观察前提修正后，24y唯一失败是真实下载途中行消失（未证明进程崩溃）；24z补准确进程证据后定向真实E2E **1/0/0/0**、退出0，空目录落下7,370,049字节payload及独立SHA清单。24z完整首轮随后为 **545/0/0/0**；第二轮被外层固定2min中止，独立退出码3，不能称两轮通过。证据文件`leader-nov25z-ui-all-round{1,2}.log`与各轮`exit.txt`保留。24y完整首轮A9最大42.7ms，口径为真实Enter到UIA屏内新行可命中，并非像素首绘计时。

RS-2/RS-3及§11对应消费者、默认值和旧方案处置见 `parameter_and_design_disposition_2.1.md`；该对账不替代实网或实机验收。

| 键 | 已存在证据及边界 |
|---|---|
| E-Core | `leader-nov24r-core-all-round{1,2}.log`：各 **148/0/0/0**，含便携布局数据归属回归；24f各142为历史证据，不外推最终全模块 |
| E-DL | `leader-nov24t-downloads-all-round{1,2}.log`：各 **223/0/0/0**，含未知字节语义修复；24g各221为历史证据，不是全部模块最终两轮 |
| E-Motion | `leader-nov24v-ui-{HomeSphere,ZZNavigation,Shutdown,Downloads}.log` 分别 **30/0/0/0、28/0/0/0、4/0/0/0、30/0/0/0**；`leader-nov25w-ui-build.log` 严格构建0警告/0错误、`leader-nov25w-ui-HomeSphere.log` **32/0/0/0**，含主题与减少动态hover修复。`leader-nov25w-ui-P0.log` **2/0/0/0**，A9三次139.5/61.1/77.7ms，max139.5ms≤150ms。24v正常速度录像 `nov25v-motion-timeline.mp4` 为19.433333秒/518帧；仅局部交叠帧已检视，不含24w修复，不等于完整手感或全量签收 |
| E-Steam | `leader-nov24t-steam-all-round1.log` 最新完整首轮 **561/1/0/1**，包装进程退出1；fresh SteamCMD部署VersionCheck失败、CM在线清单INCONCLUSIVE，第二轮未启动。24h各560/0/0/0与24d失败及24g定向恢复均保留，旧绿轮不能覆盖最新失败 |
| E-Price | `leader-nov24d-itad-online.log`：CN/US实网1/0/0/0；CN 36/9 CNY、US 9.99/2.49 USD。GUI 24b加密保存后连续两次刷新、24d重启后报价由主线程取证；普通 Installed 模式的DPAPI账号迁移已成功读回；不披露密钥或源目录，也不把迁移读回当最新窗口报价或请求时间当报价时点 |
| E-GUI | 工作区根 `artifacts/acceptance-20261028/` 的 `gui-nov23d-vj-{paused-with-bytes,resumed,completed-after-resume}.png`、`gui-nov23d-news-{online,favorite,detail,loaded-more-39}.png`、`gui-nov24b-itad-{real-quote-success,second-refresh}.png`；另有 `gui-nov24r-*` 真便携/球面hover/小窗与最大化/减少动态、`gui-nov24s-real-archived-news-*` 与 `gui-nov24s-news-map-*` RC6新闻关联落盘证据。已有真实暂停/恢复/完成、新闻更多/详情、价格成功，不能继续列为全缺；这些早于新版动效，不推断GUI使用 native 或无损续传 |
| E-Library | `leader-nov24f-ui-Library.log`24/0/0/0；既有安装基线/CDN组装见 `leader-nov23h-steam-Cdn.log`75/0、`leader-nov23h-downloads-native-outcomes.log`25/0。当前源码已有双源、两级缓存、自动触发、行更新和确认；不能沿用11/19“未实现” |
| E-Pack | RC6仍为本地候选，早于字节可靠性及新版动效修复。RC4真实安装启动/导航/关闭、RC5标准便携ZIP中文路径启动与数据归属、RC5→RC6真实便携更新退出0及配置/凭据校验保持见 `completion_2.1.md`、`leader-nov24s-realzip-context.json`；既有RC1安装与RC3/RC4真实Update应用证据保留。最终同源候选、安装升级与正式发布未闭环 |

## 历史三项行为差额：当前均已实现（I）

历史审计的三项 **M** 结论保留为问题来源，不能继续当作当前缺功能；当前仍有最终快照验证门。

| 编号/类别 | 原差额与当前源码 | 当前证据及边界 |
|---|---|---|
| C5-6 **I** | 原 ChildIds/Dependencies 自动init共享外部集合；现在 `CollectionDetails.cs`、`WorkshopItem.cs` 的init均复制为只读集合，保留record/with | E-Core最新两轮各148/0/0/0；仍需同最终快照全模块回归与范围记录 |
| SN-16 / G-R02 **I** | 原仅URL字符串；现在 `WorkshopPreviewDescriptor.cs` 提供来源、可用性、变体及请求imw/imh，`WorkshopBrowseEntry.Preview`与消费端接线；未知尺寸不冒充真实像素尺寸 | `leader-nov24f-ui-PreviewMapping.log` 4/0/0/0；真图及最终桌面布局仍待验 |
| DL-7 / §3.6错误呈现 **I** | 原仅真实状态错误；现在行VM与DownloadsPage按失败态提供安全错误复制、明确类别的建议及原地复制失败反馈，原错误保留 | `leader-nov24f-ui-Downloads.log` 26/0/0/0，含fake clipboard回归；最终桌面交互仍待验 |

本轮新闻收藏独立动画已移除，统一共享按钮弹簧，避免双动画；双主题Warning画刷已补齐。标签“全部”实际渲染消失的错误已修，`leader-nov24g-ui-TagSelection-fallback-fixed.log` **1/0/0/0**，早先失败日志保留。24f UI Library24、Themes29、HomeSphere28均0失败/0跳过/0降级；这些定向族不等于完整UI两轮或最终桌面体验。

## required 行到当前实现的映射

同一行合并的是共享同一实现/验证门的原计划项；列出的每个编号均保留。I项中的验收工作不是新一轮开发许可。

| 原计划required编号 | 当前实现定位 | 本轮/已有证据；实际剩余类别与动作 |
|---|---|---|
| C1 | Core `Domain/NewsId.cs`、`NewsItem.cs`、`NewsSource.cs`、`NewsError.cs` | E-Core；**I**：最终全量保留拒空/枚举/ctor+init覆盖 |
| C2 | Core `Domain/Money.cs`、`PriceSnapshot.cs`、`PriceSource.cs` | E-Core、E-Price；**I**：UI来源/时效/不确定性继续同验 |
| C3 | Core `Domain/CurrentGameContext.cs`；App `Games/DefaultGameService.cs` | E-Core、导航守护；**I**：真实切游戏所有分区及重启联动 |
| C5-1、C5-2、C5-3、C5-4、C5-5 | Core `Domain/AppId.cs`、`Credentials/DpapiCredentialStore.cs`、`Domain/CollectionDetails.cs`、`DownloadTaskId.cs`、`Caching/IAsyncCache.cs`；对应Domain/Credentials tests | E-Core、严格构建；**I**：各自契约维持最终回归；C5-3测试绿不能替代C5-6 |
| C5-6及附 | 上表旧模型init路径已防御复制，NewsItem同样保留 | E-Core；**I**：修复与回归在位；路线/范围记录为R |
| S0.1 | App `Configuration/ConfigStore.cs`、Settings保存、DefaultGameService | Settings B31/0及配置用例、E-Price加密保存/重启；**I**：SelectGame↔Save交错三次及真重启各节不丢 |
| S0.2、SN-3、SN-13 | App `Boot/AppHost.cs` 四客户端装配；Steam `Connectivity`、`Web`、`Community` 客户端构造/请求门 | `leader-nov23f-steam-Connectivity.log`22/0、E-Steam；**I**：当前最终快照离线零请求与恢复，不重新发明依赖注入 |
| S0.3 | App `Logging/SwdmLogging.cs`、`Boot/AppHost.cs`的Start、App.xaml.cs的Stop及异常记录 | 既有Logging回归、E-GUI正常关闭；**I**：生产滚动/脱敏及原七catch逐点审阅 |
| S1.1、S1.2、S1.3 | App `Games/DefaultGameService.cs`、`ViewModels/MainShellViewModel.cs`、`Ui/Pages/GameHubPage*`、参数化Browse/News/Price VM | E-GUI及Navigation/NoSecondCurrentGame守护；**I**：首绑、跨游戏取消/迟到响应、两级返回与全局队列真实联动 |
| S2.1、S2.2、S2.3、S2.4 | App `Ui/Pages/SphereHomePage.xaml(.cs)`、MainShell默认卡命令 | E-Motion、E-GUI；**I**：当前有/无默认游戏、开始/下载mod/选择/设置点击；旧逐字空态/图标尺寸与新设计的差异作为R记录，不回滚新方向 |
| S3.1、S3.2、SN-7 | App `NewsSectionPageViewModel.cs`、`Boot/AppHost.cs`；Steam `News/NewsClient.cs`、`RssFeedParser.cs` | E-GUI新闻39条/正文/返回、E-Steam；**I**：四态及API→RSS错误/降级语义，非占位模块 |
| S3.3 | App `News/NewsFavoritesService.cs`、`LibraryNewsFavoritesViewModel.cs` | E-GUI收藏、库暗色/筛选；**I**：跨游戏收藏/已读、离开与真重启存活 |
| S3.4（轮询/更新五段链） | App `News/NewsAutoRefresh.cs`、LibraryPage Loaded自动检查、LocalLibraryScanner.ScanFingerprint、Library VM行更新/风险确认；Steam `WorkshopUpdateChecker.cs`、`WorkshopUpdateMetadataCache.cs`；Core `InstalledModBaseline` | E-Library、E-DL；**I**：真实更新候选、来源失败/未知基线、进入去重、手动强刷、单行/全量确认取消零入队。11/19四缺口已有实现，不再列缺行为 |
| S3.5 | App `News/CachedNewsSource.cs`、`NewsDiskCache.cs` | 既有News受控、E-GUI缓存观察；**I**：断网/重启/过期先缓存后刷新；TTL测量是R，不重写Core通用缓存 |
| S3.6 | App News VM `DownloadRelatedModCommand`、MainShell统一coordinator/入队/导航 | RC6真实归档官方文章→关联3263935964→身份/类型校验→Pool Day下载完成；`leader-nov24s-news-download-landing.json`独立确认App730、内容377,961,521字节及主VPK SHA256，点击前目录不存在。**I**：该链已有真实落盘，不冒充当前feed收藏或本地图暂停验收；最终同源回归仍待做 |
| S4.1、S4.2、SN-9 | App Price VM/页面、`Boot/PriceServices.cs`、`PriceChannelSettings`；Steam `Prices/{Itad,Llm,Router,Cache}` | E-Price已解除真实报价缺证；**I**：双渠道独立标注/±50%离群/缺配置禁用/24h陈旧/币种/ToS链接与刷新。LLM只需接口+用户自填，不申请新key |
| S5、DL-6 | App `DownloadTaskRowViewModel.cs`；Downloads `DownloadScheduler` Resume/Retry与bus | E-DL、E-GUI VJ暂停恢复完成；**I**：当前最终快照取消/重试/Preparing分支及行即时翻转，不再称恢复从未实现 |
| S6 | App `ViewModels/ViewModelBase.cs` 及Browse命令 | E-Motion Requery2/0；**I**：真分页/筛选/Reload数据与可用性同步 |
| SN-1、SN-2、G-R04 | Steam `Workshop/CommunityWorkshopBrowseSource.cs`、`WorkshopBrowseQuery.cs`；App Browse VM/SortCombo | E-Steam及已有排序真实点击；**I**：三排序/方向与默认服务端口径，未知字段诚实显示 |
| SN-4 | Steam `Web/StoreSearchClient.cs` | E-Steam；**I**：app类型/count、当前在线选择游戏 |
| SN-5、SN-6、SN-11 | Steam `Resilience`、Retry-After/响应分类/Backoff路径 | E-Steam；**I**：错误分类与退避执行；旧策略接线说明为R |
| SN-8、SN-10 | Steam新闻独立bucket/breaker、SteamOptions与节流/探针参数 | E-Steam；**I**：请求护栏存在；错误率/间隔/TTL实测记R，不把未标定叫未实现 |
| SN-12 | Steam `Cdn/SteamKitCdnClient.cs`、Options/会话与端点状态 | E-Steam最新仍有CM在线清单INCONCLUSIVE；**I**：当前在线清单仍须复验，不以历史绿轮或其它定向恢复代替 |
| SN-14 | `docs/HANDOVER_NEXT_AI.md`等交接中的shared.akamai说明 | **R**：纠偏检索/归档，与当前真实CDN代码一致，不开发伪端点 |
| SN-15 | Steam `SteamCmd/SteamCmdDeployer.cs` | E-Steam真实fresh部署及ACL受控；**I**：最终快照受拒路径及新部署，不把异常误归Network |
| SN-16 | Steam `Workshop/WorkshopBrowseEntry.cs`、`WorkshopPreviewDescriptor.cs` | **I**：尺寸/变体/未知契约已补；见上表，真图与桌面待验 |
| DL-1 | Downloads `Segments/{ResumeStore,OffsetFileWriter,HttpSegmentDownloader,DownloadIntegrity}.cs` | E-DL及 `leader-nov24-dl1-process-kill.log`；新增独立 `tests/Dl1ProcessKillVerifier` 真Kill首进程→新进程恢复8MiB，父独立SHA256一致，完成段未重下、续存表清除；不冒充断电或远端Steam/CDN行为。旧模拟测试保留且不再作为真Kill证据 |
| DL-2 | Downloads `Providers/DownloadRetryPolicy.cs`、Scheduler/Router | E-DL；**I**：自动重试已实现；真实耗尽提示/剩余次数/取消验证 |
| DL-3 | Core `Options/DownloadOptions.cs`、Downloads限速/分段/校准 | E-DL；**I**：参数单源/限速存在；≥8MiB对照、真CDN收益/错误率属于R标定，不擅增64并发 |
| DL-4 | Downloads `Providers/HttpDirectProvider.SmallFiles.cs`与`DirectFileRequest`；App `News/NewsImageService.cs` | E-DL、小图桩/落盘测试；**I**：独立单流实际配图失败/解码/取消，不进Router；SourceUrl已取代PreviewUrl冒充下载源 |
| DL-5 | Downloads Queue；App下载Filter/Library VM、统一目的锁 | E-DL、E-GUI；**I**：跨游戏视图过滤不破FIFO/不丢任务，计数语义 |
| DL-7 | Downloads错误分类/ProgressSnapshot.Message、App下载行 | E-DL及24f Downloads26/0；**I**：原因、复制、建议与内联失败反馈已补，桌面待验 |
| DL-8、DL-9 | Downloads注释/Options、测试temp注入与独立根目录 | E-DL完整两轮；**R**：六处注释审阅及环境说明，不改测试把错误抹绿 |
| G-R01、G-R05、G-IA | SphereHome/GameSelect/GameHub、MainShell/PageNavigationService | E-GUI；**I**：当前新主旅程、≤2点击、快切和返回/取消全链 |
| G-R02、G-R03 | Browse预览/标题与详情；`LazyNewsImage`；WorkshopBrowseEntry | E-GUI真条目；**I**渲染/标题及SN16子项均已有实现。旧ModListItem宿主接入或裁剪属于R处置，不新增重复列表 |
| G-R06 | App `Ui/Chrome` 标题栏与workarea处理 | 已有Chrome11/0及最大化真图；**I**：最新窗口hover/命中和任务栏边界 |
| G-R07、G-R08、G-R09、G-R15 | App `Ui/Pages/PageBase.cs`、`Ui/Controls/TransitionPresenter.cs`、PageNavigationService、SphereHome外壳/内视觉分离 | E-Motion；**I**：按新motion规格的重叠进入/退出、方向/深度、关键反馈首帧可读、无空白透明页与中断连续性；旧参数相序由新motion规格替代，旧布局争议是R对照，不阻止验证新方向 |
| G-R10 | `SpringMotion.cs`、`GlassInteraction.cs`、`SwdmOutBackEase.cs`、`Overshoot.cs` | E-Motion Spring/Glass/HomeCard；**I**：按住/放开/连点/键盘/停稳手感，不以Quintic冒充弹性 |
| G-R11、G-R13 | App Themes/Common/Controls及颜色守护；SwdmCard仍含旧CornerRadius=5 | E-Motion、既有Themes22/0；**I**：双主题可读；**R**：新14/9/8几何与旧卡硬值/令牌消费审阅，不能仅因令牌声明就签完，也不将旧数值强制带回新UI |
| G-R12、G-R14 | SphereHome默认卡、HomeSphere线网/图块/相机与详情避让 | E-Motion HomeCard6/0、E-GUI；**I**：900/810/最大化构图、真实图块点击/键盘/空态；旧实体球底色/图标后处理由新线网方向替代，保留对应记录 |
| G-R16、G-按键 | 所有新页AutomationId、Smoke/E2E/Sweep tests | E-GUI局部；**I**：每页次级按钮真实有效/反馈，维护既有sweep；未全扫不等于全部未实现 |
| G-新闻、G-价格 | NewsSectionPage/PriceSectionPage及VM | E-GUI、E-Price；**I**：新闻关联下载已有RC6真实落盘；最终同源缓存离线/收藏重启、价格来源/时效完整交互 |
| G-舒适 | Common焦点/时长令牌、GlassInteraction、PageBase状态、SmoothScrollBehavior、设置减少动态 | E-Motion；**I**：可感知加载/空错态、滚动/焦点/减少动态。未定位独立Skeleton组件；既有加载反馈不等于没功能，旧骨架呈现方案列R评审。新闻收藏独立动画已移除，统一共享弹簧；实机减少动态仍需覆盖，不能只测首页 |
| G-建制 | 现有串行构建/driver与证据流程 | **R**：流程审阅；不把旧8-leader/wave组织方式当用户运行时功能 |
| M1、M2、M3 | PageBase/Navigation/StaggeredEntrance/页面状态机 | E-Motion；**I**：页面切换与加载反馈；**R**：旧110/30、无封顶交错由新motion规格的时序/总预算替代，保留对应记录 |
| M4、M5、M6、M10 | SwdmOutBackEase/Overshoot、FluentWithInitialEase、SmoothScrollBehavior、共享SpringMotion | E-Motion及Animation测试在位；**I**：连续输入接速度/回弹/滚动边界；十五处一致性为R审阅，不再要求独立线程1ms轮询 |
| M7 | 现有下载行按钮、Browse动作、ModListItem | **I**：已有行操作有效性；**R**：孤立组件去留和“每行hover膨胀按钮组”不盲目新增 |
| M8、M9、M11、M12 | 当前inline通知/Hint、DrawerSlide、TransitionPresenter | **I**：现有反馈/返回过场；**R**：旧toast/宽伸缩/标题及滚动条专门过场为方案对照决策，用户当前蓝黑自然动效优先，不虚报逐条PCL2等价已实现 |
| Q-验收、Q-R16、Q-死钮族、Q-IA、Q-价格 | 四driver、真实GUI/sweep、报价来源及关联交互用例 | E-Core/E-DL/E-Motion/E-Price/E-GUI；**I**：下面V1–V4明确执行；驱动不能冒充鼠标键盘手感 |
| Q-发布门、Q-关机、§7、§8 | check-release-version.ps1、pack-velopack.ps1、props/CHANGELOG/发布资产 | E-Pack已是真候选；**R**：最终全量/安装升级/正式三同步/release。当前禁止关机 |
| RS-2、RS-3、RS-更正、§11 | 既有research/calibration与参数、legacy索引 | **R**：只对已采纳且影响实际功能/安全的17项来源与26项参数留结果/未验证；未复验不称不可行，不无限研究或移植全部旧参数 |
| D-资产、D-HANDOVER | completion、此对账、HANDOVER/spec/归档 | **R**：刷新当前事实/旧版警示/证据索引；没有新运行时行为 |
| §4、§5、§6 | 三层验收/真实按键/来源纪律、串行driver、现有依赖装配 | **R**：V1–V4及最终全量，跨域依赖表不是新功能清单 |
| §9、§10 | 用户自填LLM/ITAD入口、当前风险与历史裁决 | **R**：保留最新指令和未决项；不申请Steam Web API key，不删除demo、不因旧风险登记自动重做设计 |

## 可执行验证门与最少下一步

| 门 | 实际操作与通过条件 |
|---|---|
| V1 用户当前最关心的手感 | 最新窗口900×600、810×470、最大化，首页10秒待机→hover/focus→按住/释放/连点/键盘→导航返回；文本稳定、命令立即且不重复、详情避让；减少动态/最小化/反复进入清速度/无订阅泄漏。依新motion规格保存正常速度录像，抽检0/80/160/280/360ms中间帧并记录DPI/渲染档位；已有24v录像仅局部验证，最新主题/reduced修复仍须实机复验。截图只佐证布局，运动须实际观察；新闻收藏共享按钮弹簧也覆盖 |
| V2 产品关联链 | 现有已成功VJ暂停恢复不重置为缺证；当前快照再覆盖取消/重试/入库、库单行/全量风险确认及取消零入队；RC6真新闻关联Mod落盘证据保留，不重置为缺证；最终同源收藏/已读与离线缓存重启；切游戏在途取消/返回/全局下载保持 |
| V3 可靠性与最终回归 | E-Core24r两轮各148/0/0/0、E-DL24t两轮各223/0/0/0；Steam24t首轮561/1/0/1，fresh部署VersionCheck失败及CM清单不确定仍未闭环，第二轮未启动；旧24h绿轮不能覆盖。真实进程Kill续传8MiB证据保留。24v四定向及24wHomeSphere32/0/0/0见E-Motion；P0真实A9三次139.5/61.1/77.7ms，max139.5ms≤150ms。24w完整UI两轮正在串行执行，尚无最终结论，不因定向通过外推全部通过 |
| V4 候选到正式发布 | RC1可留作旧候选对照；以包含当前修复的新同源候选做真实安装、启动、便携和真实旧版升级验证；记录SmartScreen/CJK路径实际结果。最终源码/版本收口后重打正式同源产物，props/CHANGELOG/tag三同步、发布/release及tag推送；完整六门之前不关机。RC1成功不自动成为正式2.1.0 |

最少顺序：**C5-6/SN16/DL7已实现；继续V1/V2当前窗口真实体验与旧方案对照，保留24d失败及24g定向恢复边界，完成V3最终同源完整两轮；保留最新Steam失败并完成复验；最后V4重新生成最新同源候选并正式交付。** 不为补研究记录阻塞已有用户功能验收，也不以体验看似正常跳过数据完整性或发布门。

**可选/评估与非目标**：C4扫描器、C6通用缓存持久层评估、S7工程清理、D-批次P2分别记录采用/暂缓；C6不扩成研究项目，NewsDiskCache必要行为已经独立实现。价格历史图/降价提醒、多区服比价、SteamDB抓取、队列优先级/插队、steamcmd链限速/无损暂停仍非2.1要求；减少动态虽旧计划列2.2，当前新设计/设置已采用，应按现有功能验证，不撤回。原计划历史记录保持原样，本表不冒充最终范围签收。
