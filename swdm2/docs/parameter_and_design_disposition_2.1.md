# 2.1 参数与设计处置对账

> 2026-12-07 状态边界：本文的“当前最终状态”、批次计数和“本轮未执行”均指下面注明的11月25日对账时点。最新源码及实际验收以 `completion_2.1.md` 顶部和 `artifacts/leader-dec07-final-status.json` 为准；本文的参数来源与范围处置继续保留，不以历史失败覆盖新结果，也不以新结果替代尚未完成的实机验收。

日期：2026-11-25。范围：原 `docs/plan_2.1/DEV_PLAN_2.1.md` 的 RS-2、RS-3、§11，与 `docs/gui_motion_direction_20261124.md` 及当前源码的只读对账。本次仅写本文档，没有构建、执行测试、访问外网或改动生产代码。源码存在、历史标定与整体验收通过是三种不同证据。

当前最终状态：**未通过**。交接输入中的完整 UI 批次为 **24y：544/1**，失败发生于实际下载中窗口消失；Steam 批次为 **24t：561/1/0/1**。这些是当前交接口径，本文未重跑、不重新解释四项统计顺序，也不把局部测试文件存在或旧标定记录改写为最终放行。

## 1. 来源与范围

- 原计划 RS-2 是白天复验任务，RS-3 是参数分发与实测纪律；§11 是参考参数来源表，均不是当前运行值清单。
- 研究资产实际根为 `docs/research2/` 与 `legacy/research/`；交接汇编索引为 `docs/process/takeover_2.1/research.md`，其 §2.7/§2.8 已记录 PCL2 源码更正与 Wave 2 复验。不要把索引所在目录当研究资产根。
- 本次只承接已采用方向。GOG、mcnews、SteamDB 读图等旧待复验项保留为历史边界，不扩展调查、不据失败探测下“不存在”结论。研究资产中尚未验证的外部事实不自动成为实现要求。
- 下表默认值以生产装配和源码为准；运行时用户配置仍可覆盖默认配置。历史报告与当前值不一致时显式保留差异，不反向修改报告。

## 2. 实际请求护栏（RS-2/RS-3）

|消费者与当前值|来源与已有证据|处置及未验证|
|---|---|---|
|`AppHost` 创建共享 `Throttler`；community-detail/browse 各 1000ms，api 100ms，store 250ms，news 50ms；见 `src/Swdm2.Steam/Resilience/Throttler.cs` 与 `src/Swdm2.App/Boot/AppHost.cs:163`|`docs/calibration_1.md` 是社区早期标定；研究交接 Wave 2 曾建议 browse 2s、匿名工作点≤10/min；`docs/calibration_3.json` 新闻50ms档60/60成功，单出口单次运行|采用的是各 bucket 最小放行间隔，不是统一每分钟请求预算。AppHost 直接使用默认间隔，不能仅凭 appsettings 的 ThrottleMs 宣称已注入该数组。不同端点/时点证据不得互相替代；50ms不等于远端保证20rps可用。跨出口、长期运行与429边界未由这些样本证明。|
|通用 `CircuitBreaker` 由 SteamOptions 注入默认5次/60000ms；新闻API与RSS分别新建3次/30000ms实例|`AppHost.cs:160-170`；原计划 SN-8 候选3/30s，当前生产已消费|保留新闻和RSS独立失败域；不能因一种来源失败就断言另一种来源不可用。当前最终失败不由局部标定消除。|
|`PriceServices` 静态共享 `TokenBucketRateGate`，容量10、每5秒补1、初始满桶；429暂停上限300秒|`src/Swdm2.App/Boot/PriceServices.cs:27` 使用默认构造，无字面容量覆盖；`src/Swdm2.Steam/Prices/Rate/TokenBucketRateGate.cs`；`docs/process/wave_2.1/steamnet_v2_report_01.md:42` 记录 fresh-window 第100发429、Retry-After约199s|ITAD经验边界为**约100请求/5分钟量级**，原记录窗口估计200–300s，不是官方硬保证。**令牌桶不等同固定窗口60/5min**：旧容量60允许200s内100次许可，现缩为10，保留每5s补1；任意300s半开区间最多69次、含两端最多70次。冷查询最多3次请求仍无需等待初始许可。此为本进程预算，不涵盖同账户其他进程；429保护与Retry-After行为未变。新增默认101次许可与429恢复突发上限的离线假钟回归，本轮未执行，待统一构建验证。|

`tests/Swdm2.Steam.Tests/Prices/TokenBucketRateGateTests.cs` 提供假钟语义验证入口；测试文件存在只证明可定位验证资产。本次未执行，且假钟不能证明真实ITAD限流安全裕度。请求许可桶与下载字节限速桶亦是不同消费者。

## 3. 缓存时效、来源与陈旧（RS-3）

|消费者与默认值|来源与已有证据|处置及未验证|
|---|---|---|
|生产新闻 `CachedNewsSource` 默认10分钟，内存+磁盘；`ReadCachedAsync` 返回抓取时间及IsStale，显式刷新可越过内存新鲜度|`src/Swdm2.App/News/CachedNewsSource.cs`；`NewsDiskCache.cs` 校验版本、query、AppId；`NewsSectionPageViewModel.cs:190` 明示过期离线缓存与刷新|承接先显缓存再刷新及来源诚实性。AppHost 内层NewsClient未传可选cache，不能把内外层各10分钟误算为双层20分钟。10分钟不是15–30分钟轮询实测结论；长期新鲜度、离线恢复和磁盘故障仍需对应运行证据。|
|`PriceCache` Current=10min、HistoricalLow=24h、Llm=1h；uuid映射7天；router附属context=10min|`src/Swdm2.Steam/Prices/Cache/PriceCache.cs:39`；`Itad/ItadApiConstants.cs:29`；`Router/PriceChannelRouter.cs:24`；生产 `PriceServices` 创建PriceCache|采用分档TTL与 stale-while-revalidate。TTL是何时刷新缓存的策略，不等于报价仍准确。原SN-9的10min/24h候选已成为代码默认，未由本次对账证明其跨地区经济合理性或刷新成本。|
|价格VM仅把Source=Itad且IsAuthoritative=true认作实证报价；LLM独立显示、router强制IsAuthoritative=false；ITAD报价超过24h时Opacity=.55并提示刷新|`PriceSectionPageViewModel.cs:40,69-75,88-91`；`PriceChannelRouter.cs:129,166`；`tests/Swdm2.UiTests/Tests/Prices/PriceSectionPageTests.cs`、Steam PriceCacheTests为验证入口|采用来源分立，模型自陈置信度不是事实核验。**缓存Current的10min失效与界面24h“陈旧”提示是两层不同阈值**，不能称10min后立即降灰，也不能以24h内不降灰证明现价有效。LLM检索时间不等于价格生效时间。真实key、地区币种与过期后台刷新失败下显示行为须另有证据。|
|工坊browse默认60s，社区列表10min/详情30min，更新元数据6h|`CommunityWorkshopBrowseSource.cs:82`、`StoreSearchWorkshopBrowseSource.cs:62`、`CommunityPageSource.cs:30-33`、`WorkshopUpdateMetadataCache.cs:11`|这些是各自消费者的默认值，不能用PCL2图片7天或mod更新6h覆盖全部缓存；参数的历史来源不替代当前装配/命中率实测。|

## 4. 真实下载参数与超时（RS-3、§11）

|当前消费者/默认值|来源与已有证据|处置及未验证|
|---|---|---|
|生产scheduler并发任务1；SteamKit CDN分段并行8；下载限速0即不限速；进度事件总线100ms|`src/Swdm2.Core/Options/DownloadOptions.cs`、`src/Swdm2.App/appsettings.json`；`AppHost.cs:178-192` 实际消费|保留当前生产值，§11 PCL2全局64线程不迁入。100ms是事件节流，不是任务完成时间，更不直接证明Enter到文字可见<150ms。|
|`Download.ChunkTimeoutMs=5000` 在AppHost除1000后传SteamKitCdnClient，即5s；CDN会话另传10s；客户端独立构造默认60s、并行8、chunk重试上限2|`AppHost.cs:184-186`；`SteamKitCdnClient.cs:26-32`|区分生产覆盖值与类默认。5s不是整个任务总期限；会话、请求、正文与进程静默看门狗不应混称“下载超时”。CDN真实慢速/抖动下5s适宜性未由本地标定确认。|
|SteamCmdRunner静默超时120s、槽等待120s、watchdog 300ms；部署probe默认300s、下载部署包默认3min|`src/Swdm2.Steam/SteamCmd/SteamCmdRunner.cs:45-57`；`SteamCmdDeployer.cs:40,187`；AppHost创建runner未覆盖这些值|采用不同阶段独立期限。下载中窗口消失仍是整体阻断，不能以runner超时有定义证明关闭/任务生存周期已正确。|
|DownloadOptions/appsettings仍为OverlapBytes=32、MaxConnectionsPerServer=8|`docs/calibration_2.md` 本地报告建议overlap锁16，而当前配置/类仍32；AppHost明确消费分段并行与超时，没有把这两项传给SteamKitCdnClient|保留差异；这些配置不能一概宣称已控制真实CDN链路。连接池/重叠必须按具体HTTP provider消费者核实，不能拿选项存在代替接线证明。|

`docs/calibration_2.md`、同名csv/json的下载分段试验为**127.0.0.1 Kestrel回环**：8MiB×2rep方差大、未复现≥10%收益，故保持并行8；慢端点测试2s失败、5s/15s通过。它支持本地机制与候选对比，**不得外推公网Steam CDN吞吐收益、最优并行或可靠性**。报告中的真storesearch元数据24次请求也不是CDN下载样本。§11的动态分裂60%、256KB、64线程、伪造进度曲线等参考项不因列入表格而自动成为生产设计。

## 5. 动效旧方案取舍（§11 → Nov24最新方向）

|旧参考/方案|处置|当前承接与验证边界|
|---|---|---|
|PCL2 110ms交换+30ms凝实、标题+12/-18与左栏逐项-25/+20|**替代**|Nov24明确覆盖旧导航时长：同级280ms入/150ms出、深入320/180、返回280/160、分区220；`TransitionPresenter.cs:133-143`已有对应消费者。不得继续用旧110/30作为当前统一验收。|
|页面级相序与逐项无封顶交错|**替代**|统一TransitionPresenter外层承载，业务路由立即提交；最多三组、35ms间隔、总预算≤360ms是新设计预算，不能给每行附延迟。源代码接线与中间帧品质分别验收。|
|全页OutBack/运动物理回弹、Quintic替代OutBack争议|**局部采用、范围收缩**|新规范正文页用Cubic EaseOut/EaseIn，回弹仅首页卡/浮层/按钮，位移≤1DIP、缩放≤1.012。`TransitionPresenter.cs:209`采用CubicEase。旧M4“必做”不再授权整页过冲。|
|先退出再创建新页、StopAnimations先归零|**替代**|路由/取消/目标加载态即时执行；代次控制、读取当前有效值接续；快速输入不排队。当前已有TransitionPresenter与相关测试入口，但录屏及快速反向操作未由源码存在证明。|
|下载页普通整页淡入、等待装饰结束显示结果|**未采用**|下载命令进入Downloads首绘必须文字/状态/取消可见，只有行边框180ms高光；Enter到可读<150ms须至少三次真实复验且无遮挡。当前24y失败，不能标该路径整体通过。|
|旧球网直弦、初始Z固定前后、图块无限倾斜补偿|**替代**|Nov24改曲面弧线/实时深度/真实图块与统一投影，约480边、≤2000线段、8档画笔是实施起点；截图、拖转90°与命中必须分别核验，本文不宣布视觉达标。|
|PCL2悬停/Toast/加载400ms等数值，远程XAML及WebBrowser、宣传片8–12状态循环|**未整体采用**|保留真实反馈与减少动态原则；最新浮层190/130ms、有限回弹按自身录屏调校。公开文案和热度只支持方法，不证明实际看过视频或本软件性能；不新增跨页强制形变或循环等待。|
|关闭先播完再清理|**未采用**|ShutdownCoordinator立即开始清理；160ms内容收敛、允许关闭后80ms最终淡出、额外等待≤80ms；减少动态/系统关机走原清理。窗口在真实下载中消失的失败须保持阻断直到有闭环证据。|

## 6. 仍须收口的证据

本对账不新增外部研究任务。既有参数需在对应真实消费者上继续验证：ITAD突发+持续补充的真实限流表现，缓存到期与刷新失败时的来源/陈旧呈现，真实CDN与SteamCmd成功/失败/取消链路，以及Nov24正常速度录屏（0/80/160/280/360ms抽帧）、DPI、减少动态、快速中断和关闭。静态图、逻辑测试、运行日志与视频互不替代。最终验收仍为**未通过**，不能用本文件的“采用/替代”处置标签代替通过判定。

