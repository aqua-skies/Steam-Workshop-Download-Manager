# SWDM 2.1 完成度与验收矩阵

## 2026-12-13 桌面复验进度

以下补充覆盖 12 月 12 日的进行时状态。2.1 尚未签收或发布。

- 旧版下载页一次真实点击打开 PropHunt 完成详情。日志依次记录 click、requested、loaded 和 finished，点击到加载约 19 ms。截图见 `artifacts/gui-dec12-completion-before.png` 和 `artifacts/gui-dec12-completion-dialog.png`。实际文件位于复用的 SteamCMD 内容目录，主体文件 7,370,049 字节。这次不能证明冷下载，也不能抵消 Dec07 两次驱动失败。
- `LeaderDec12Timer` 严格 Release 构建零警告零错误。关闭定向测试两轮分别通过 21 项，失败、跳过、未定均为零，见 `artifacts/dec12-timer-shutdown-round{1,2}.log`。从下载页实点左上角星标回到首页，见 `artifacts/gui-63-timer-logo-before.png` 和 `artifacts/gui-63-timer-logo-after.png`。这次未加便携标记，读取安装模式下的未绑定状态。随后在独立便携副本中加载了 Garry's Mod。
- 计时器首段实录只出现一档明显变暗的画面，关闭体验尚未签收。新方案及实录判据见 `gui_motion_direction_20261124.md`。后续界面改动需单独重建与复验。

## 2026-12-12 当时状态（Dec07Final证据与后续源码变更）

本节记录 12 月 12 日时的验收情况。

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


## 历史：2026-12-07 集成后新快照记录

- Dec06c新快照leader-dec06c-status.json已通过四驱动严格构建与自检，完整回归仍执行。第一轮真实清单已观察到details、PICS token/product、depot key、manifest code、server list、CDN auth、manifest download全部阶段结束；不外推为两轮完成。
- 集成修复的Release独立窗口已实机正常关闭，leader-dec07a-release-desktop.json对应日志fade-start73.9ms、fade-done159.8ms、dispose160.7ms，根透明度0。dec07a-release-close.mp423.716667秒/591帧；窗口录制末段不足以单独证明完整可感知消失，仍保留动效实机签收门。此验证用独立Release构建，不冒充已重打最终包。

## 2026-12-06 当前状态（后续历史记录按原快照保留）

- Dec06b 固定源码摘要 `034A0BF0E2E5FF5F6EC5A50EF752B0E72D3F8F35F1A557EAF65C260323E2C870`：四驱动严格构建与自检通过；Steam 首轮 **583/0/0/0**，第二轮 **582/0/0/1**（匿名登录成功后 manifest 访问 Timeout），Core 两轮各 **148/0/0/0**。Downloads 两轮各 **223/0/0/0**；UI 首轮 **554/1/0/0**，唯一失败为静置快速关闭未完成fade，第二轮未启动。聚合退出1已结束，不能称连续两轮全绿。
- Dec06b 关闭定向 **13/0/0/0**。调试实机`dec06b-close.mp4`19.483333秒/478帧，阶段日志154.8ms透明度0；真实Release便携窗口另一轮却在163.8ms截止时透明度仍0.892。该反证保留，关闭体验尚未签收；该冻结回归已结束。后续绝对时间进度草稿调试/发布配置关闭各 **15/0/0/0**，CDN阶段取消受控 **6/0/0/0**；五份文件已按SHA256核对集成到源码，见`leader-dec06c-integration.json`，等待新快照完整验证，不外推旧Dec06b包。
- 当前源码已生成2.1.0三资产，见`leader-dec06b-package-context.json`（未正式发布）。真实中文ZIP首次启动→选CS2→工坊31项→新闻刷新/收藏/阅读→正常退出已实际操作；根config保存AppId730、收藏1/已读1，current下无config/logs。截图`gui-dec06b-realzip-workshop.jpg`、`gui-dec06b-news-{favorited,detail}.jpg`。这是实际feed收藏，不是旧归档fixture。
- 新建ASCII目录真实安装RC6，UpdateManager下载2.1.0全量包78,401,939字节并校验SHA256，实际Update退出0；已装DLL与候选SHA256相同，升级前后凭据密文hash不变，配置原本不存在且仍不存在（不冒充有配置保存）。安装版启动、下载页导航及正常退出已实机观察。见`leader-dec06b-upgrade-applied.json`及`gui-dec06b-installed-{started,downloads}.jpg`。
- 另一个真实RC6中文便携ZIP升级到2.1.0退出0；升级前预置本次GUI实际生成的游戏/收藏/已读配置，升级后SHA256不变，DLL与候选一致、数据仍在current外。见`leader-dec06b-portable-upgrade.json`。旧历史测试安装已残缺，失败诊断保留，没有拼补其版本文件来伪造升级。
- 固定快照 `leader-dec02a-status.json` 已结束，聚合退出 **1**；Core 两轮各 **148/0/0/0**、Downloads 两轮各 **223/0/0/0**、UI 两轮各 **546/0/0/0**。Steam 首轮 **566/0/0/1**，匿名 CM 登录 Timeout，未完成第二轮；不能称四模块全量通过，也不能覆盖随后源码修改。
- Dec06a CDN 定向 `leader-dec06a-steam-cdn.log` 为 **93/0/0/1**，在线清单在连接阶段达到总预算仍 Timeout，原未决保留。独立重跑 `leader-dec06a-steam-manifest-isolated.log` 为 **1/0/0/0**，匿名登录及真实 pubfile→manifest 成功，**files=1、size=16,127,258、depot=4000**；此成功不证明间歇连接问题已解决，也不替代完整 Steam 两轮。
- 关闭修复已有 **12 项定向通过**；真实关闭诊断仍显示 160ms 总预算截断时 `rootOpacity≈0.418`，不足以签收完整淡出。剩余预算修订与后续实机复核正在处理，尚未签收；测试通过不等于可感知的真实关闭效果通过。
- 最终源码同源四模块完整两轮（无 skip/inconclusive）、真实 GUI 全旅程与动效、同源安装/升级及正式 tag/发布仍待完成。源码候选版号 **2.1.0** 已准备，不代表最终交付。下文“运行中/待构建”等描述是对应日期快照，不是当前进程状态。

## 2026-12-02 固定快照回归与关闭效果复核

- `leader-dec02a-status.json` 记录源码摘要、四驱动严格构建/自检、每轮日志及独立退出码。Steam首轮 **566/0/0/1**，唯一未决是匿名CM登录Timeout；没有把它计为通过。Core两轮各 **148/0/0/0**，Downloads两轮各 **223/0/0/0**，UI两轮各 **546/0/0/0**。聚合退出1，已结束。原始失败及历史成功均保留；此快照不覆盖随后连接和关闭修复。
- 已读取原CC关闭录像：24.75秒/687帧，不能仅凭录制成功签收完整淡出。本次同源窗口以正常Alt+F4关闭，`dec02a-close-altf4.mp4` **16.05秒/333帧/1350×900**，末帧可辨认“正在关闭…”，仍不足以签收完整收束→消失。Astra已复用原顾问给出160ms预算修订；固定快照结束后，160ms关闭实现已应用到源码；后续检查还修复了过期Rendering及取消后Presenter时钟清理。Dec02b关闭定向10/0/0/0，但实机`dec02b-close-button.mp4`（22.883333秒/374帧）仍不足以签收收束淡出，正在补阶段诊断，不将像素测试通过等同真实窗口效果。
- CM只读排查确认默认同时支持TCP/WebSocket，不能把超时简单归因于只用TCP。独立30秒匿名对照helper已运行：默认配置1434ms登录OK；仅WebSocket配置6019ms在连接阶段非主动断开。此对照不证明强制某协议能修复。当前生产修复保持默认协议，仅首次Connected前非主动断开允许最多三次连接尝试，并让连接和登录共享原总预算；受控回归及实网结果待新构建，不通过增加超时或降级断言取得假绿。

## 2026-11-25 新动效实机与回归

- BB严格UI/Steam构建均0警告/0错误；HomeSphere **33/0/0/0**（含真实曲面红绿像素/射线回归），Deployer **17/0/0/0**（独立ASCII工作目录、取消与清理）。真实GUI已复验Light球面封面恢复，证据`gui-nov25bb-light-tile-restored.jpg`；减少动态下hover详情可操作且图块不抬升，`gui-nov25bb-reduced-hover.jpg`。已恢复并保存Dark/正常动态。最新正常速度录制在用户暂停时中断，未生成文件，尚待补录。
- BB直接运行已构建探针对原AA成功部署、旧Nov19部署、旧24t失败部署均exit0/bannertrue，后两者独立exit.txt为0。`dotnet run`启动器曾遇Temp创建UnauthorizedAccess，保留原日志；直接运行helper DLL成功，不据此修改生产目录策略或抹去失败。最终完整同源两轮与交付包仍待执行。

- AA（2.1.0）四驱动严格构建均0警告/0错误，全部`--self-test` failures=0，聚合退出0；ITAD预算回归 **11/0/0/0**。AA fresh官方ZIP→probe exit7且banner可解析→真实匿名下载 **1/0/0/0**、退出0，落盘7,370,049字节 SHA256 `294B5C18D631D1381B4DBA9CDB1B87FBDD2E9ED650B4262CEDD3542166A9D110`。
- AA真实GUI切Light→主页暴露球面封面纯白，左侧卡片图片正常，证据`gui-nov25aa-light-tile-blank.jpg`。独立WPF像素对照确认仅Emissive材质在白底加色饱和，黑Diffuse+Emissive保留红绿。最小材质修复及真实曲面红绿/UV/射线回归已落源码，尚待新构建和实机复验。
- 同一个AA成功部署的EXE，生产probe工作目录为exe目录时连续返回0xC00000FD；仅改为已有install目录则exit0/bannertrue，回原目录仍异常，再换新建ASCII子目录也exit0/bannertrue。证据`leader-nov25aa-{warm-after-success,probe-root-recheck}.log`、`probe-alternate-cwd.json`与`probe-child-cwd.json`。独立工作目录修复正在实施；未改原生EXE或系统设置。该对照支持工作目录关联故障，不声称掌握Valve内部崩溃机制。

- 24z完整UI首轮 **545/0/0/0**（287542ms）、独立退出码0；第二轮因E2E外层固定2min被中止，独立退出码3，日志明确DRIVER-ERROR停止，不能称两轮通过。其测试专属应用PID27696已按精确路径确认后清理，保留所有文件。后续AA统一构建/四驱动自检已启动，包含显式E2E总预算、请求桶修复和2.1.0版号。

- 已准备源码版号 **2.1.0 / 2.1.0.0** 与CHANGELOG候选条目，尚未打最终包、打tag或发布。24z及更早二进制仍为2.0.2。后续AA快照还包含ITAD默认突发容量60→10的预算修复（原桶五分钟可达约120许可；新桶含双边界最多70），及仅E2E显式15min总测试预算（下载内层仍10min，其他方法/生命周期仍默认2min，全driver仍30min）。这些后续变更尚待统一构建与四driver自检，不能由正在跑的24z覆盖。

- 24z定向E2E **1/0/0/0**、退出0，46146ms。真实输入选Garry's Mod→真条目PropHunt→详情→下载完成，专属空目录 `swdm2-e2e-owned-daac86ecce1946e88dd83bf65979580d` 落盘2文件、总7,370,329字节，其中实际payload **7,370,049字节**，包含逐文件SHA256的`e2e-landed-files.tsv`。清理前应用仍存活。24y行消失原因没有被这次成功解释，历史失败保留；24z完整两轮已启动并为每轮独立保存exit.txt。

- 24y完整UI首轮 **544/1/0/0**（337867ms），第二轮未启动。其余旧返回/结构/Guard问题已解除；唯一E2E在真实PropHunt任务入队后约75.4秒无法重获行，旧文案错误称10min未完成，且无可用窗口截图。不把它归为已证明的网络问题或已证明的应用崩溃。24z仅补进程退出/行消失/真正超时区分及清理前进程证据，保持真实落盘断言，定向复现正在执行。24y三次A9最大42.7ms；该计时的“可见”由UIA屏内/命中边界判定，并非逐像素首次绘制延迟。
- 对24t保留部署及既往成功Nov19测试部署，直接调用当前生产ProbeAsync，两次均退出 **-1073741571 / 0xC00000FD**、未收到版本banner：`leader-nov25-warm-probe.log` 与 `leader-nov25-warm-probe-nov19.log`。微软NTSTATUS将此码定义为STATUS_STACK_OVERFLOW（https://learn.microsoft.com/en-us/openspecs/windows_protocols/ms-erref/596a1078-e883-4972-9bbc-49e60bebca55），不推断原始24t失败一定同因，也不跳过最终下载验证。进程级原因仍待定位。

- 24w完整UI首轮实际 **535/9/0/0**，退出1、第二轮未执行。两项旧返回测试与同路由去重规格冲突，三项loose-XAML结构测试未显式指定新宿主所在程序集，三项启动/端到端缺失明确程序路径，一项假Guard输入在最后一键落入目标窗口前读值。保留原始失败。修正返回测试使用两个目的地并新增重复目的地历史回归；结构测试保留真实TransitionPresenter并明确程序集；Guard只增加2秒内精确值观察，不重打/不截短验证码/不改输入框。24x DeadButton **6/0/0/0**、Chrome **11/0/0/0**；24y严格构建0警告/0错误、Guard **1/0/0/0**。24y已带显式最新程序路径启动完整两轮，等待结果。

- Astra新版规格的曲线网络、曲面游戏面板、紧凑悬停详情、页面分层过渡及关闭视觉已实现。24v定向：HomeSphere **30/0/0/0**、Navigation **28/0/0/0**、Shutdown **4/0/0/0**、Downloads **30/0/0/0**；不是最终全量或手感签收。
- 实际24v窗口重启后绘制正常，鼠标悬停出现详情、详情操作进入正确CS2主页，新闻分区和主页/下载导航已实际点击；正常关闭后进程消失。此前Sky返回黑区且夹带背景，不能作为产品黑屏或正常的单独结论。
- Sol复核发现并修复浅色球网未消费主题资源、减少动态hover仍抬升两项缺陷。24w严格构建 **0警告/0错误**，HomeSphere **32/0/0/0**；最新源码的主题切换实机复验仍待执行。
- `leader-nov25w-ui-P0.log` **2/0/0/0**，真实Enter到新任务可见三次139.5/61.1/77.7ms，max139.5ms≤150ms。完整UI两轮正在串行执行，尚不宣称通过。
- 录制首次超时失败，第二次虽退出0却仅1帧/0.016667秒，均不计动效证据。修复时间轴归零、保留变帧率并强制FFprobe检查后，`artifacts/nov25v-motion-timeline.mp4` 实际 **19.433333秒/518帧/1350×900**（窗口逻辑900×600）。已检视17.8秒起20fps接触表：旧球面/卡片与新下载内容交叠淡化，随后旧层消失，无中间纯黑页。它不是60fps手感或其他路由的签收；最新主题/reduced修复不在该24v录像内。
- 当前后端最新受核实完整日志：24r Core两轮各 **148/0/0/0**；24t Downloads两轮各 **223/0/0/0**；24t Steam首轮 **561/1/0/1**、包装进程退出1，失败为fresh SteamCMD VersionCheck，另有CM在线清单不确定；第二轮未启动。旧24h绿两轮不能覆盖这些新失败。
- RC6仍早于字节可靠性及新版动效；源版本仍2.0.2。最终同源全量、实机完整体验、同源安装升级和正式发布未闭环，Goal active。

## 2026-11-24 新闻关联真实落盘与新动效范围

- 新闻完整正文参数及摘要清理已修复，`leader-nov24s-steam-News.log` **114/0/0/0**。同一真实官方历史文章经生产NewsClient获取，归档收藏从2条安全合为3条，保留其他设置。证据为工作区根 `artifacts/news-archive-fixture-nov24/actual-evidence-fullbody/`；这是官方实文预置的归档收藏，不冒充当前feed点击收藏。
- RC6真实GUI从归档文章→关联3263935964→校验身份/类型→Pool Day入队→完成详情→关闭已执行。点击前目标目录不存在；`leader-nov24s-news-download-landing.json` 独立确认App730、内容 **377,961,521字节**（排除259字节安装侧文件），主VPK 377,961,358字节 SHA256 `54C7C31A3A6B41027D83F1305E2F757224E956323C18A3107DC1095552273D36`。截图 `gui-nov24s-real-archived-news-*`、`gui-nov24s-news-map-*`。暂停按钮点击发生时任务已完成，不能记为本地图暂停验收。
- 真实便携目录RC5→RC6更新进程退出0，配置及凭据文件校验保持一致；`leader-nov24s-realzip-context.json` 为证据。后续字节可靠性及新动效修复尚未进入RC6，不是最终交付。
- `leader-nov24s-steam-all-round1.log` **562/1/0/0**，唯一新部署返回Network，第二轮未执行。曾观察PID25400打印汇总后仍在，后续核实时PID及会话均已消失，未捕获退出码；不能称退出清理已修复或两轮通过。
- 实机暴露未知字节占位0被显示为“已下载0 B”：新增显式BytesReceivedKnown沿Runner/Provider/事件/状态转发到行VM，未知显示“不可确认”，已知0/未知总量但已知字节/最终真实大小保留。24t严格UI构建通过，UI行16/0、Provider13/0、Events16/0；Runner及下载完整回归仍在运行，尚无最终结论。
- 用户追加球体与整页进入/离开/返回/关闭动效升级需求。复用唯一Astra设计顾问制定新的统一空间与动效规格，6.1 Sol实现；旧90/220ms及初版线网不是最终体验签收。新范围仍待实施和实际窗口验收，Goal active。

## 2026-11-24 真实桌面与新闻通道新反证

- 24q完整UI两轮各 **532/0/0/0**，301540/306477ms；三次真实下载输入最大43.8/41.7ms。此快照早于后续便携识别及新闻参数修复，不能外推为当前最终源码全量通过。
- 便携识别修复后，`leader-nov24r-core-all-round{1,2}.log` 各 **148/0/0/0**。RC5打包退出0，直接解压真实ZIP到中文路径、未添加自定义marker，实际启动成功；日志创建于ZIP根、不在current。实际保存设置后根config更新、current/config仍不存在，证明新布局数据归属。
- 安装版RC4已实际启动、导航下载页并通过窗口关闭按钮正常退出；真实截图 `gui-nov24q-installed-rc4-{started,downloads}.jpg`。Sky启动stub曾超时且未创建进程，后直接启动安装current EXE成功，不将工具超时记为产品成功或失败。
- RC5真实鼠标悬停球面图块出现详情浮层，浮层按钮进入正确App4000；900×600、810×470及最大化操作正常，最小价格页首屏可见36 CNY，原报价时间明确2026-10-08、陈旧提醒可见。减少动态保留静态悬停反馈，关闭并保存后球与卡片恢复运动。证据工作区根 `artifacts/acceptance-20261028/gui-nov24r-*`。
- 实际CS2搜索/回车选择身份730、新闻加载更多至39条、收藏、详情及关闭已操作。摘要连字经核对来自当前API返回值；进一步归档fixture严格失败揭示真正通道缺陷：**maxlength=100000会让服务端去掉BBCode/工坊链接**。同gid5842939267303687589的实际对照中，该参数返回2601字无目标链接；maxlength=0保留原始BBCode与3263935964等地图链接。旧归档失败未合并配置，证据 `artifacts/news-archive-fixture-nov24/actual-evidence`。
- 正在修复正文请求参数及先去BBCode再截摘要的顺序。既有绿色HTTP桩并未模拟参数导致的服务端转换，不能证明真实新闻关联下载；最终必须使用修复后的实网材料与GUI重新验证。

## RC4实际便携ZIP反证（已修复、真实ZIP已启动）

直接检查RC4生成ZIP发现真实布局是根 `.portable`/`Update.exe`、`current/sq.version`/应用；没有自定义 `swdm2.portable`。现有PathService仅识别exe同级自定义标记，因而真实ZIP会误入Installed数据目录。此前从publish复制后手工加标记的目录只证明flat便携方式，不能代表发布ZIP。本次已安排补充标准Velopack布局识别，数据根应在ZIP根、`current`之外以免升级替换丢数据；RC4便携ZIP不能作为最终交付。安装版升级证据仍有效，最终需新候选和直接解压ZIP验收。

## 2026-11-24 24q价格修复与RC4真实升级

- 24n第二轮结束 **528/0/0/1**，283264ms；真实工坊列表一次未物料化，暂停/恢复未执行，因此不是连续两轮完整通过。`leader-nov24q-ui-DownloadRowExperience.log` 两项定向 **2/0/0/0**，实际按下暂停/恢复；该类测试验证行状态，不把其中失败/重试终态外推为下载内容完成。独立严格E2E负责实际落盘证据。
- `leader-nov24q-ui-Prices.log` **26/0/0/0**，包括来源时间文案、假时钟24小时边界和可见取消/隐藏/卸载生命周期。取消请求不停止仍显示页面的时效刷新，避免出场前快速返回同一页面后计时器永久停止。24q严格构建0警告0错误，最新完整UI两轮在运行。
- `leader-nov24q-package-candidate.log` 已结束，RC4安装器/便携包/full.nupkg均生成；包含最新价格、静态按钮反馈、即时导航和同源版本标题。包展示名称已按2.1派生。
- `leader-nov24-v4-feed-download-rc4.log` 真实安装RC3→正式UpdateManager下载RC4 **78,383,954字节**，SHA256 `3A3CA0851B16857EE044A8B1F2053A68534B68B1354D0690C9A78B0B3E7E647C`；真实Update进程29700退出0，日志明确Package applied successfully并将旧2.0快捷方式重命名为2.1。`leader-nov24-v4-applied-verification-rc4.json` 核实完整版本RC4及已装主DLL与候选SHA256一致 `7F777C738CB8D569C75562D8772888FA86A00A7AE81A0129AACD7DA2EBEB75F6`。实际窗口启动验收尚待执行，不宣称正式发布。
- 真实新闻正例材料已补足类型依据：CS2官方 `Release Notes for 6/25/2024` 正文明确关联Pool Day（3263935964）；生产匿名SteamKit元数据实网返回AppId730、`IsCollection=false`、377,961,521字节。工作区根 `artifacts/news-link-proof-nov24/actual-metadata-proof.json` 为本次实际查询；尚未下载或通过GUI点击，不能把元数据材料当关联下载验收。

## 2026-11-24 24p价格时效与版本标题待验快照

- 24n完整UI第一轮已结束 **529/0/0/0**，296553ms；同构建第二轮仍在运行。它不含随后价格时效和版本标题修复，不外推当前24p源码。
- 价格有来源时间时显示“报价记录于”，来源时间未知则显示“抓取于；报价时点未知”，不改变Core旧字段兼容契约。页面可见期间每分钟仅更新陈旧提示/透明度，离页、隐藏、取消及卸载停止并解绑；不自动联网。新增假时钟跨24小时边界和生命周期测试，尚待统一执行。
- 主窗口标题改为读取本程序构建版本，避免固定“SWDM 2.0”与候选版本不符；Smoke恢复实际版本断言。打包展示名称按候选版本主次号派生，不再固定2.0。`leader-nov24p-ui-build.log` 严格构建0警告0错误。

## 2026-11-24 24m–24n即时反馈与真实安装升级

- 下载入队后立即挂载下载页，再运行入场动画；抢占未挂载的旧导航时撤销临时入栈，保留双栈和返回纪律。`leader-nov24m-ui-Navigation.log` **25/0/0/0**；`leader-nov24m-ui-P0.log` **2/0/0/0**，三次真实Enter至本轮新增可见任务行 **86.4、33.7、42.8ms**，保持N=3及150ms原阈值，不含找按钮和焦点准备。
- 减少动态保留即时静态hover/pressed主题反馈，几何归零、无动画时钟，禁用与卸载清除状态。`leader-nov24n-ui-Glass-correct-filter.log` **5/0/0/0**；此前错误namespace筛选的空运行退出1原样保留。24n严格构建0警告0错误；完整UI两轮已启动，尚无最终结论。
- 真实安装旧候选RC1至全新临时安装目录，Setup退出0。初次将Setup放在目标自身目录导致文件占用退出1，原始日志保留；随后安装程序与目标分离成功，未修改Windows安全设置。安装已创建本产品桌面/开始菜单快捷方式及卸载记录，不冒充完全无系统写入。
- `leader-nov24-v4-feed-download.log`：真实WindowsVelopackLocator识别非portable RC1，正式UpdateManager本地win源下载RC3 **78,382,593字节**，独立SHA256 `8F5382D19786016950650AA847E3C981F1743BEFC08506A13610FA5ABB7EDE24` 一致。真实Update.exe已应用；`leader-nov24-v4-applied-verification.json`记录 `sq.version` **2.1.0-rc.1→2.1.0-rc.3**，已安装主DLL与RC3候选SHA256同为 `A7F482BF7A396F94B608E514D5BC9CE6C77AA110996CCFDEA3EE4C3609398C52`。更新程序是异步GUI子系统，shell未捕获其退出码；不虚写退出0。升级后实际GUI启动仍待做，RC3也早于24m/n反馈修复，不是最终交付。

## 2026-11-24 24l严格旅程与完整UI最新结论

- `leader-nov24l-ui-all-round1.log` 已结束：**523 pass / 1 fail / 0 skip / 0 inconclusive**，退出1。唯一失败是P0连续下载采样第二轮仍在已自动离开的详情页找按钮；正在纠正采样前置与真实按键计时边界，保持N=3、150ms门槛。不能将该轮写成完整通过。
- 导航位移动画原先未绑定到真实视觉根，现已修正Storyboard目标路径。`leader-nov24l-ui-Navigation.log` **21/0/0/0**，含实际Rendering中间位移、非空白透明度、减少动态及快速导航最后意图生效。鼠标手感仍需最新窗口复核。
- 游戏选择页改用自适应行布局及主题输入/候选样式，避免小窗口确认按钮裁切与默认浅底低对比；本地候选在在线补全期间可确认。`leader-nov24l-ui-GameSelect.log` **29/0/0/0**，包含双主题双尺寸布局、异步候选及15项游戏别名身份检查。五项错误Steam AppID已按官方页面校正，见 `game_alias_identity_audit_nov24.md`。
- 严格真实输入E2E已成功：`leader-nov24l-ui-E2E-owned-dialog.log` **1/0/0/0**。全新独立载荷经真实选择、详情、下载及完成详情，核实任务自身ProductPath。实际 `gmpublisher.gma` **7,370,049字节**，SHA256 `294B5C18D631D1381B4DBA9CDB1B87FBDD2E9ED650B4262CEDD3542166A9D110`；元数据侧文件不计为下载内容。24l完整轮也通过此严格用例，不能用该单项替代整轮结论。
- `leader-nov24l-package-candidate.log` RC3打包已退出0，候选包含24l生产修复，正式源码版本仍2.0.2。真实安装/feed下载/升级工具仅完成编译，尚未执行安装或升级；后续若改生产源码必须重新打包。

最新待办仍是连续下载反馈复测、完整UI连续两轮、最新真实桌面手感及安装升级验证；不是最终签收。

## 2026-11-24 24i桌面复核与24j导航修复

- 24i最新RC2真实桌面已覆盖900×600、810×470、最大化：标签“全部”显示正常；深/浅主题库警告均可读；主题预览提示未保存、保存后明确确认；减少动态开启后首页十秒观察球和卡片停稳；Tab焦点及Enter下载页有效。证据在工作区根 `artifacts/acceptance-20261028/gui-nov24i-*`（标签、小窗口工坊、双主题库、减少动态前后、最大化及报价）。不等于全部按钮/全部关联链已验完。
- RC2新窗口ITAD真实查询成功，CN现价36 CNY、历史9 CNY；原报价时点仍2026-10-08。`leader-nov24i-ui-BrowseRealSource.log`真实启动→浏览→入队 **1/0/0/0**，验证启动探测等待修复；不是只看假源VM。
- Guard实际同进程窗口诊断确认native owner禁用、owner链正确、dialog IsModal=true，而UIA将main报告Running；旧失败保留。`guard-modal-strict-input-nov24i-runtime.log`改用等强联合模态契约后，物理输入/Enter/关闭与owner恢复 **1/0/0/0**；不使用真实账号认证。
- 桌面观察仍发现切回首页时透明空档，减少动态也受影响。24j去掉透明挂载后的第二个计时器，同回调挂载并进入；普通退出/进入保留可见底值，减少动态直接切换且不施加页面时钟。`leader-nov24j-ui-Navigation.log` **17/0/0/0**，含真实Rendering帧有效透明度和减少动态无时钟检查。最新完整UI仍在运行，不能当作已全量通过。
- E2E旧脚本落盘检查硬编码用户AppData且从标题抽数字，甚至失败仅打印而不最终断言；已改全新独立portable载荷、真实完成详情ProductPath、严格路径归属/无reparse、全部文件bytes/SHA256、最终 `Assert.Empty(failures)`。无旧文件/用户目录兜底。新严格旅程正在完整UI中实跑，尚无完成结论。
- 24j同时收紧价格页顶部冗余间距，保留字号/按钮高度，改善810×470首屏现价位置；最新桌面复核待做。`leader-nov24j-ui-build-final.log`严格构建0警告/0错误。
- `leader-nov24i-package-candidate.log`已生成RC2安装包/便携包并退出0；其生产源码早于24j导航及价格间距修复，因此仍是旧候选，不能作为当前最终交付。安装升级/正式发布未执行。

## 2026-11-24 24h完整回归与实际进程终止验收

- `artifacts/leader-nov24h-steam-all-round{1,2}.log`：完整两轮各 **560 pass / 0 fail / 0 skip / 0 inconclusive**，均已退出0；匿名登录、真实清单、native下载及ITAD均成功。仅证明Steam域当前快照，不外推完整UI。
- `artifacts/leader-nov24h-ui-all-round1.log`：完整 **480 pass / 3 fail / 0 skip / 9 inconclusive**，进程退出1。失败包括滚动区外建议项导致测试坐标溢出、旧选择游戏导航预期、Guard模态阻塞；未验证项包含早期连通性快照导致工坊真源链未执行。旧结果保留。
- 当前源码新增工坊请求前的共享连通性准备：等待启动探测，失败快照在显式请求时重探，仍由原客户端可达门决定是否发业务请求；取消不进入源。另修Guard owner就绪/取消生命周期和测试真实滚动/实际入口。独立受控测试各3/0/0/0，见 `connectivity-preparation-nov24-tests.log`、`guard-lifetime-nov24-tests.log`；新快照集成与桌面复验待完成。
- `artifacts/leader-nov24h-itad-installed-online.log`：普通Installed加密凭据来源CN/US官方实网 **1/0/0/0**；只记录地区/报价/原始报价时点，不记录密钥。
- `artifacts/leader-nov24-dl1-process-kill.log`：新增独立 `tests/Dl1ProcessKillVerifier`，真实首子进程14228在Done1/pending7时被Kill并确认退出，新进程10736恢复7段；8,388,608字节，父独立SHA256与生产校验一致 `31C8227E68B7CBC40462FAE7579B9DE9F7E9206A9BDC58795F6EAAF3FB66E4B1`。完成段未整段重下，续存表已清除；这是本地进程终止恢复，不冒充断电或Steam/CDN故障恢复。
- 测试失败图改为精确路径/PID核实后的HWND `PrintWindow` 渲染，失败/黑图明确unavailable；不读取桌面矩形，不把渲染图当真实桌面运动/可见性证据。

Goal active；完整UI未通过、最新桌面与安装升级发布门未完成。

## 历史24h定向与构建快照

本次只核对已有日志及源码、更新文档，没有构建、测试、截图或操作GUI。Goal active，源码版本仍2.0.2；最终桌面、完整UI及发布门尚未完成，不能签收2.1.0。

| 当前证据（日志相对 artifacts/） | 结果与边界 |
|---|---|
| `leader-nov24f-core-all-round{1,2}.log` | 完整Core两轮各 **142/0/0/0**；C5-6旧模型ChildIds/Dependencies的init防御复制已实现并回归，不再是当前M |
| `leader-nov24g-downloads-all-round{1,2}.log` | 完整Downloads两轮各 **221/0/0/0**，均已结束且退出0；不能外推所有模块 |
| `leader-nov24f-ui-{Downloads,Library,Themes,HomeSphere,PreviewMapping}.log` | 分别 **26、24、29、28、4 pass**，各fail/skip/inconclusive均0；DL7安全错误复制/建议/内联失败反馈及SN16预览来源/请求尺寸/变体/未知约定已实现，不再是当前M；仍待最终桌面和完整UI |
| `leader-nov24g-ui-TagSelection-fallback-fixed.log` | **1/0/0/0**；标签“全部”在真实控件渲染中消失的错误已修，早先失败保留。新闻收藏双动画已移除、共享按钮弹簧；双主题Warning画刷已补齐；不等于最终手感验收 |
| `leader-nov24h-build.log`、`leader-nov24h-ui-build.log` | 最新解决方案与UiDriver严格构建各 **0警告/0错误**；构建不等于全量或桌面签收 |
| `leader-nov24d-steam-all-round1.log` | 最终 **544 pass / 2 fail / 0 skip / 2 inconclusive**；保留失败和CM Timeout环境结果 |
| `leader-nov24g-steam-sweep-online-retest.log`、`leader-nov24g-steam-landing-online-retest.log` | 原失败两项定向各 **1/0/0/0**；不改写24d全量，也不等于最新Steam完整两轮 |

ITAD普通Installed模式的DPAPI账号迁移已成功读回；不记录密钥、凭据内容或源目录隐私。迁移读回不代替最新窗口报价。24d CN/US实网报价的既有成功证据保留，请求时间不冒充报价时点。

本地 **2.1.0-rc.1** 候选早于C5-6/SN16/DL7及后续界面修复，不能作为最新源码交付。最终全模块及跨模块连续两轮、最新桌面主旅程/全按钮/减少动态、同源重新打包与真实安装升级、版本与正式发布门仍未闭环。历史差额与原始失败继续保留，当前逐项门见 `remaining_product_gates_nov24.md`。


## 历史24b–24d：实网价格解除阻断与动效改进

- 用户明确授权保存其提供的 ITAD API key。主线程实际在 PasswordBox 填写并点击“保存价格渠道”，界面确认以本机用户凭据加密；密钥未写源码、日志或文档。24b 窗口实际报价成功，连续第二次刷新成功，截图 `gui-nov24b-itad-real-quote-success.png/.txt`、`gui-nov24b-itad-second-refresh.png/.txt`。复制配置及密文凭据至24d独立验收运行目录并重启，仍需继续核对新窗口报价，不把复制本身当成功。
- `leader-nov24d-itad-online.log`：使用与软件一致的 DPAPI 账号来源，真实 CN/US 报价 **1/0/0/0**。CN 返回现价36 CNY、史低9 CNY；US 返回9.99 USD、2.49 USD。API提供的报价时点仍为2026-10-08，不能把本次成功请求时间冒充报价更新时间。旧403和旧配置来源测试失败保留，不回填通过；完整Steam新两轮尚在执行。
- `leader-nov24a-steam-Prices.log` 为128/1，唯一失败是当时旧key来源的实网授权；缓存空条目、并发首次获取、详细/旧接口连续失败后恢复均已通过。该旧失败已由新DPAPI定向实网复验解除，仍不等于完整Steam全量通过。
- 24c完整Downloads第一轮 **221/0/0/0**，`leader-nov24c-downloads-all-round1.log`，含真实native回退最终落盘；第二轮执行中。早期H完整218/0只对应H快照。24d严格集成/UI构建0警告/0错误。
- 用户提出卡片动画仍生硬。沿用既有唯一Astra设计指导，6.1-sol实现，未再创建Astra。替换三段逐段停顿的回弹为保留位置与速度的解析阻尼弹簧；主页固定命中外框，内层轻浮、悬停/焦点停稳、轻微视差、按压及释放，阴影随动。复用球体帧时钟，无新增常驻Rendering。卸载、最小化、减少动态完全复位，命令立即执行。
- 定向动效验证：`leader-nov24c-ui-{Spring,Glass,HomeCard,Virtualization,Requery,Progress}.log` 分别 **5/0、4/0、6/0、5/0、2/0、3/0**。`leader-nov24d-ui-CardHeight-layout-fixed.log` **3/0**；先前仅差约3e-14 DIP的增长断言改为1e-6 DIP浮点容差，保留实际增长断言，不改生产布局。24d真实窗口已打开供手感复验，图片只能证明布局，不能代替运动手感/连点/减少动态实测及用户反馈。
- 已检索Figma等设计插件；当前为本地WPF动效，已有源码、参考文档和桌面工具足够，未安装或连接新插件，也未向设计服务上传截图/源码。参考苹果“Animate with springs”和微软“Spring animations”的连续速度与阻尼原则，未迁移框架或添加运行时依赖。

Goal继续active；新完整UI两轮、剩余真实旅程/全按钮、参数/原计划对账及正式打包安装升级发布门仍未闭环。

## 2026-11-24 接续：真实界面结果及新发现

目标仍 active，版本仍 2.0.2，尚未完成发布验收。以下补充优先于旧段落的待验描述，原失败不覆盖。

- **真实下载暂停、恢复、完成已取证**：D 窗口 VJ Base（4000/131759821）在 30.3 MB / 78.3 MB 时暂停，复查保持不变，再点击继续后完成。最终 `gmpublisher.gma` 为 82,069,645 bytes，SHA256 `0B0E172DC59A0164C4FCB99F1EC08EF0E975FA18A660B3C48D1AAA2F7FBB6571`。截图为工作区根 `artifacts/acceptance-20261028/gui-nov23d-vj-{paused-with-bytes,resumed,completed-after-resume}.png` 及对应已有树记录；文件独立复核见 `swdm2/artifacts/leader-nov23d-gui-final-files.json`。不由此推断使用 native 通道或无损续传。
- **界面修复真实复验**：新闻收藏筛选框显示“全部游戏”，主题预览显示“修改尚未保存”；深空蓝已恢复并保存。截图 `gui-nov23d-news-filter-display-fixed.png`、`gui-nov23d-theme-preview-unsaved-fixed.png/.txt`。新闻在线加载、收藏、正文及返回、加载更多到39条已实际点击，证据 `gui-nov23d-news-{online,favorite,detail,loaded-more-39}.png`；关联 mod 下载、离线及重启持久化仍需独立验收。D 通过关闭按钮正常退出，日志有 shutdown/exiting。
- **从真实入库发现的生产缺口已修，待新窗口复验**：CDN 旧实现仅写首文件且无安装元数据，D 库中因此只有编号。现按完整 manifest 多文件 staging 组装、完整覆盖及 SHA1 校验后安全发布，native/CDN 共用规范化目的锁；失败/取消保留旧版及最后已知进度。仅同次内容身份/版本/大小/时间均与任务匹配且全部内容校验成功才写可信基线，缺失仍明确未知。末尾分隔符曾使 staging 进入安装目录，H 已修；不是改测试绕过。
- **代码回归边界**：H 严格集成构建0警告/0错误，`leader-nov23h-steam-Cdn.log` 75/0，`leader-nov23h-downloads-native-outcomes.log` 25/0；G CDN组装14/0、限速5/0。F完整Downloads为213/2（限速假hash夹具及末尾分隔符），原失败保留，H完整复验进行中。Core E完整两轮各129/0/0/0；Steam E正常环境完整532/6/0/0，5个新闻旧总错误契约已修，F Connectivity22/0；另外ITAD CN授权失败仍未解决。E在线SteamKit、fresh部署、native下载及落盘通过，不代替真实GUI全页验收。
- **价格仍有实质待验**：G Router19/2暴露首次失败后空缓存被当作报价，导致第二次请求空引用；现已改仅非空快照可命中并增加重试恢复测试，尚待新构建及真实二次刷新。双失败详情的UI测试F为23/0，但不能掩盖缓存问题。现有ITAD key请求被拒，不能称成功报价或武断称key无效。
- **完整UI未通过**：F全量出现纯XamlReader夹具残留codebehind事件的3个解析失败、卡片Auto高度动画NaN异常，并在后续进度动画测试期间进程退出 `-1073740771`，没有全量结论；真实工坊源测试因不可达记录INCONCLUSIVE。会话16052已确认终止，不能当作仍运行或通过。正修夹具及动画根因，之后重建复验。

剩余原计划范围、完整连续两轮、最新真实GUI/全按钮及发布安装升级门仍按下方矩阵逐项闭环；未创建commit/tag，未发布，未关机。

## 2026-11-23 更正与当前验收边界

**Goal 仍 active，产品版本仍为 2.0.2，2.1.0 尚不可签收。** 本节优先于下方历史快照中的“仍待验”及归因描述；历史失败和原始日志保留，不回填为通过。本轮仅核对已有证据、更新文档，没有执行 GUI、网络或构建。

旧结论“父可执行文件的 Unicode 路径导致 SteamCMD 崩溃”混入了权限变量，不能继续作为已证根因：workspace GUI 的 integrity 为 **4096**，正常用户输出为 **8192**。完全相同 hash 的程序复制至正常用户临时目录、**仍保留 Unicode 父路径**，直接 native pipe 启动 SteamCMD 得到 host/child exit=0、banner=true，且没有修改安全设置、完整性标签或 ACL；无需 relay。生产 relay 已移除并归档。首次 CRT 回调采集仍保留 callbackHit=true 及 `0xc00000fd` 的原始失败，只是故障链证据，不能据此补出更细的原生根因。

上述证据位于**工作区根** `artifacts/native-investigation-nov23/`：`normal-output-comparison.json`、`direct-normal-user-unicode-pipe-result.json`、`first-crt-callback-result.log`、`retired-relay/RETIREMENT.txt`。归档 relay 源码及历史测试不是当前生产代码或本轮通过证据。

| 最新证据 | 已证事实与限制 |
|---|---|
| 工作区根 `artifacts/acceptance-20261028/gui-nov23d-download-completed.png`、`.txt`，及 `gui-nov23d-completion-details.png`、`.txt` | 真实 GUI 本轮已完成 PropHunt（AppId 4000 / PublishedFileId **135509255**）下载，最终文件 **7,370,049 bytes**，SHA256 **`294B5C18D631D1381B4DBA9CDB1B87FBDD2E9ED650B4262CEDD3542166A9D110`**。这是直接下载完成证据；**暂停→恢复仍未验证，不能称全旅程完成** |
| 同目录 `gui-nov23b-library-dark-fixed.png`、`.txt`；`gui-nov23b-library-news-dark-fixed.png`、`.txt` | 库暗色、新闻收藏库及 Tab 键盘交互真实证据已存。ComboBox 和 Settings edit-generation 修复已有代码及受控回归，当前物理交互复验仍待完成 |
| `swdm2/artifacts/leader-nov23d-integrated-build.log`、`leader-nov23d-ui-build.log` | D 快照集成和 UI 构建均 **0 警告 / 0 错误**；不代表当前全量两轮 |
| 同目录 `leader-nov23c-ui-Library.log`、`leader-nov23b-ui-Settings-fixed.log`、`leader-nov23b-ui-Themes-fixed.log` | 分别 **24/0、31/0、22/0**，skip=0、inconclusive=0；分别对应 C/B 快照的受控逻辑测试，不冒充 D 全量或物理验收 |
| 同目录 `leader-nov23-version-audit.log`、`leader-nov23-version-release.log`、`leader-nov23-version-audit-ps51.log` | PowerShell 7 Audit 退出 **0**，实际为 **NotReady**；Release 退出 **1**。props 三字段仍为 2.0.2/2.0.2.0/2.0.2.0，缺 2.1.0 CHANGELOG 节和本地 tag，工作树 dirty。PowerShell 5.1 被 ExecutionPolicy 阻止，未绕过，不能记为兼容执行通过 |

### 剩余全计划实质门（按 DEV_PLAN §3–§8 对账）

以下为未闭环工作的汇总，具体 C/S/SN/DL/G/M/Q/RS/D 编号继续以下方完整矩阵为索引；“缺证据”不等于未实现，也不授权删减范围。

1. **真实主旅程与 R16**：当前快照的首绑、重启持久化、切游戏取消与返回栈、全局队列；下载暂停/恢复、取消/重试及完成入库；新闻关联 mod 点击到最终落盘；ComboBox 和设置保存期间继续编辑的物理复验；所有页、次级按钮、键盘、双主题前后图与实际反馈。已有直接下载成功无需再记作全缺。
2. **新闻、价格、库更新链**：新闻真实离线/重启/过期缓存、主源/RSS 回退、收藏已读跨页持久化和周期标定；既有授权下成功 ITAD CN/US 报价、LLM 独立来源/置信/时效、ToS 四约束；库更新双源指纹、时间及大小双门、两级缓存、自动触发、计数/行级更新和风险确认。局部修复或桩测试不替代整链验收。
3. **下载与网络可靠性**：DL-1 真子进程硬 kill 后续传和整文件 hash；DL-2/3 重试、限流、速度与 CDN 参数实测；DL-4 小图独立单流真实落盘；SN-1–16 的排序、不可达零请求、韧性依赖、错误分类、部署及真图等逐项对账。历史在线失败、inconclusive 保留。
4. **GUI 与原计划 P1**：R1–R16 和 M1–M12 差额，含 PCL2 过场相序、OutBack/滚动、运行期球体相机与退场、令牌消费、焦点/骨架/字号；未裁决的 M2/M7/M8/M9、R15 布局、涨跌配色等须留结论。Core 债务、配置单写者/日志脱敏、研究 17 项与参数 26 项、交接和规格文档逐项消账；C4/C6 可选、S7 评估须记录决定。
5. **全量与正式发布**：最新最终源码 Core/Steam/Downloads/UI 全族及跨模块交互连续两轮、三原则全范围终评与 bug 员两轮；通过后才收口 props/CHANGELOG 顶条/本地 tag 2.1.0，并完成 Velopack 同源产物、实际安装升级、桌面存活、release/tag 推送及最终一致认可。当前版本 guard 不能替代这些门，正式发布与六门齐全之前禁止关机。

## 历史快照（保留失败与当时判断）

2026-11-03 文档增补：保留原计划全目标与历史审计矩阵，新增现存日志及真实 GUI 证据，失败记录不覆盖。唯一范围依据 `docs/plan_2.1/DEV_PLAN_2.1.md` §3–§11；以下日志路径相对 `swdm2/artifacts/`，GUI 图片位于工作区根 `artifacts/acceptance-20261028/`。本次文档核对不构建、不测试、不操作 GUI；各快照通过不代表后续修改已验证。

**不可签收2.1.0。新闻/价格已有真实页面和VM，不能再称占位或重新发明模块。** 后端已有真实下载落盘证据；GUI 下载成功全旅程、全页真实鼠标/键盘测试、当前代码全量连续两轮、版本与发布均未闭环。driver/方法调用/UIA树转储/历史PASS/环境降级不能代替用户强制的真实GUI点击。

## 恢复后的实测（2026-11-19，进行中）

- 旧临时 SteamCMD 可执行文件已不存在；`console-probe-nov03/winexe-ascii-parent-nov19.jsonl` 的 NativeErrorCode=2 只证明旧路径文件缺失，不证明崩溃恢复。
- `artifacts/leader-nov19-fresh-deployment.log`：生产部署器在新的 ASCII 证据目录完成官方 ZIP 下载、自举探针和第二次幂等校验，1 pass / 0 fail，35.856 秒。版本 1794537082，ZIP 774825 字节，SHA256 `7669B170DEE42DB8EE2273775ED7DFB2D173BDBA1B849F70D2C7B379290BCE13`。
- `artifacts/console-probe-nov19/{console,winexe-unicode-parent,winexe-ascii-parent}.jsonl`：同一探针、同一 SteamCMD，dotnet 宿主成功；中文路径 WinExe 宿主 exit=-1073741571/banner=false；仅将相同哈希的 WinExe 宿主移到 ASCII 目录后 exit=0/banner=true。证据将触发条件缩小到父可执行文件路径，不能再归因于工作目录或宣称现有 GUI 已修复。原生中转启动器方案仍在实现、待验证。
- `artifacts/leader-nov19-itad-online.log`：本地既有密钥可读，匿名 lookup 成功，CN overview 返回 HTTP 403（现有契约映射 KeyNotConfigured），0 pass / 1 fail；US 未执行。密钥没有输出，不能把此结果算作成功报价，也不能仅据此断定密钥无效。UI 文案已改为“未配置或请求未获授权”，尚待本轮构建。
- `docs/audit_nov19_scope.md` 对当前源代码核对后确认库更新链仍缺原计划的完整指纹/缓存/自动触发及行级更新和风险确认。跨游戏候选被清除的确定缺陷已有源码修复，当前尚待集成验证。新闻关联下载链已实现，不再误记为缺失功能。

目标仍 active；本节记录当前已取得证据，不覆盖历史失败，不构成 2.1 签收或发布。

## 最新增补：受控回归、下载实网与视觉证据（2026-11-03）

当前 Goal 仍 active，**2.1 不可签收**。本节只记录已存在的证据，不预判主线程后续结果。新视觉依据 `docs/gui_console_direction_20261102.md`：蓝黑网络控制台；复用唯一 Astra 仅作设计，Sol 实现，没有新 Astra 编程。

| 证据索引（artifacts/） | 已核对结果与事实边界 |
|---|---|
| `leader-nov03b-integrated-build.log`、`leader-nov03b-ui-build.log`、`leader-nov03b-core-build.log` | 严格构建均 0 警告 / 0 错误；仅对应该快照 |
| `leader-nov03b-core-all.log` | Core 127/0，skip=0、inconclusive=0 |
| `leader-nov03b-ui-Tests.{Themes,HomeSphere,Downloads,Configuration,ZZNavigation,Prices,News}.log` | 依次 22/0、22/0、22/0、15/0、15/0、21/0、44/0；逻辑证据，不是物理全页验收 |
| `leader-nov03b-ui-Tests.Settings.log`、`leader-nov03b-ui-Tests.Animation.log`、`leader-nov03b-ui-Logging.log` | 原失败分别 28/1、56/2、7/1，保留失败 |
| `leader-nov03c-ui-Tests.Settings.log`、`leader-nov03c-ui-Tests.Animation.log`、`leader-nov03c-ui-Logging.log` | 修后定向分别 29/0、58/0、8/0；不替代完整两轮 |
| `leader-nov03b-steam-*.log` | 授权 scopes 内受控合计 205/0；另匿名 `News-NewsClientOnlineTests` 3/0。受控范围为 Cdn、NewsBody/NewsClient/NewsWorkshopLinks/RssFeedParser、ItadClients/PriceChannelRouter、FileProgressProbe，不称完整 Steam 全量 |
| `itad-authorized-diagnostic-nov03.json`、`itad-authorized-dotnet-nov03.log` | 用户已明确授权读取既有 key 并向官方认证头发送；Python lookup 为 TransportOrParseFailure，.NET 约20秒 lookup 返回 Cancelled（0/1）。CN/US 报价未执行，不能推断 key 无效，也没有成功报价证据 |
| `leader-nov03b-downloads-all.log` | 完整 Downloads 199/1，skip=0、inconclusive=0；原失败保留。真实 NativeOnline 固定 length+mtime 时仍在传内容，却被120秒 watchdog 误杀；staging hash 不是最终产品落盘证明 |
| `leader-nov03d-steam-file-progress.log`、`leader-nov03d-steam-runner.log` | 修后受控 probe 7/0、Runner 29/0。probe 每 tick 检查256 KiB内容 fingerprint，native EOF 增量反映当前 App 正速率；仅证明活性，不伪造 bytes 或 Success |
| `leader-nov03d-router-online-retest.log` | 上述唯一失败实网单例重验 1/0，52.378秒；不能据此把199/1改写为完整全量通过 |

单例最终文件为 `router-43e42a34bbc043b68e0a132270aa02ca/content/4000/135509255/gmpublisher.gma`，7,370,049字节，SHA256 `294B5C18D631D1381B4DBA9CDB1B87FBDD2E9ED650B4262CEDD3542166A9D110`；主线程已独立复核。它证明后端真实发布，不代替 GUI 暂停→继续→完成。

真实 sky 点击与截图已归档工作区根 `artifacts/acceptance-20261028/`：

- `gui-nov03-console-900.png` 为旧首版；`gui-nov03-hover-occlusion-before.png` 保留浮层遮挡失败。
- c 修后 `gui-nov03c-home-900.png`、`gui-nov03c-home-min.png`、`gui-nov03c-hover-occlusion-fixed.png`、`gui-nov03c-hover-min-fixed.png`：900及810宽详情完整避开默认卡，鼠标可移入而不闪；最小窗口无白滚动条。
- `gui-nov03c-max-taskbar-before.png` 保留最大化任务栏覆盖底状态栏失败。d 已修 WM_GETMINMAXINFO 使用当前 monitor rcWork 并处理不同 DPI，仍待主线程真机复验；不能写成视觉通过。
- `gui-nov03c-settings-save-immediate.png` 证明仅外观保存立即显示“设置已保存”，不重探。

仍缺当前完整连续两轮、全页全按钮物理 sweep、真实 GUI 暂停/继续/完成、新闻关联下载最终落盘、成功 ITAD 报价，以及原计划全部 P1 对账、发布预检/实际打包安装、props/changelog/tag 三同步。版本仍 2.0.2，未 commit/tag/publish/shutdown。`artifacts/tooling/vpk-1.2.161/preparation.json` 记录官方来源工具及 NuGet 验签 exit 0；仅工具准备，实际打包未做。

### 同日后续证据：D 全量两轮与 E/F/G 边界（2026-11-03）

本段补充上文时间较早的待验状态，保留原失败及其修复前快照。只核对既有日志，不执行构建、测试、网络请求或 GUI 操作。

| 证据（swdm2/artifacts/） | 结果与限制 |
|---|---|
| `leader-nov03d-downloads-all-round1.log`、`leader-nov03d-downloads-all-round2.log` | Downloads 完整连续两轮各 **200 pass / 0 fail / 0 skip / 0 inconclusive**，分别128.633秒、137.363秒。这是 D 快照，早于 E/F probe 修改，不能作为最新 E/F/G 代码完整两轮的证据；不覆盖 GUI 成功旅程 |
| `leader-nov03d-ui-chrome-fixed.log` | Chrome 修后11/0；历史 `leader-nov03d-ui-chrome.log` 7/4 保留。真实最大化 workarea 1707×1019 已复验，截图 `gui-nov03d-max-workarea-fixed.png`，因此上文 d 待真机复验仅为当时状态 |
| `gui-nov03e-probe-safe-crash.json` | steamcmd.exe 真实崩溃 ExceptionCode=`c00000fd`、offset=`00000000001e7c61`；D、E 真实 GUI 下载均仍在 VersionCheck 失败。E 安全日志及 `gui-nov03e-native-stack-overflow.png` / `.txt` 保留失败，不能用后端测试替代 |
| `leader-nov03f-integrated-build.log`、`leader-nov03f-deployer.log` | F 严格构建0警告/0错误，Deployer受控15/0；不证明真实 GUI VersionCheck 恢复 |
| `leader-nov03g-integrated-build.log`、`leader-nov03g-ui-build.log`、`leader-nov03g-ui-Shutdown.log`、`leader-nov03g-ui-Logging.log` | G App及UI driver严格构建0警告/0错误，Shutdown 3/0、Logging 8/0；G 尚未真实物理关闭复验 |
| `console-probe-nov03/console.jsonl`、`console-probe-nov03/winexe.jsonl` | 同 DLL 对照：console host 实际 SteamCMD exit=0、bannerDetected=true；winexe host exit=-1073741571（c00000fd）、bannerDetected=false。两者 hasConsoleWindow=false、outputRedirected=true；差异尚不能归因，不能宣称已修好 |
| `leader-nov03e-steam-Prices.ItadHttpCancellationTests.log` | E 受控超时/调用者取消分类4/0；仅契约回归，不是在线报价 |

ITAD 读取既有 key 并向官方认证头发送的授权已获得，本地配置已检测到 key；匿名 lookup 超时/transport 失败阻断 quote，CN/US 均无成功报价，不推断 key 无效，不披露 key 或存储位置。

本段 GUI 截图名称均位于工作区根 `artifacts/acceptance-20261028/`，崩溃与 host 对照日志位于 `swdm2/artifacts/`。当前仍不可签收2.1：最新快照完整两轮、全页物理 sweep、GUI 暂停/继续/完成、新闻关联落盘、成功报价及发布/安装/三同步等门仍未全部闭环。Goal 仍 active，版本仍2.0.2，未 commit/tag/publish/shutdown；不预判后续新结果。

## 前轮增补：恢复后的实测与阻断修复（2026-11-02）

本节记录已核对的当前证据，后续新增修复仍需新构建及复测。没有再次调用 Astra。

- `leader-nov02-build.log`、`leader-nov02-app-ui-build.log` 严格构建 0 警告/0 错误；配置并发写修复已加入同路径共享进程内锁、500ms 有界等待、唯一临时文件和失败清理。`leader-nov02-ui-Configuration.log` **12/0**，下载 UI **17/0**、设置 **4/0**、Themes **17/0**（相应 `leader-nov02-ui-*.log`）。配置保护不声称跨进程/符号链接别名互斥。
- 完成通知已改为行内状态，用户主动点“完成详情”才打开主题窗口；暂停前未完成的逻辑/Feature 测试已补显式入口语义。新后台进度异步派发回归尚待执行；不能以逻辑通过替代最新桌面操作。
- `leader-nov02-downloads-all-round1.log` 完整下载内核 **173 pass / 0 fail / 0 skip / 0 inconclusive**，113.875秒。它是下述暂停生命周期重构前快照，不构成该重构的全量证据。
- 实际隔离 GUI（便携配置，不修改用户账号密钥）发现新的阻断：真实下载准备/开跑期间四个行按钮均禁用；到 7.0 MB 后点暂停，页面显示已暂停，但实际点继续后没有重新启动 SteamCMD，仍停在已暂停。暂停还错误清成 0 B、速度残留。辅助树 `gui-nov02-paused-before-fix.txt`、`gui-nov02-continue-no-effect.txt`；截图已当场观察。此项 **失败，未签收**。
- 根因正在修：真实队列 entry 与 provider 停止状态脱节、Scheduler 生产装配漏 bus、运行代际与 slot 释放竞态。源码已补队列/bus接线；Sol 补真实 Queue/Scheduler 生命周期回归，并修状态事件被进度节流合并与停止后旧进度倒灌。重构尚未完成统一验证，仍须实际暂停→继续→完成、取消与重试。
- `leader-nov02-steam-all-round1.log` 为 **435 pass / 0 fail / 0 skip / 4 inconclusive，退出1**，333.735秒。fresh 官方ZIP部署、幂等、独立 RunnerOnline 和 LandingOnline 均真实通过，文件同为 7,370,049 字节、SHA256 与11月1日一致；不能称全绿。四项未验证分别是 SteamKit Resolve、匿名 Login、WebAPI详情与StoreSearch。
- 这四项诊断已找出可修缺陷：SteamKit 匿名误走账号 LogOn；StoreSearch 实际数值 ID 与旧 string DTO 不兼容；工坊 POST 参数发往错误 GetDetails 地址（实返405），正确 RemoteStorage 匿名请求已200/result1。修复及依赖未知来源标注已落源码，尚待构建/受控及实网复验，保留原4项未验证。
- 价格又确认一处真实契约不匹配：官方 lookup 实返按 `app/4000` 索引的对象，旧客户端和桩都按 UUID 数组解析。主线程匿名请求已200确认对象结构；源码已改按请求ID取值并补乱序、缺失、错误形状与不缓存失败回归，带既有密钥的 CN/US 实网价格测试尚待运行。没有输出或申请密钥。
- 本地打包脚本修复旧根路径/旧产物复用/强改代理，独立 staging 与版本、载荷检查已准备；工具与实际打包、安装/发布门未完成。版本没有提升，未提交/tag/上传/关机。

## 前轮增补：集成与真实 GUI 复验（2026-11-01）

用户指定的唯一 Astra 已完成设计评审，指引见 `gui_astra_direction.md`；本轮未再次调用 Astra。实现、测试由主线程与 gpt-6.1-sol 完成。以下优先于历史行，但仍不能签收整个 2.1。

- 构建：`artifacts/leader-nov01-isolated-build.log`、`leader-nov01-isolated-ui-path-build.log`，全解决方案及 UI driver 严格构建均 0 警告 / 0 错误。独立输出 `bin/LeaderNov01/` 避开正在运行的 Debug App 文件锁；最新探针取消及配置错误不计熔断修复已包含。不能把仍打开的旧 Debug 进程算作最新源码运行。
- Core 全量：`leader-nov01-core-all.log`，125/0。UI 定向最终日志 `leader-nov01-isolated-ui-*.log`：Themes 修正源码定位后 17/0（`Themes-fixed`）、设置 4/0、下载 16/0、BrowseActions 6/0、详情 VM 16/0、详情 TryLoad 6/0、Library 17/0、Navigation 13/0、离开取消 11/0。这些主要是逻辑/布局证据，不是全页物理验收。
- S3.6 已补真实关联链：原始 HTML/BBCode 提取严格工坊链接，缓存/收藏保留候选 ID；显式点击才查元数据，核对物品 ID、消费游戏 AppId 和非合集，经 coordinator 注册行再入队导航。忙碌/重试/取消/迟到响应已有回归。`news-related-final-{ui,steam-news,steam-community,steam-web}.log` 分别 36/0、109/0、15/0、28/0。真实新闻页面关联行点击及最终落盘尚未验证，不能以“检查更新”或这些桩测试替代。
- 真实 GUI：重启后暗主题恢复；首页下载按钮暗字问题已实际发现并修复、复看可读。900×600 工坊完整三条，810×470 默认完整两条；排序方向键/Enter、Escape、焦点、球体实际点击证据沿用本轮已观察结果。下载条目实际入队并显示 SteamCMD 英文路径提示，失败行/重试选中启用态可见；新行布局在 810×470 完整显示失败原因与操作按钮。详情实际显示作者、分段简介和 10 条评论；原白底浅字、横向滚动已修复，最小窗口复看评论为主题底色且长文换行，下载按钮固定可见。
- 新闻缓存真实观察：进入时先显示过期磁盘缓存及抓取时间，随后明确显示网络刷新完成；此前收藏/已读仍保留。新闻全文与关联下载的最新物理点击未完成；桌面出现其他输入后，工具两次拦截操作，未将被拦截点击算作通过。
- 测试驱动已补同一 STA/Dispatcher 的异步泵送、2 分钟单次等待失败与 30 分钟总上限。下载完成显示改为宿主回调，生产壳仍装配完成窗口；覆盖重复通知和先完成后注册。UI 旅程 helper 已适配绑定游戏直达 Hub，并对 16 处窗口查询约束启动进程；Sticky 几何用例修后尚待运行。标准 VSTest 的 testhost 父进程 OpenProcess 拒绝仍未解决。
- 下载全量最新整轮 `leader-nov01-downloads-all.log` 为 **169 pass / 3 fail**，保留原始失败。两个校准失败确认是旧 Success 桩不写 staging 文件；修后整类 `leader-nov01-calibration-fixed.log` **10/0**，CSV 33 行覆盖 9 参数。Provider 最新 `leader-nov01-provider-fixed.log` **12/0**。这不等于全量整轮已通过。
- 第三个失败为旧在线物品 4000/17906 返回 No match。在线两用例已改为本轮真实浏览/详情确认的 4000/135509255、精确目标目录、非空文件与 SHA256 清单，并加 4 分钟总期限。`real-router-landing-nov01.log` 已 **1/0**：匿名 SteamCMD 实际下载并经生产 provider 发布 `gmpublisher.gma`，**7,370,049 字节**，SHA256 `294B5C18D631D1381B4DBA9CDB1B87FBDD2E9ED650B4262CEDD3542166A9D110`。主线程独立复算见 `real-router-landing-nov01-independent.json`，文件清单 `real-router-landing-nov01-files.tsv`，源文件保留于日志所载独立 ASCII 证据目录。runner 单独实网用例仍在进行；此项不是 GUI 成功旅程或下载全量已绿。真实 SteamCMD 探针外部取消遗留进程已修复，`real-probe-cancellation-nov01.log` **13/0**（含真实替身父/子进程退出）。

仍缺：当前代码全量连续两轮、全页全按钮真实输入与前后图存档、新闻关联下载落盘、成功在线报价、离线/切游戏完整交互、参数与各 P1 门逐项对账、版本/打包/静默安装与发布。版本仍未提升；不提交、打 tag、发布或关机。

## 历史增补：源码修复与验收边界（2026-10-31）

本节优先于下方历史矩阵中仍描述旧实现的条目。当前修复尚未完成统一构建、全量复测及真实 GUI 重验，不构成 2.1 完成或发布声明。

- 新闻持久缓存：已补入磁盘缓存及先显缓存、后台刷新路径，替代 S3.5 中仅内存缓存的旧描述；需复验真实重启、离线和过期回落。
- 价格：已补总 timeout 及地区/币种处理；需以当前快照复验超时、CN/US、渠道回退及真实带 key 结果，不能用缺密钥结果充作成功。
- 返回动画：真实点击曾发现返回后主体透明，已修改过场恢复逻辑；修复后视觉重验待完成。
- 游戏选择：已补 GameSelect Bind 持久化；需真实退出、重启和切游戏联动验证。
- endpoint 门：已补端点可用性检查；需验证不可达时的反馈、请求边界与恢复。
- 下载：已补 Outcome 判定及 staging 安全发布，真实目标文件未落盘不得报告成功；需实网下载、非空文件、路径与 hash 验证。
- SteamCMD：已补配置 SteamCmdPath 的启动接线及路径服务支持；需验证自定义 exe 对应的下载内容路径和当前 Core 回归。

最近完整 Steam 轮次记录为 `artifacts/leader-steam-round1.log`：**366 pass、1 fail、4 inconclusive**。唯一 fail 是真实下载未落盘，保持失败，不能改标为环境通过。Core round1 为 **124 pass、0 fail**，发生在 PathService 最新修改之前，不能作为该修改的回归证据。其余日志均只证明对应快照，最新统计以原日志为准。

真实 GUI：旧快照曾出现工坊/库跨线程错误与空列表，修复后实际点击已有数据；新闻列表20篇→详情→收藏→库中收藏/已读的点击链已通过。返回后主体透明问题已实际发现并修代码，待重新点击核验；这些已验证步骤不等于全页全按钮或当前全部代码通过。截图与后续结果见仓库根目录 [验收记录](../../artifacts/acceptance-20261028/ACCEPTANCE.md)。

## 本轮证据索引（前轮快照）

| 引用 | artifacts/ 下日志 | 实际结果与边界 |
|---|---|---|
| L1 | leader-core-all.log | 124/0/0/0；Core逻辑证据 |
| L2 | leader-downloads-round2.log | **144 pass/0 fail/1 inconclusive，55142ms**；已覆盖修复后全量Downloads；真实SteamCMD落盘仍INCONCLUSIVE。早期leader-downloads-all.log的3fail为已被本轮取代的历史失败 |
| L3 | leader-router-semantics-tests.log | 修后定向4/0；其后L2已完成全量复测，不再仅有定向证据 |
| L4 | leader-integrity-tests.log | 定向13/0，非真实Steam下载或进程硬kill证明 |
| L5 | leader-download-ui-tests.log | VM逻辑14/0，非物理暂停恢复 |
| L6 | leader-current-RunExitCancellationTests.log；leader-guard-tests.log | 最新取消11/0、守护3/0；参数化/迟到响应/NoSecondCurrentGame，非物理旅程 |
| L7 | leader-current-News.log | **18/0**；含30min定时刷新/离开取消、已读持久化、全局收藏库筛选、patchnotes非阻塞提示；非物理GUI证明 |
| L8 | leader-price-tests.log；leader-current-Prices.log | Steam路由18/0、最新UI逻辑**13/0**；非当前带key在线GUI成功 |
| L9 | leader-current-build.log；leader-current-ui-build.log | 最新构建0警告0错误；后续若有产品改动仍须对应新快照 |
| L10 | leader-resume-build.log | 曾因xunit v2/v3 FactAttribute冲突失败；最终统一构建须覆盖 |
| L11 | leader-current-Library.log | 最新Library **13/0**；新增收藏库/已读共享逻辑另见L7，仍非物理GUI |
| L12 | leader-runner-selftest.log | failures=0（故意失败/空匹配探针正常）；只证明runner语义 |
| L13 | leader-current-Community.log；leader-current-steam-community.log；leader-current-WorkshopBrowseMetadataTests.log | 最新UI Community **9/0**、Steam Community **14/0**、Metadata **2/0**，覆盖评论DOM/不可达门/真实零与未知元数据逻辑；非物理页面证明 |

“代码在位”只表明可定位实现或测试，不等于验收；“无”均指无本轮leader专项运行证据，不断言未实现。P0=用户主旅程/发布阻断，P1=原计划必须闭环，P2=可选/评估。

## Core完整矩阵

| 任务 | 实现证据 | 运行证据 | 缺口/下一步 | 优先级 |
|---|---|---|---|---|
| C1 | src/Swdm2.Core/Domain/News*.cs；NewsDomainTests | L1 | 拒空/Enum/ctor+init拷贝最终两轮 | P1 |
| C2 | Domain/Money.cs、PriceSnapshot.cs、PriceSource.cs | L1 | 类型正确仍须UI来源/时效/LLM不确定性 | P1 |
| C3 | Domain/CurrentGameContext.cs；NoSecondCurrentGameGuardTests | L1/L6 | 真切游戏全订阅方及持久化 | P0 |
| C4可选 | tests/Swdm2.Core.Tests/Immutability/ImmutabilityScanTests.cs | L1 | 故意破坏fail→恢复pass可追踪试验未核验 | P2 |
| C5-1 | Domain/AppId.cs | L1 | 负数契约最终回归 | P1 |
| C5-2 | Core/Credentials及凭据测试 | L1 | 坏JSON包装专项对账 | P1 |
| C5-3 | tests/Swdm2.Core.Tests/Domain/CollectionDetailsTests.cs | L1 | 计划4–5例逐项对账 | P1 |
| C5-4 | Domain/DownloadTaskId.cs | L1 | 显式转换契约 | P1 |
| C5-5 | Core/Caching/IAsyncCache.cs | L9部分 | 当前全解决方案warnaserror 0/0 | P1 |
| C5-6及附 | Core Domain/ImmutabilityTests | L1部分 | 两路线评估+认可记录、所有旧模型init拷贝；不能只验News | P1 |
| C6可选 | Caching/AsyncCache.cs；AsyncCacheDefaultTtlTests | L1 | 持久化落点评估与TTL实测，非内存测试可替代 | P2 |

## 系统功能完整矩阵

| 任务 | 实现证据 | 运行证据 | 缺口/下一步 | 优先级 |
|---|---|---|---|---|
| S0.1 | src/Swdm2.App/Configuration/ConfigStore.cs；ConfigStoreTests | 无专项 | SelectGame↔Save×3真重启，各节存活及写失败传播 | P0 |
| S0.2 | Boot/AppHost.cs四客户端装配 | 无 | 联SN-3/13验断网零请求/韧性必填 | P1 |
| S0.3 | Logging/SwdmLogging.cs、RedactingTextFormatter.cs | 无 | 生产CreateLogger接线、按天日志、七catch、脱敏真文件 | P1 |
| S1.1 | Games/DefaultGameService.cs及CurrentGameContext | L6部分 | Browse/Sphere/Settings全订阅方刷新、真重启、三catch | P0 |
| S1.2 | ViewModels/MainShellViewModel.cs选游戏绑定 | L6部分 | 无默认启动→确认即Bind，顶栏与全分区真实点击 | P0 |
| S1.3 | Ui/Pages/GameHubPage*及参数化分区VM | L6 | 两级返回/清分区保全局栈/切换迟到结果物理验收 | P0 |
| S2.1 | 默认卡、Tests/HomeSphere | 无专项 | 两态各≥3例、精确空态、绑定截图 | P1 |
| S2.2 | MainShell StartGame/steam://run | 无 | 真启动/失败日志/未绑定禁用 | P1 |
| S2.3 | DownloadMod导航 | L6间接 | 真点击携带当前gameId到工坊 | P0 |
| S2.4 | 空态NavigateSettings | 无 | 按钮真实有效 | P1 |
| S3.1 | NewsSectionPageViewModel.cs、Ui/Pages/NewsSectionPage.xaml | L7 | 四态/远端更多/双失败/详情与已读，新改动重测 | P0 |
| S3.2 | AppHost.cs:133 CachedNewsSource→NewsClient | L7间接 | 前轮连接态与缓存装配缺口已有源码修复；须复验当前装配及离线零请求，见最新增补 | P1 |
| S3.3 | News/NewsFavoritesService.cs；LibraryNewsFavoritesViewModel.cs；News.Favorites及ReadItems | L7最新持久化/跨游戏过滤/共享已读已通过，L11库13/0 | 物理跨页库同步、真实退出重启保留仍待验 | P1 |
| S3.4 | NewsAutoRefreshTests、AppHost.CheckNewsModUpdatesAsync、Library更新链 | L7定时30min刷新/离开取消/非阻塞提示通过 | 已有轮询，不能再称仅手动；角标展示与周期实测标定、真实GUI提示待验 | P1 |
| S3.5 | News/CachedNewsSource.cs | L7部分 | 前轮仅内存；本轮已补持久缓存，见最新增补；当前重启/离线/过期回落及TTL仍待复验 | P1 |
| S3.6 | News CheckModUpdatesCommand→AppHost→Library | 无关联链 | patchnotes入口可复用；关联mod一键Enqueue/RegisterRow/导航下载/入库不能用“检查更新”替代 | P0 |
| S4.1 | PriceSectionPageViewModel.cs、PriceSectionPage.xaml | L8 | 三阶/原现价折扣/HNS/24h灰化逐项真验 | P1 |
| S4.2 | Price UI、Boot/PriceServices.cs、Steam/Prices | L8部分 | ToS四约束代码/UI/链接对账 | P1 |
| S5 | 下载行VM Resume及scheduler | L5仅逻辑 | Paused→真实状态翻转/即时行变更/失败Message，真实鼠标 | P0 |
| S6 | ViewModels/ViewModelBase.cs及Browse tests | L6部分 | 筛选分页Reload CanExecute立即刷新逐钮 | P1 |
| S7评估 | AppHost/MainShell相关代码 | 无 | 三死代码/三注释/两VM→View耦合评估留证，随任务清理 | P2 |

## 网络完整矩阵

| 任务 | 实现证据 | 运行证据 | 缺口/下一步 | 优先级 |
|---|---|---|---|---|
| SN-1 | src/Swdm2.Steam/Workshop/CommunityWorkshopBrowseSource.cs | 无专项 | SortKey/descending→URL映射及守护 | P1 |
| SN-2 | WorkshopBrowseQuery.cs、Browse VM | L6部分 | 默认口径/订阅数时间null诚实显示；空字段正在修 | P1 |
| SN-3 | AppHost/四客户端/Resilience/Throttler.cs | 无 | 四实例非空韧性依赖，Unreachable零请求 | P1 |
| SN-4 | Web/StoreSearchClient.cs及tests | 无 | type==app及count截断 | P1 |
| SN-5 | Resilience分类/网络测试 | 无 | 真伪403分类及代理响应 | P1 |
| SN-6 | Resilience Retry-After路径 | 无 | 有/无/cap路径，联SN-11 | P1 |
| SN-7 | News/NewsClient.cs、RssFeedParser.cs；NewsClientTests/OnlineTests | L7仅UI桩 | 当前真实匿名主源/RSS降级/来源/双失败 | P0 |
| SN-8 | NewsClient新闻桶、独立news/rss breaker | 无当前标定 | 50ms/3/30s不能作新实测，三阶段错误率<2% | P1 |
| SN-9 | Prices/Itad、Llm、Router；Boot/PriceServices.cs及DPAPI设置 | L8 | 带key overview/v2 CN/US币种/TTL；LLM禁用/离群/不覆盖ITAD，不申请默认密钥 | P0 |
| SN-10 | Throttler/SteamOptions；docs/calibration_* | 无本轮全族 | 每参数映射当前代码和新标定，旧记录不算本轮PASS | P1 |
| SN-11 | ResiliencePipeline/Backoff | 无 | 接线或删除裁决落字，与DL-2一致 | P1 |
| SN-12 | Cdn/SteamKitCdnClient.cs | 无 | 超时单源/resolvedServer失效/Probe状态或排除 | P1 |
| SN-13 | 客户端ctor/AppHost | 无 | 可选依赖收紧，编译期防漏及零请求 | P1 |
| SN-14 | HANDOVER shared.akamai说明 | 无 | 交接与全仓实现纠偏 | P1 |
| SN-15 | SteamCmdDeployer及tests | 无本轮专项 | ACL/IO不raw逃逸及部署在线失败路径 | P1 |
| SN-16 | WorkshopBrowseEntry/预览模型控件 | 无 | imw尺寸变体/占位契约与真图渲染 | P1 |

## 下载完整矩阵

| 任务 | 实现证据 | 运行证据 | 缺口/下一步 | 优先级 |
|---|---|---|---|---|
| DL-1 | Segments/ResumeStore.cs、DownloadIntegrity.cs；Dl1HardKillAndChecksumTests | L2包含HardKill_Buffer_Loss_Then_Resume_No_Zero_Hole等通过；L4定向 | 该测试源码为BufferedKillWriter确定性缓冲丢失模拟，并非真实子进程kill；原计划进程级kill与真实续传整文件hash仍待验 | P0 |
| DL-2 | Providers/DownloadRetryPolicy.cs；DownloadSchedulerRetryTests | L2全量144/0/1 | Network重试逻辑已有全量证据；配置/剩余次数总线/耗尽Failed真实展示待验 | P1 |
| DL-3 | Core/Options/DownloadOptions.cs；RateLimitCalibrationTests | L2全量144/0/1 | 九常量单源、≥8MiB Kestrel CSV、4/2vs8、真CDN增益≥10%/错误率<2%专项对账 | P1 |
| DL-4 | Providers/HttpDirectProvider.cs | L4部分 | <1MB独立单流真落盘、URL契约、失败Result；图不走Router | P1 |
| DL-5 | Queue/DownloadsPage VM | L5 | Failed/PendingCount、按游戏展示不丢全局行/不破FIFO | P1 |
| DL-6 | Scheduler Resume/Retry及行VM | L5仅逻辑 | Paused/Preparing分叉/Retry覆盖/事件驱动即时行翻转真实鼠标 | P0 |
| DL-7 | RouterErrorSemanticsTests/Provider错误映射 | L3定向4/0后L2全量144/0/1 | 原3个逻辑失败已修且全量无fail；GUI原因可见待验 | P0 |
| DL-8 | Downloads注释/值 | 无 | 六处矛盾逐项review | P1 |
| DL-9 | Downloads临时目录注入基建 | L2全量144/0/1 | 确认TMP条件并逐条环境门；唯一在线INCONCLUSIVE不得算下载成功 | P0 |

## GUI完整矩阵

| 任务 | 实现证据 | 运行证据 | 缺口/下一步 | 优先级 |
|---|---|---|---|---|
| G-R01 | GameSelect/MainShell新导航 | L6 | 无默认首绑真实点击链/每步反馈 | P0 |
| G-R02 | Browse缩略图/LazyNewsImage | 无真图 | 真条目截图、三通道缓存规格裁决、ModListItem接入或裁剪 | P1 |
| G-R03 | Browse/ModDetail标题绑定 | 无 | 真标题无mod冗余前缀/标题状态分隔 | P1 |
| G-R04 | SortCombo双向绑定 | L6 | 三项真切换生效/默认同SN1/2 | P0 |
| G-R05 | 快切/GameHub | L6 | 物理切换取消/无旧游戏回灌 | P0 |
| G-R06 | Chrome控件 | 无 | 28×28命中/hover截图量化与体感 | P1 |
| G-R07 | Navigation/PageTransitionOrchestrator.cs、Common.xaml | 无动态 | PCL2过场/抽屉方向/新栈标定录屏逐帧 | P1 |
| G-R08 | 详情过场 | 无动态 | TextFade位移淡出相序、物理进入返回 | P1 |
| G-R09 | 全局过场 | 无动态 | 首页下载设置方向/上到下相序 | P1 |
| G-R10 | Ui/Controls/SwdmOutBackEase.cs、Animation tests | 无专项 | 全族/公式公开采样/峰值时刻/十五处一致/体感 | P1 |
| G-R11 | Themes/颜色守护 | 无专项 | 新页双主题可读/.cs扫盲/令牌 | P1 |
| G-R12 | 默认卡/SphereHome | 无真实两态图 | 六偏差/契约后缀/CDN header图/Z-order | P1 |
| G-R13 | Radius令牌/SwdmCard | 无专项 | 实际消费单源及守护，不仅声明 | P1 |
| G-R14 | HomeSphere/CameraFraming/FrameSampling | 无动态 | 远暗近亮/图标虚化/运行期相机/贴边，禁复制常量守护 | P1 |
| G-R15 | SphereHomePage SphereProfile接线 | 无动态 | 后移虚化退场相录屏/上部选项卡中部布局裁决 | P1 |
| G-R16 | Sweep/E2E、docs/process/sweep_2.1 | 无本轮全扫 | 所有页次级按钮真实效果/反馈/前后图，示例入口裁决 | P0 |
| G-IA | GameHub/参数化分区/Navigation | L6 | ≤2点击任分区/两级返回/全局队列保持物理链 | P0 |
| G-新闻 | NewsSectionPage/VM/LazyNewsImage/收藏库 | L7旧快照 | 16:9卡/日期组/20条/更多/详情正文粘栏/四态/收藏过滤已读；开原网页不等详情 | P1 |
| G-价格 | PriceSectionPage/VM/PriceChannelSettings | L8 | 三阶/时效词/24h灰化/HNS/刷新/币种区服/涨跌裁决 | P1 |
| G-按键 | Commands/Sweep | L5–8仅逻辑 | 每页每键物理有效/反馈分级/切游戏清理 | P0 |
| G-舒适 | Motion/Focus/Skeleton资源待核验 | 无 | Max800/>500理由/焦点环/骨架/阅读字号配色及资料复验 | P1 |
| G-建制 | 协作与构建流程 | L9部分 | 串行锁/wave指令/失败重派，流程不冒充产品完成 | P1 |

M1–M12同属显式范围，“超越”不等于允许静默删除；先裁后增项保留裁决责任。

| 任务 | 实现证据/对应点 | 运行证据 | 缺口 | 优先级 |
|---|---|---|---|---|
| M1 | Common.xaml/过场/G-R07 | 无 | 110/30双通道新标定 | P1 |
| M2 | 左栏stagger/G-R08/09 | 无 | -25→+20，封顶解锁先裁 | P1 |
| M3 | PageState/News VM/S3.1 | L7部分 | 防闪烁/强退兜底 | P1 |
| M4 | SwdmOutBackEase/G-R10 | 无专项 | 必做OutBack/OutElastic与采样 | P1 |
| M5 | SmoothScrollViewer | 无 | 初速度保留公式消费/交互 | P1 |
| M6 | SmoothScrollViewer/Attach | 无 | 多轮滚动delta续算不重置 | P1 |
| M7 | ModListItem/下载行 | L5仅VM | 行悬停按钮组裁决/宿主处置 | P1 |
| M8 | Toast/反馈层待核验 | 无 | 顶部toast采纳裁决/实现验收 | P1 |
| M9 | Drawer资源待核验 | 无 | 宽伸缩vs位移取向先裁 | P1 |
| M10 | G-R10十五处清单 | 无 | 逐处一致审查 | P1 |
| M11 | Orchestrator TextFade | 无 | 标题位移淡出逐帧 | P1 |
| M12 | 滚动条/过场待核验 | 无 | X+10参与/350与90重标定 | P1 |

下载PCL2机制也须逐项对账：断点复用/链表合并→DL1；新任务清空缓存→明确禁止；整文件SHA/size/ContentLength/合并校验→DL1；四层重试/429/源熔断→DL2；自适应超时/慢速掐死→DL2/3；动态分裂/碎片下限→DL3/4；30点速度窗/EMA/双层节流→DL3，伪造进度需显式裁决且快照保真；令牌限速/下限衰减→DL3；聚合错误/建议/复制→DL7；双通道状态事件→DL6；文件反向引用/路径去重→DL5；更新五段链（mtime去重/双源指纹/时间+内容大小双门/两级缓存/计数行更新风险提示）→S3.4及Library。以上暂无本轮完整逐项签收，不能照抄参数。

## QA、研究、文档、发布完整矩阵

| 任务 | 实现/资产证据 | 运行证据 | 缺口/下一步 | 优先级 |
|---|---|---|---|---|
| Q-验收 | 四driver及tests | L1–12 | 三层验收；真文件size>0/路径hash/失败不误报成功 | P0 |
| Q-R16 | docs/process/sweep_2.1原矩阵/计划/unread | 无本轮全扫 | IA后全页全钮物理重扫/前后图/图像读审；失败入unread明确路径 | P0 |
| Q-死钮族 | ResumeDeadButton/Browse测试 | L5/L6部分 | Resume真状态/筛选分页Reload三断言物理验 | P0 |
| Q-IA | Navigation/Guard | L6 | 旧七通链退役对照；新游戏→分区→下载库物理链 | P0 |
| Q-价格 | Steam/UI Prices tests | L8 | 混标/缺时效置信failure、双渠道真源与限流标定 | P0 |
| Q-发布门 | props/CHANGELOG/发布脚本 | L9局部 | 当前快照全量连续两轮、warnaserror0/0、桌面启动/ASCII静默安装 | P0 |
| Q-关机 | 计划§8授权链 | 无 | 六门全绿且实际发布后才能关机，目前禁止 | P0 |
| RS-2 | takeover/research资料 | 无当前17项 | Wave2十七项逐一来源时间结果，未复验不称不可行 | P1 |
| RS-3 | calibration_1/2/3、参数表 | 无当前26项全映射 | 逐项当前参数/实测/更短更小比较与README实践卡 | P1 |
| RS-更正 | legacy/research/交接 | 无 | X-Requested-With→429/匿名发布文件→401/requiredtags不存在/索引四处回写 | P1 |
| D-资产 | docs资产 | 无 | 分类清单/头部版本/归档结构/每周对账 | P1 |
| D-HANDOVER | HANDOVER/旧版 | 无 | 归档警示及旧版归档/新主链/8-leader/十五失真逐条消账 | P1 |
| D-批次 | 规格五件套 | 无 | 五份头部状态与版本足迹 | P2 |
| §7讨论门 | docs/process/wave_2.1/*review.md局部 | 无最终一致 | 全范围精简/体感/基本功能终评，局部review不等可交付 | P0 |
| §7版本门 | Directory.Build.props当前**2.0.2** | 静态读取 | 门后2.1.0→CHANGELOG顶条任务来源/commit/证据→tag v2.1.0，检测同步且Velopack同源 | P0 |
| §7交付门 | 发布流程资产 | 无本轮 | 桌面存活/ASCII静默安装/Velopack三资产/release及tag推送/bug员两轮/讨论组一致 | P0 |

## 下一批顺序与可信度纪律

1. 当前已取得最新构建0/0、Downloads全量144/0/1及News18/0、Prices13/0、Library13/0、Community9/0、SteamCommunity14/0、Metadata2/0、Navigation11/0、Core124/0。保留快照与日志，不重复当作未测；补齐未覆盖全族/关联交互，后续新修改再重测，再按发布定义完成连续两轮。Downloads唯一在线INCONCLUSIVE仍需真落盘闭环。
2. 用真实GUI鼠标/键盘走无默认首绑→游戏→工坊真条目/详情/排序→真下载→暂停恢复取消重试→完成文件size/hash与库。记录路径/AppId/条目ID/状态/日志及点击前后截图。网络失败保留为失败或环境门，不能算成功。
3. 在既有模块补原差额：S3.2连接态、S3.5持久离线先缓存后刷新、S3.4角标/周期实测、S3.6关联mod入队；已有30min定时刷新与收藏已读库联动应做物理验收，不重造；价格ToS/三阶/时效/币种CN-US在线。复用现有服务命令队列。
4. 新导航全页全次级按钮sweep、双主题、球体两态、动画录屏逐帧和客观图审。读图提示词含“真实地客观地判断美观性；写出改进方向”。几何辅助不能代真实效果。
5. 闭环所有P1/参数/裁决，再完整两轮+三原则终评+文档；门后版本/Velopack/发布/tag；发布和六门均完成后才允许关机。

全量须含Core、Steam（明确在线结果）、Downloads、Ui所有族及News/Prices/Library/配置和关联交互；七族不是全量。timeout/demo标题/错误落盘路径/空匹配/未展开Theory不得PASS；方法return、ENV-DOWNGRADE、SKIP_ONLINE单列降级。新测试限Fact/Theory+InlineData，守护不得复制产品常量，颜色扫描含.cs。串行构建防obj交叉污染。反射driver全绿仍不等物理GUI验收。

## 明确暂缓、可选与非目标

- 明确2.2：价格历史图表、降价提醒、reduced-motion；游戏详情覆盖层属搁置。C4/C6可选、S7评估，须记录决定，不虚报完成。
- 明确不做：多区服比价表/抓SteamDB；steamcmd链限速无损暂停/小图进Router或分段并发/下载域图片缓存/队列优先级插队。**S3.5新闻缓存是必须项**，不能借下载域图片缓存非目标排除。
- CommunityToolkit.Mvvm无需求不动；demo tracked删除保持待用户；Steam Web API key不申请；LLM只做在线兼容接口和用户自填，不预置密钥。
- M2/M7/M8/M9、进度曲线、R15布局、涨跌配色是待裁决，不可擅称2.2。历史代理失败不构成不可行证据。

本矩阵覆盖原计划所有显式C/S/SN/DL/G/M/Q/RS/D编号及发布门。“缺本轮证据”不等于没有代码，也不允许削减范围。
