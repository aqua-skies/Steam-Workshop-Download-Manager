# SWDM 2.1 · 系统小功能域（sysfeat）· 领域接手报告与 2.1 开发计划草案

> 生成：2026-10-08 23:30 · 作者：sysfeat-lead（次级 leader · 系统小功能域）· 上级：captain(lead)
> 状态：**只规划不写代码**。本轮零产品代码/测试改动、零 git commit。写入文件=本报告 + raw 两份 wave-1 盘点报告。
> 交付物：①《领域接手报告》（§二）②《2.1 开发计划草案》（§三，任务拆分含验收判据+验证方式+跨域依赖）③ R12 专项设计（§五）④ 跨域接口契约草案（§六，交 captain 转发）。
> 附录（全文证据）：`swdm2/docs/process/takeover_2.1/raw/sysfeat_wave1_A.md`（ViewModel 层，11 VM+13 测试 ~71 测）· `raw/sysfeat_wave1_B.md`（服务层+Boot/AppHost，18 文件 2291 行+10 测试 37 测）。所有结论附 `文件#行号`，本文引用处不再重复证据，以 raw 报告为准。
> 口径纠正（captain/core-lead/dlk 已确认）：Core 结果类型=双参 `Result<T,TErr>`；AsyncCache TTL=逐调用参数（非固定 300s）；ResumeAsync 契约见 §六·4。
> 版本记录：v0.2 2026-10-08 23:4x 补齐 S0.1 ConfigStore 设计 / 装配断链族扩至四客户端 / HttpDirect 条目（captain 派补，sysfeat-leader 会话因 460k token 门饱和由全新上下文 agent 执行）。

---

## 一、领域范围与团队

- **领域路径**：`swdm2/src/Swdm2.App/{ViewModels/**, Configuration/**, Updates/**, Logging/**, Session/**, Games/**, Library/**, Community/**, Connectivity/**, Boot/AppHost.cs}` + `swdm2/tests/Swdm2.UiTests/` 下 {Browse/, ModDetail/, Settings/, Downloads/, GameSelect/, Library/, Feature/(部分), Updates/, Connectivity/, Logging/}。
- **禁碰边界**：App/{Ui,Views,Chrome,Navigation}（gui 域）、Swdm2.Steam、Swdm2.Downloads、Swdm2.Core、tests 其余子目录（qa 域）、docs/（docs 域）。
- **团队**（任命后第一时间上报 captain）：
  - subagent-A（id `75b8bb76-352d-4a0e-8774-5202e3e52223`）= ViewModel 层：MainShell/Browse/ModDetail/Downloads+Row/GameSelect/SphereHome/GameAliasTable/RelayCommand/ViewModelBase + Browse/ModDetail/Downloads/GameSelect/Feature(DownloadRowExperience) 测试
  - subagent-B（id `93e95e2b-4e0e-4235-825e-1a7a97d6f31d`）= 服务层+DI 装配：Boot/AppHost、Configuration、Updates、Logging、Session、Games、Library、Community、Connectivity + Settings/Library/ConnectivityBar VM + Settings/Library/Updates/Connectivity/Logging/Feature(StatusBarConnectivity·SteamGuardDialog) 测试
  - 子域不重叠已兑现；本机机制限制（subagent 不可寻址，"active teammate not found" 已 A/B 双验证）：subagent 间交流退化为 sysfeat-lead 中转；增量指令只能 wave 回收后新开。
- **环境纪律**（本轮遵守并延续至 2.1）：命令一律 `cmd /c ... > out.txt 2>&1`（PS 级 `>` 会写 UTF-16 致 read 判 binary）；超时 ≤120000ms；测试 `cd swdm2; dotnet run --project tests/UiTestsDriver`（沙箱唯一口径）；夜间只跑逻辑类禁 FlaUI/UIA；构建串行化（qa 复测/构建门窗口优先，sysfeat 构建基线已由 B 的 0-0+qa 双跑门双证）。

---

## 二、领域接手报告

### 2.1 文件清单与职责（汇总）

**ViewModels/（A 域 11 文件）**：MainShellViewModel(261 行，主壳 7 页 VM+8 导航命令+Browse 真源装配+详情下载回调)、WorkshopBrowsePageViewModel(436，筛选链/排序/分页/真源加载/顶栏当前游戏)、WorkshopBrowseItem(106，不可变 record+FromEntries+SampleData 测试共用)、ModDetailPageViewModel(443，API→社区回退→评论链+字段来源标注+冲突检测+下载入队)、DownloadsPageViewModel(229，行注册/类别树/Q 列/三档通知/完成弹窗)、DownloadTaskRowViewModel(202，七态映射+进度六字段+行级四命令)、GameSelectPageViewModel(221，防抖 350ms+在途取消+回车挂起幂等)、SphereHomePageViewModel(139，瓦片+默认游戏卡四槽位+开始/下载mod 直通)、GameAliasTable(107，归一化+27 款别名表+两级匹配)、RelayCommand(33)、ViewModelBase(26)。

**服务层（B 域 14 文件+3 VM）**：AppHost(150，装配根+5 静态 getter)、SwdmConfiguration(40)、IUpdateManager(34)/UpdateService(182，9 态状态机)/VelopackUpdateManager(68)/NullUpdateManager(22)、SwdmLogging(39)/RedactingTextFormatter(85)、WpfSteamGuardPrompter(46)、DefaultGameService(105，绑定默认游戏 JSON 读写+Changed 即时通知)、ILibraryScanner(13)/LocalLibraryScanner(78)、CommunityCommentParser(169)/CommunityCommentSource(95)、ConnectivityStateService(128，端点探测+代理切换)、SettingsPageViewModel(431)、LibraryPageViewModel(328)、ConnectivityBarViewModel(179)。

### 2.2 现状：装配与接线真相

1. **AppHost 无 DI 容器**（类注释#26-31 自述"手工组装下载链，D5 切 Generic Host 时重构"）：全手工 App 级单例+静态字段，无 AddSingleton/Transient。**交接报告"DI 装配"措辞不准确，"同一 PathService 实例贯穿"=一致**（AppHost#69 `PathService.Detect()` 单点→SteamCmdDeployer#80→MainShell#120→Library/Settings/Browse 分发）。CurrentGameContext 等 2.1 新服务应照 ConnectivityStateService#76-77 模式线性注册。
2. **真源接线现状**：Browse 真源=CommunityWorkshopBrowseSource（MainShell#226，默认 L4D2=550）+空起步（#119/#142）；ModDetail=API→社区整体回退（#229-243）+字段级回退（#260-288）+双失败合计 ErrorMessage（#226/#232）；DefaultGameService t64 即时响应=INotifyPropertyChanged+Load/Bind，三 VM 订阅（Browse#334-347/Sphere#176-197/Settings 命令式#327-328）。
3. **双目录设计**：数据根 %APPDATA%\SWDM（PathService#16/27 单常量）× exe 位 %LOCALAPPDATA%\Swdm2\current（Velopack，App.xaml.cs#19）——两个正交机制，AppHost 只装数据侧，非分叉。
4. **启动流程**：App.xaml.cs OnStartup=VelopackApp.Build().Run()#19→AppHost.Start()#21→MainWindow；OnExit=StopAsync#28（顺序 Dispose scheduler→queue→bus→shell→connectivity）。
5. **测试覆盖**：A 71 测 + B 37 测 = **108 测**；零测试文件=AppHost/SwdmConfiguration/SwdmLogging.CreateLogger/CommunityCommentSource/WpfSteamGuardPrompter/LocalLibraryScanner 真实路径/NullUpdateManager。

### 2.3 交接声明逐条核对（汇总表）

| 声明 | 结论 | 一句话证据 |
|---|---|---|
| MainShell 导航+真源接线 | 一致 | 8 导航命令#151-210+CommunityWorkshopBrowseSource#226 |
| SampleData 两处已删 | 一致+受控残留 | 两处删除属实；SampleData 方法保留（测试共用）+ModDetail 示例兜底有 IsSampleMode 标注 |
| ModDetail TryLoadAsync 真实化（t63） | 一致 | #364-369+MainShell#250-255 |
| EnrichDetailAsync 社区回退+双失败合计（t70） | 一致 | #229-243/#232 双源错误合计 |
| Browse 真源 30 条目（t68） | 一致（口径来自 Steam 域注释，非 VM 域可独立核验） | PageSize=50 请求#201，实得 30=社区 HTML 每页 30 |
| 顶栏快切游戏（t67） | **部分一致（断点）** | 按钮接线有效，但 GameSelect 确认不 Bind→切换后当前游戏不变 |
| StartGame→steam://run（t67） | 一致 | MainShell#181-194+SphereHome#70-72 |
| Downloads/Row 入队契约+IDM 行为 | **部分一致（Resume 活死钮）** | 七态+六字段+Q 列齐全；Row#116-117 文字降级 vs 下游 ResumeAsync 已存在 |
| GameSelect+GameAliasTable | 一致（设计断点：选游戏不写回默认游戏） | Bind 唯一调用点=SettingsPageVM#324 |
| 死钮修复 ViewModelBase 侧（9df149e） | **不符（声明 vs 实现矛盾）** | git diff证实该 commit 仅加未用 using#2，RaisePropertyChanged#24-25 不含 InvalidateRequerySuggested |
| DefaultGameService 即时响应（t64） | 一致 | #19-21+#29/#40+DefaultGameTests#73-91 |
| SettingsPageVM OneWay 只读（bdaa9c8） | 一致 | git diff 逐字核实（v2.0.0 APPCRASH 根因修复） |
| UpdateService/Velopack/Null 链路 | 一致 | 9 态状态机+Velopack 包装+两用（桩+降级） |
| LocalLibraryScanner | 一致+断链（ItemLastUpdatedUtc 从不产出，t59 声明空转） | content/数字/数字→ModLibraryEntry |
| ConnectivityStateService+BarVM | 一致 | 五态 Reachability+代理切换重建工厂+双事件 |
| SwdmLogging+RedactingTextFormatter | **部分一致（管道未装配）** | CreateLogger 全树零生产调用→RedactingTextFormatter 生产不可达 |
| WpfSteamGuardPrompter | 一致 | TCS+Dispatcher 模态+SWDM2_TEST_2FA 桩门 |
| CommunitySource 装配 | **不符（断链）** | AppHost#114 未传 connectivity/throttler/breaker→可达门恒通+无节流+无熔断，与类契约矛盾 |

**合计 18 条：12 一致 / 3 部分一致 / 2 不符 / 1 口径存疑（30 条目）**。构建基线 0-0 双证（B 的 Debug 增量 2.63s + qa clean Release 双跑 0-0）。

### 2.4 健康度·遗留·技术债（按优先级）

**P0（latent bug，阻塞 2.1 IA/R12）**：
1. **配置互擦**：DefaultGameService.WriteConfigured 全量重写仅 DefaultGame 节（#88-92）vs SettingsPageVM.SaveAsync 全量重写仅 Steam+Appearance 节（#360-375），二者不 merge→SelectGame→Save 交错=DefaultGame 重启抹除（主页回空态）；Save→SelectGame=代理/主题回默认。运行时不爆炸但**重启丢数据**，零测试覆盖。
2. **CommunityCommentSource 装配断链**（AppHost#114）：可达门恒通+无节流+无熔断（自身契约#14-18 全失效）。同模式疑点 CommunityPageSource（Steam 域 AppHost#113）转 steam-net 核对。
3. **SwdmLogging.CreateLogger 生产零调用**：Serilog 管道未挂载=**A 报告"7 处吞诊断 catch 无日志通道"的根因**（A/B 交叉印证）。

**P1（半接线/声明矛盾）**：
4. ViewModelBase 无 CanExecuteChanged 传播（9df149e 声明 vs 实现矛盾）→ Browse 分页/过滤+ModDetail Reload 命令存在停初始禁用态风险（t62 GoBack 死钮同根族）。
5. Resume 活死钮（Row#116-117 文字降级 vs DownloadScheduler.ResumeAsync#72 已存在，注释过时自称"下游未提供"）。
6. DefaultGameService 三处静默 catch（#59-62 配置读失败与"未绑定"不可区分 / #80 死代码区残留 / #94-97 配置写失败静默无重试）。
7. IA 断点：GameSelect 确认流不 Bind 默认游戏（MainShell#110 只导航）→顶栏快切换游戏后文本不变。

**P2（清理项）**：
8. 死代码：DownloadTaskRowViewModel.MarshalToUi（#193-201）零调用；DefaultGameService.WriteConfigured 死区（#68-78，payload 字典构建后从未被读，#76 两分支同值半成品）；ViewModelBase#2 未用 import（warnaserror 潜在风险）；SwdmConfiguration.ConfigureSwdmOptions 零调用（Generic Host 预留）。
9. VM→View 耦合：ModDetailPageVM 暴露 System.Windows.Visibility（#148-153）、DownloadsPageVM 构造 ShowDialog DownloadCompleteDialog（#157-162）。
10. 过时注释×3：Row#108-110（自称下游未提供 ResumeAsync）、WorkshopBrowsePage.xaml.cs#13（自称设计时合成千项=实际空起步）、Steam 域 IWorkshopBrowseSource.cs#9（自称生产走 StoreSearch）。
11. 性能观察点：DownloadsPageVM.OnSnapshotAsync 每快照重算 QueueText 全表 O(n)；手工装配 vs DI 混合（MainShellVM 内 new 四服务#116/#205-207/#226）；async void 命令模式（Browse#323/ModDetail#195/GameSelect#92 未观测异常）。

**健康度总评**：结构清晰（record 不可变+Result<T,TErr> 主链路+诚实降级纪律贯穿）；108 测覆盖厚（1.x 学费对策+t63/t64/t67/t68/t70 验收点全覆盖）；债集中在异常消费层（吞诊断无日志）、配置层（互擦）、两处半接线（CanExecute 传播、Resume 降级）与三处死代码。

---

## 三、系统小功能域 2.1 开发计划草案

**排序原则**：IA 重构为头号项（captain 指令）；P0 债务前置（IA/R12 依赖可靠持久化与可达门）；新闻/价格 VM 族为分区 VM 族成员随 IA 落地；所有任务遵守按键与设计有效性纪律（真实有效+用户端测试）+计划先行+经验复验+设计对照+迭代交付四要素。

**通用验证方式**（所有任务）：①逻辑层测试 UiTestsDriver（`cd swdm2; dotnet run --project tests/UiTestsDriver`，cmd /c 重定向）；②桌面 FlaUI 白天交互桌面跑（真实鼠标/键盘=最终证据，沙箱 InvokePattern 仅中间口径）；③全量回归（Core 72/Downloads 84/Steam 174/Ui 161 基线，含关联交互）；④构建 `dotnet build Swdm2.sln -warnaserror` 0-0；⑤串行化：构建/复测排 qa 域窗口。

### S0 前置修债（第一波，阻塞 S1/S2/S3）

**S0.1 配置统一单写者（ConfigStore 详细设计）**
> ✅ 2026-10-09 波次 1 执行者完成（构建 0 错 0 警告；UiTestsDriver 9+6 守护绿：DefaultGameGames 交错×3+重启全节存活+写失败可见 9/9，ConfigStoreTests merge/原子/失败传播 6/6；返回 Result&lt;Unit,ConfigError&gt; 双参口径）。
> ✅ **2026-10-10 23:5x B4 结案（8 条 FAIL-SHOT=环境假阳性族，B2 旧根因"写阶段不抛"推翻作废）**：test_b2.txt 的 8 FAIL=B2 跑 UiTests 未做 SP-3 TMP/TEMP 重定向→系统 %TEMP% 被沙箱 ERROR_ACCESS_DENIED 拒（.NET UnauthorizedAccessException；Unreadable=级联 DirectoryNotFound；D9=tempRoot CreateDirectory 被拒）。根因在测试口径层非产品层：ConfigStore.cs:96-136 UpdateSection 静态+运行时双核实**零产品缺陷**（tmp 原子写+WriteFailed 显式返回忠实契约），+BrowseRealSource 第 8 条=网络环境假阳性（ENV-DOWNGRADE 合法降级 PASS，steamcommunity 需 7897 代理，真源真绿待白天窗口复验=待复验）。修复=产品码零改+新增 tests\Swdm2.UiTests\TestScratch.cs（SP-3 重定向口径固化进代码：env SWDM2_TEST_TMP→工作区 .dtmp\ui-scratch，.gitignore 已覆盖）+三处 scratch 引用改（ConfigStoreTests.cs:25-29/WorkshopBrowseD9Tests.cs:68/RedactingTextFormatterTests.cs:73），断言零弱化。双门=b4_build.txt 0-0(11 项目）+自然口径（无人工重定向）ConfigStore 6/6+Redacting 4/4+D9 5/5 全绿+全量 Ui 门止 L198/255 其前全 PASS（冒烟/旅程族夜间 degraded=既定白天窗口，非回归）。B3 正名：B3 死前已留 swdm2\test_b3_cfg.txt 6/6 PASS（带重定向），零成果=误判（判死亡须穷尽全部痕迹）。详见 b4_sysfeat_failshot.md。后续新 scratch 依赖测试一律用 TestScratch.NewDir，禁直用 Path.GetTempPath()。
- **captain 已定向 23:1x：采方案 B=统一单写者 merge 语义（抽 ConfigStore 服务承载所有 config.json 写入）；本轮只规划不实现。**
- 落点：`src/Swdm2.App/Configuration/` 新增 ConfigStore；AppHost.Start 装配（对齐 ConnectivityStateService#76-77 注册惯例，App 级单例线性注册）。
- 接口：`Result UpdateSection<T>(string sectionKey, T section)` = 读全量 config.json → 节级 merge（仅替换指定节，其余节原样保留）→ 临时文件原子写（先写 `.tmp` 再 Move 覆盖目标，防半写损坏）；`T? ReadSection<T>(string sectionKey)` 读指定节。
- 写失败显式传播：UpdateSection 以 Result 错误态返回（修 DefaultGameService#94-97 配置写失败静默无重试的吞诊断）。
- 迁移：DefaultGameService.WriteConfigured（#88-92）与 SettingsPageVM.SaveAsync（#360-375）双双改调 UpdateSection 落各自节（DefaultGame / Steam+Appearance）；删除旧全量重写死区（#68-78，payload 字典构建后从未被读）。
- 守护测试计划（现状零覆盖）：交错序列 SelectGame↔Save ×3（Bind→Save / Save→Bind / 任意顺序三次交替）+ 写盘后重启校验各节存活；补写失败注入用例（错误可见、与"未绑定"可区分）。
- 验收判据：交错序列重启后配置全节存活（DefaultGame+Steam+Appearance）；守护测试全绿（≥4 例交错 + 重启校验 + 写失败传播）；写失败对调用方可见（错误信号或重试，不再静默）。
- 验证方式：逻辑层测试（DefaultGameTests 扩充）+ 真机重启验证（用户机或白天桌面）。
- 跨域依赖：无（两写者均我域）。

**S0.2 装配断链族修复（范围=四客户端；与 §六·2 合并升级，证据来自 steam-net 域交叉核对 23:3x-23:4x）**
> ✅ 2026-10-09 波次 1 执行者完成（构建 0 错 0 警告；四客户端生产路径注入非 null——AppHost#112-114 三客户端+MainShellVM#206 StoreSearchClient 经 AppHost.SharedThrottler/SharedCircuitBreaker/SharedConnectivityGate；CommunityCommentSource补齐 7/7 守护=可达门/熔断/节流/429/403/解析链；AppHost#116-117 过时注释已纠正；steam-net 域 ctor 收紧前置门解除）。
- 证据（steam-net 域交叉核对确认）：四客户端的 throttler/breaker 均未注入——StoreSearchClient（MainShellViewModel.cs:206 `new StoreSearchClient(AppHost.HttpFactory)`）+ SteamWebApiClient（AppHost#112）+ CommunityPageSource（AppHost#113）+ CommunityCommentSource（AppHost#114）；四者 ctor 可选参数全默认 null → 静默失效=可达门恒通/无节流/无熔断。
- 注释与事实矛盾：AppHost.cs:116-117 注释声称"指纹头+Api 节流桶+熔断全在 apiClient 内"，但 CircuitBreaker#78 / connectivity#76 实例同文件已存在=非无件可装；纠正该过时注释列入本任务（并宗 §二·2.4 P2·10 过时注释清单）。
- 修复归属：AppHost 补依赖注入属 **sysfeat 域 2.1**（同一装配点族，一次覆盖四客户端）；契约侧"ctor 可选参数收紧为必填"归 **steam-net 域**（§六·2）。
- 边界（不进 sysfeat 域）：Resilience 无重试/退避 + SteamOptions.Backoff 死配置 + 429 Retry-After 零解析 = steam-net 域 2.1 补齐项。
- 验收判据：断链时可达门恒 true 行为消失（IConnectivityState.Unreachable 时 IsCommunityReachable=false）；节流/熔断器按类契约生效（四客户端）；四客户端全路径零测试补齐（可达门/节流/熔断）。
- 验证方式：逻辑层测试 + 核对装配时序（connectivity 创建于#76 早于#112-114，就绪成立）。
- 跨域依赖：steam-net 域 ctor 可选参数收紧必填（契约侧）；原 CommunityPageSource 同模式疑点已由交叉核对确认并并入本任务。

**S0.3 Serilog 管道挂载（日志可观测性）**
- 内容：AppHost.Start 挂载 SwdmLogging.CreateLogger(paths)（当前零调用）；A 域 7 处吞诊断 catch 接日志通道（保留各自诚实降级文案，仅补诊断）；与 UpdateService/LibraryPageVM 显式 Error 态互补不冲突。
- 验收判据：启动后 %APPDATA%\SWDM 日志按天滚动+脱敏（RedactingTextFormatterTests 管道口径已覆盖）；7 处 catch 各有日志输出且用户文案不变。
- 跨域依赖：core 域 ILogger 注入方案（**契约草稿 §六·3**）。

### S1 IA 重构（头号项 · 支柱①）

**S1.1 CurrentGameContext 会话上下文（演进自 DefaultGameService）**
- 内容：DefaultGameService（t64 即时响应机制=通知底座）演进为 CurrentGameContext：App 级会话单例（照 ConnectivityStateService#76-77 注册于 AppHost.Start），Current 属性+切换事件+持久化（默认游戏=上次选中的当前游戏，走 S0.1 统一写者落 DefaultGame 节）。
- 验收判据：切换游戏时所有订阅方（Browse/Sphere/Settings/分区 VM 族）按契约重建/刷新；持久化=重启恢复上次游戏（交错序列存活=S0.1 验收）；DefaultGameService 三处静默 catch 治理（损坏配置与未配置可区分）。
- 验证方式：DefaultGameTests 扩展（切换广播+持久化+损坏文件降级）+UiTestsDriver+桌面实测切换响应。
- 跨域依赖：core 会话原语（core 域支柱①分工，**契约草稿 §六·1**）。

**S1.2 GameSelect 确认即 Bind（修 A 实锤断点）**
- 内容：MainShell#110 confirm 流补 Bind（Bind 当前唯一调用点 SettingsPageVM#324 的语义合并到确认流）；启动=选一款游戏（无默认游戏时引导选游戏）。
- 验收判据：Browse 顶栏快切游戏→选完→CurrentGameText 与全分区刷新（当前断点=文本不变）；启动无默认游戏→引导路径可达。
- 验证方式：BrowseRealSourceVMTests/D9Tests 扩展+桌面真实点击旅程。

**S1.3 分区 VM 族（GameId 参数化）**
- 内容：Browse/News/Price 三分区 VM 订阅 CurrentGameContext（复用 Browse 顶栏订阅链 VM#331-347），切换时分区重建/缓存失效/在途取消（契约对齐 gui C 研究=**返回栈区域语义+分区缓存失效与在途取消**）；分区=游戏主页 L1 内 tabs（gui 域壳），不进全局导航（M2/M3）；全局区=下载/库/设置常驻（M4）。
- 验收判据：切游戏=分区清空重载+在途请求取消+返回栈分区语义正确（清分区栈保全局栈）；Browse 加载入口 LoadFromSourceAsync 参数化 appId（当前硬编码 550 MainShell#225）。
- 跨域依赖：gui 域壳与分区导航（构造点 MainShellViewModel 新增 VM 分发=A 域配合）；单 NavigationService+GameId 参数化页（gui WPF 线索）。

### S2 R12 默认游戏卡（IA 的首个消费面 · captain 紧急指令）

**S2.1 两态状态机（有/无默认游戏）+ 守护测试**
- 内容：SphereHomePageViewModel 现有默认游戏卡四槽位（#66-73/#104-138）演进为正式两态状态机：有默认游戏=①图标(名上方)②游戏名③开始按钮④下载mod 通道；无默认游戏="无默认游戏，前往设置"空态+动作；状态源=CurrentGameContext（S1.1）。
- 验收判据：两态切换（Bind/解绑/切换游戏）即时刷新；空态文案精确匹配用户原文"无默认游戏，前往设置"；守护测试=两态各自 ≥3 例（显示/命令可用性/即时响应）。
- 验证方式：逻辑层测试+桌面真实点击（按键有效性纪律落点）。
- 跨域依赖：gui 域卡片视觉契约（**§五 专项+契约草稿 §六·5**）。

**S2.2 "开始"按钮**：复用 t67 steam://run/{appid}（MainShell#181-194 现成）；canExecute=已绑定默认游戏（SphereHome#70-72 现状保留=禁用非死钮）；启动失败接 S0.3 日志通道（当前#190-193 全静默）。
**S2.3 "下载mod"通道**：=当前游戏→工坊浏览页路由（与 S1.3 IA"选游戏→分区"合并设计，单一路由契约不重复造轮子）；DownloadModCommand（SphereHome#73）路由改为携带 gameId 的分区导航。
**S2.4 空态动作**："前往设置"=导航 SettingsPage（现有 NavigateSettings 命令），按钮真实有效。

### S3 新闻模块（支柱①分区成员+内容筹码）

**S3.1 NewsItem record + NewsPageViewModel**
- 内容：平铺 ViewModels/ 根目录（与 Browse 并列）；NewsItem record 照 WorkshopBrowseItem（FromEntries 工厂+未解析字段诚实 0/空）；列表 VM 照 Browse 加载状态机（IsLoading 防重入+ErrorMessage/HasError 双属性，**HasError 显式 RaisePropertyChanged 是 t68 横幅不现的修复经验必抄**）；首屏 20 条+"加载更多"不无限滚动（gui C 研究+NN/g 有界流）；搜索复用 GameSelect 防抖 350ms+CTS 在途取消。
- 验收判据：加载/失败/空/内容四态+错误横幅显示；分页"加载更多"真触发远端续页（Browse 现状=本地切片，新闻改远端）；真源失败双通道合计错误文案（照 ModDetail 双失败合计）。

**S3.2 NewsService（AppHost 注册）**
- 内容：AppHost.Start 线性新增（对齐 ConnectivityStateService 模式），**勿在 VM 内自建（吸取 UpdateService 在 SettingsPageVM#285 自建教训）**；依赖=SteamHttpClientFactory+**IConnectivityState 可达门（务必传入，吸取 CommunityCommentSource 断链教训）**+节流桶+CurrentGameContext（appid 键）；appsettings.json 新增"News"节+PathService 新增 NewsCacheDirectory（对齐 LogDirectory 模式）；API 以 AppId 参数化（per-game 缓存键含 AppId）。
- 数据源=ISteamNews/GetNewsForApp 主通道+store RSS 降级（research 实测匿名 200，零账号零 key）。
- 跨域依赖：INewsSource 契约放 Steam 域照 IWorkshopBrowseSource（**契约草稿 §六·2**）。

**S3.3 收藏/已读**：gid 稳定主键+本地态（两态+持久化+订阅广播照 DefaultGameService 模板）；存 config.json `News.Favorites` 独立节（收=全局集合带来源游戏标签 gui C 研究），**依赖 S0.1 统一写者**；库扫描体系不承担收藏（概念边界：扫描器=文件系统真相映射）。
**S3.4 更新提醒**：复用 LibraryPageVM 更新检查链（角标 UpdateCount/HasUpdates+非阻塞 Hint+失败诚实+"检查只刷新不自动行动"1.x 学费）**而非被动 UpdateService（无定时器无广播）**；轮询间隔 15-30min 起评先问"能否更长"再实测（research 参数表我域项）；三档通知"有更新"级（D11）。
**S3.5 离线缓存回落**：启动先显缓存再后台刷新（PCL2 模式：内容哈希变化才刷 UI）；IAsyncCache 引入（App 层当前零引用），TTL 10min 起步白天实测命中率/新鲜度收敛（不照搬任何既有值=经验复验纪律）。
**S3.6 新闻→关联 mod 一键下载**：入队契约四件套现成复用（EnqueueAsync(DownloadTask)+行注册 RegisterRow+navigateToDownloads+downloadTaskFactory 委托照 MainShell#122-133）；新闻条目 record 携带 AppId（=关联键，research 实证 appid 同时是新闻键与工坊关联键）；patchnotes 标签新闻触发 mod 更新检查入口（D5 最小版）。

### S4 价格 VM 族（支柱②分区成员）

**S4.1 字段来源诚实标注（VM 侧责任）**：来源枚举（ITAD/LLM）+时效（数据时间戳）+置信三级（ITAD 实证=高/LLM 结构化=中/LLM 自由文本=低，视觉权重=证据强度，gui C 契约）；价格卡字段=原价划线+现价+折扣%+史低徽章 H/N/S（ITAD flag→转换器，P1/P2）；双渠道字段分立不覆盖（P6：LLM 只叠加独立标注不覆盖 ITAD 同名字段）。
**S4.2 ITAD ToS 四约束落实**：①价格分区可见"数据来自 IsThereAnyDeal"标注/链接；②ITAD 值原样存不改（含 affiliate URL tag/价格）；③允许自有源扩充=LLM 合规依据但独立标注；④不构成对 ITAD 的竞争（mod 下载器定位安全）。
- 跨域依赖：ITAD/LLM 数据源契约=steam-net+research（**契约草稿 §六·2**）；呈现=gui 域。
- 弯路（不采纳）：多区服比价表（P5 去）、降价提醒 OAuth（P4 缓 2.2）、价格历史折线图（搁置）。

### S5 Resume 活死钮接线（开发期，dlk-resume 契约卡已入册）

- 内容（**A 域执行**——DownloadTaskRowViewModel 属 A 子域，B 已澄清边界）：OnResume#116-117 改调 `scheduler.ResumeAsync(Id)`（照 RetryCommand#112 FireAndForget 模式）；按钮点亮严格按 State==Paused 判（不利用守卫 Preparing 偏差）；删过时注释 Row#108-110。
- 双侧配合：dl-kernel 补发 Paused→Downloading 总线事件（调度器无 _bus，当前行级 UI 不立即翻转=按键有效性纪律落点，**单接线不够**）。
- 跨域债（dl-kernel）：守卫 Preparing 双转+槽泄漏缺陷候选确认；id 不存在/终态/满槽/ct 取消/OCE 分叉+RetryAsync 零测试补齐。
- 验收判据：Paused 点 Resume→状态真实翻转+行级 UI 即时更新（总线事件）+失败文本在 ProgressSnapshot.Message 可见。

### S6 CanExecuteChanged 传播修复（9df149e 声明落地）

- 内容：ViewModelBase.RaisePropertyChanged 加 InvalidateRequerySuggested（或等价机制）使 9df149e commit 声明与实现一致；删未用 using#2。
- 验收判据：Browse NextPage/PrevPage/过滤命令+ModDetail ReloadCommand 在属性变化后 canExecute 即时刷新（不停初始禁用态）；守护测试覆盖属性变化→命令可用性翻转。
- 验证方式：逻辑层测试（CanExecuteChanged 传播缺口补测）+qa R16 按钮扫描增测 UI 绑定刷新（**契约草稿 §六·6**）。

### S7 工程清理（评估纳入，随相关任务捎带）

死代码清理（MarshalToUi#193-201 / WriteConfigured 死区#68-78 / ConfigureSwdmOptions 评估保留=Generic Host 预留）；过时注释×3 修正；VM→View 耦合两项（Visibility 暴露转 bool+事件、ShowDialog 转 View 侧弹窗，需 gui 配合=**契约草稿 §六·5**）；手工装配统一（四服务挪 AppHost，随 S3.2 一并）。

---

## 四、参数待重标定（我域归属，research 参数表子集）

| 参数 | 既有值/来源 | 复验要求 |
|---|---|---|
| 新闻轮询间隔 | PCL2 10min（不照抄） | 起评 15-30min，先问"能否更长"再实测 |
| 版本字符串上限 | 1000（research B P2） | 实测新闻 title 长度分布后确认 |
| LLM 置信度模型与刷新频率 | research C | 价格 VM 侧，随 S4 落地标定 |
| UI 刷新节流 | 500ms-1s（research B P3） | 实机观感复验 |
| 内容延迟容忍 | 5-30min（research B P10） | 用户预期参考值对齐 |

---

## 五、R12 专项设计（captain 紧急指令要求）

**用户原文**：左侧默认游戏卡=①游戏名 ②游戏图标（名上方）③"开始"选项/按钮 ④"下载mod"快速通道（直达该游戏 mod 选择页）；无默认游戏时显示"无默认游戏，前往设置"。

**VM 设计（sysfeat 侧契约）**：
- 状态机：`DefaultGameCardState { HasGame, NoGame }`，源=CurrentGameContext.Current；切换即时广播（PropertyChanged 复用 t64 机制）。
- 暴露属性：`CardIconUrl`(CDN header，复用 ApplyDefaultGame#104-138 加载逻辑+BitmapImage 构造诚实空 catch)、`CardGameName`、`HasDefaultGame`。
- 命令：`StartGameCommand`（steam://run/{appid}，canExecute=HasGame，失败接日志通道）、`DownloadModCommand`（路由=当前游戏→工坊浏览页，携带 gameId）、`GoToSettingsCommand`（空态"前往设置"，导航 SettingsPage，真实有效）。
- 无默认游戏态：文案精确"无默认游戏，前往设置"；空态动作=GoToSettingsCommand。

**守护测试计划**：
1. 两态各自：显示正确性（图标/名/按钮可见性 vs 空态文案）、命令可用性（HasGame 时开始/下载 enabled，空态仅前往设置 enabled）、即时响应（Bind/解绑/切换游戏三场景刷新，照 DefaultGameTests#73-91）。
2. 交互：开始按钮真实拉起 steam://run（桌面实测口径=白天 FlaUI+真实鼠标，失败路径接日志可见）。
3. 回归：全量回归含关联交互（主页卡→分区→库/下载链路），版本号同步+两轮复测（迭代四要素）。

**与 gui 域接口契约草案**（交 captain 转发）：VM 暴露上述属性+命令；gui 域实现卡片视觉（①图标(名上方)②名③开始④下载mod 四元素布局+空态）；路由契约（下载mod=携带 gameId 的分区导航，与 S1.3 合并单一实现）。

---

## 六、跨域接口契约草案（提交 captain 转发，不直接认领对方任务）

1. **→ core**：CurrentGameContext 会话原语讨论（是否有 core 级会话抽象 vs sysfeat 内 App 级单例）；ILogger 注入方案（S0.3 日志通道）；IAsyncCache 并发语义+TTL 逐调用参数约定（S3.5）；IPathService.NewsCacheDirectory 新增（对齐 LogDirectory 模式）。
2. **→ steam-net**：INewsSource 契约（照 IWorkshopBrowseSource：`Result<IReadOnlyList<NewsItem>,NewsError> FetchAsync(query,ct)`（**更正 2026-10-10**：错误类型=core C1 NewsError 非 SteamError；NewsError.cs:4-7 注释禁复用 SteamError，旧任务书引 SteamError=笔误）；ISteamNews 主通道+store RSS 降级；AL 指纹头到 api.steampowered.com 新路径门控边界复验=research Wave 2）；**装配断链族（原 CommunityCommentSource 同模式疑点，已由 steam-net 域交叉核对 23:3x-23:4x 确认扩至四客户端=StoreSearchClient/SteamWebApiClient/CommunityPageSource/CommunityCommentSource）修复归 sysfeat S0.2（AppHost 装配点族，一次覆盖），steam-net 域侧仅承担契约变更=ctor 可选参数收紧为必填**——**SN-13 收紧前提核实（2026-10-10）**：sysfeat 侧同步点=①MainShellViewModel.cs:232 `new CommunityWorkshopBrowseSource(AppHost.HttpFactory)`（S0.2 未覆盖的唯一生产遗留；AppHost:155/157 已被 B2 迁移）②UiTests CommunityCommentSourceTests.cs 7 处 ctor（L31/44/58/75/149/163/184；L31-75 已具名传 connectivity，L149/163/184 多行 ctor 参数未全见，收紧前需复核）；Steam.Tests 15 处=steam-net 自管。**收紧时间表（sysfeat 侧）**：与 A2（browse 源装配注入 MainShellVM）同批执行，前提=①SN-13 契约草案落地②ConfigStore FAIL-SHOT 修复完成（避免编译期叠加污染）；生产侧装配点一次覆盖；另 steam-net 域 2.1 补齐项（不进 sysfeat 域）：Resilience 重试/退避+SteamOptions.Backoff 激活+429 Retry-After 解析；ITAD/LLM 价格数据源契约（DTO 含 source/time/confidence 三字段）。
3. **→ dl-kernel**：ResumeAsync 契约已入册（VM 接线 A 域+总线事件补发双侧）；如 2.1 需测试可替换=IDownloadScheduler 抽象需求提交；**HttpDirectProvider 条目**：HttpDirectProvider/IHttpDirect 在 App 域全树零引用零装配（grep `HttpDirect|IHttpDirect` 全 App 树 No matches；AppHost#88-93 provider 链无 HttpDirect，证据来自 sysfeat B 装配表）；2.1 新闻/价格小图"轻量单发 HTTP 直下"=**sysfeat 域装配任务**（captain 已批不进 Router 回退链，dl-kernel 提供 provider，sysfeat 侧负责在 AppHost/消费点装配与调用）。
4. **→ gui**：R12 卡片契约（§五）；价格三级降级视觉映射（枚举→视觉权重）；分区导航构造点=MainShellViewModel 新增 NewsPage/Price VM 分发（A 域配合）；返回栈区域语义+分区缓存失效/在途取消契约（gui C 研究对齐）；VM→View 耦合两项重构配合。
5. **→ qa**：R16 按钮扫描增测=Browse 分页/过滤命令 UI 绑定刷新（CanExecuteChanged 传播缺口）+Resume 真实恢复旅程（S5/S6 验收依赖）；新分区页（新闻/价格/默认游戏卡）纳入扫描矩阵。
6. **→ SN-W1（下波立项，蒸汽域牵头；sysfeat 侧两条归类确认 2026-10-10 23:1x）**：①**browse VM 路径 appId 非空保证**=C2/C3（CommunityPageSource browse/detail）上层调用链（sysfeat 侧 WorkshopBrowsePageVM/SphereHome 系）在 AppId 缺省时的行为核实与保证，与 S3.2 契约同族处理（SN-W1 立项时一并核实）；②**R1R2 空处理契约测 sysfeat 侧**=LibraryPageViewModel.cs:201/206"更新候选阶段跳过 AppId 缺省条目"的语义评估（合法显式跳过 vs 需显式标记），入 SN-W1 设计。注：DownloadTask 第三参类型=①条归 dl-kernel（已转）；三条均下波，不阻塞本波 B4 结案/A2 门。

---

## 七、迭代交付四要素落实计划

1. **全量回归**（含新增与关联交互）：Core 72/0+Downloads 84/0+Steam 174/0+Ui 161 基线（qa-lead 23:05 已确认）+新增任务测试；e2e 旅程覆盖 IA 新链（选游戏→分区→新闻/价格→下载），**注意**：IA 重构下现有 e2e 七通链将结构性失效（qa.md §5.3 已预警），2.1 收尾交接章节须重写。
2. **讨论组三原则评审**：精简/用户体感/基本功能——每轮迭代对 S0-S7 任务做删减/改进/添加评估（如 S7 清理项可延后；S3.6 patchnotes 联动按最小版）。
3. **版本号+变更记录**：版本三同步（csproj+CHANGELOG+tag）。
4. **最终交付**：讨论组一致+bug 复测员连续两轮无异常。

---

## 八、R1-R16 对照说明

R12（主页默认游戏卡）已吸收（§五）；R1-R16 全文在 `takeover_2.1/gui.md §4`（gui 域主审计）。sysfeat 侧处理原则：涉及 VM/逻辑的 R 条目由 captain 分发后补入本计划（R12 即此路径）；接口对齐已只读参考 gui.md 差距清单与研究矩阵，不越界审计。

---

## 九、下一步

1. 本报告+raw 两份落盘（已完成）→ 发 captain ≤300 字摘要+关键议题。
2. 等 captain 认可计划（含 S0.1 方案定向 A/B、R12 卡片 gui 契约转发、跨域契约转发）后进入 2.1 开发期（指挥链：方案完成→开始 2.1 开发→完成后自动关机=用户授权）。
3. 开发期任务派单：A 域=S1.2/S1.3/S2/S5/S6 的 VM 侧；B 域=S0.1/S0.2/S0.3/S1.1/S3.2 的服务侧（含 AppHost 注册）；测试随任务派（红绿循环+全量回归四要素）。
