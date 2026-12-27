# SWDM 2.1 · 下载内核域（dl-kernel）· 领域接手报告与 2.1 计划草案

> 生成：2026-10-08 23:25 · 作者：dl-kernel-lead（次级 leader · Swdm2.Downloads 全域）· 上级：captain(lead)
> 状态：**只规划不写代码**。本轮零产品代码/测试改动、零 git、零 commit。唯一写入=本报告；运行产物证据 `swdm2/dlk_baseline_out.txt`、`swdm2/dlk_clean_out.txt`、`swdm2/.dtmp/` 均 untracked 保留。
> 执行：5 名 subagent（dlk-transfer 传输链 / dlk-segments 分段·磁盘·限速·事件 / dlk-resume ResumeAsync 契约核对 / dlk-followup 增量证据 / dlk-cleanrerun 净跑复现），子域互不重叠，全程只读或 captain-sanctioned 复跑。
> 证据强度：A=代码行级实证（file:line）｜B=静态推断（已标注）｜C=待实测（标「待重标定/待复验」）。

---

## 0. 摘要

下载内核域 22 源文件 2132 行（Providers 6/Queue 4/Segments 4/Disk 3/Limiter 1/Events 4）+ 8 测试文件 84 运行时测试。t70 逃逸异常→显式 Failed 治理**已确证**（3 代码点+2 守护测试）。交接报告两处声明偏差：状态机实为 **8 态**（非六态，漏 Preparing/Cancelled）；「84 测」=程序集展开总数（Router 单文件仅 13 例）。基线**双证确认**：qa-lead 23:05 干净串行 84/0 + 本域 TMP 工作区化二重复核 84/0/0（27366ms）；早前沙箱 74/10=9×Temp ACL 假红+1×断言级联，疑似 bug（Chunk_Scheduling_Point_Limiter_Bond）**未复现、按环境噪音结案**。最高危结构性风险=B 级推断：硬 kill 下 ResumeStore 与 OffsetFileWriter 64KB 缓冲字节漂移→零填充空洞且无 final checksum（现有 kill-续传测试仅测 ct 软取消）。域内 9 个参数（含段并发 8、调度槽 2、突发 0.1s、节流 100ms）**全部硬编码 const**、Core DownloadOptions 域内零引用（双真源风险标跨域），calibration_2 自述本地 Kestrel 无判别力→真网络重标定列 2.1 首要。2.1 计划 9 项任务（DL-1～DL-9），核心增量：硬 kill 可靠性、Router 重试退避、限速参数外部化+重标定、小图轻量直下（不进 Router 回退链）、Resume 接线域内配套（调度器状态事件缺失=真正域内缺口）、AppId 队列上下文、文档一致性与测试缺口清零。

---

## 1. 领域范围与边界

- **领域路径**：`swdm2/src/Swdm2.Downloads/**` 全（Providers/Queue/Segments/Disk/Limiter/Events）；测试 `swdm2/tests/Swdm2.Downloads.Tests/**` + `swdm2/tests/DownloadsTestsDriver/**`。
- **禁碰（本轮未开）**：Swdm2.Steam、Swdm2.Core、Swdm2.App、tests/UiTests、docs/research2、docs/design。DownloadOptions 等他域定义值一律标「需跨域对齐」。
- **依赖链**：Core←Steam←Downloads←App（Downloads→Steam 一补线实证：`Swdm2.Downloads.csproj:4-6` 双 ProjectReference 注释「D0.2: provider 链消费 Steam 域」）。
- **执行名单（任命后第一时间报 lead）**：dlk-transfer=c5e6bdf1（Providers+Queue）、dlk-segments=61d69a1f（Segments+Disk+Limiter+Events）、dlk-resume=7e227274（ResumeAsync 契约）、dlk-followup=58073c7a（增量证据）、dlk-cleanrerun=0d69111b（净跑复现）。组织环境注记：本机 `subagent` 工具创建的 worker 运行中不可寻址（send_message 报 not found），增量指令无法中途注入，需 follow-up 委派吸收。

---

## 2. 现状评估（清单与规模）

| 子域 | 源文件 | 关键类型 | 行数 |
|---|---|---|---|
| Providers | IDownloadProvider.cs、DownloadProviderException.cs、HttpDirectProvider.cs、SteamKitCdnProvider.cs、SteamCmdProvider.cs、DownloadProviderRouter.cs | 统一插口+异常载体+HTTP 直链适配+CDN 主 provider+steamcmd 回退 provider+链路由器 | 633 |
| Queue | DownloadStateMachine.cs、IDownloadQueue.cs、DownloadQueue.cs、DownloadScheduler.cs | 8 态转移表+条目、Channel 队列契约/实现、单消费者调度+并发槽 | 365 |
| Segments | SegmentModels.cs、ResumeStore.cs、SegmentPlanner.cs、HttpSegmentDownloader.cs | 请求/续存元数据、断点续传、分段规划、分段执行器 | ~470（dlk-segments 口径） |
| Disk | SparseFileAllocator.cs、VolumeCapabilityProbe.cs、OffsetFileWriter.cs | 稀疏预分配、卷能力探测、并发偏移写 | ~250 |
| Limiter | TokenBucketSpeedLimiter.cs | 令牌桶限速（运行时可调速） | ~70 |
| Events | ProgressSnapshot.cs、IDownloadEventBus.cs、DownloadEventBus.cs、ProgressTracker.cs | 快照、总线契约/实现（EMA/ETA/节流）、采样器 | ~250 |
| **合计** | **22 文件** | | **2132** |

**测试（84 运行时测）**：Providers 25（DownloadProviderRouterTests 13、SteamCmdProviderTests 11、RouterFallbackOnlineIntegrationTests 1）+ Queue 30（DownloadStateMachineTests）+ dlk-segments 域 29（Disk 5、Events 12、Limiter 5、Segments 7）。口径注记：dlk-followup 静态重数=82（58 Fact+24 Theory 内联，grep/glob 超时降级 findstr 口径），与 84 差 2 为工具口径差；**运行时 84 为权威口径**（qa-lead 与本域两次实跑一致）。

---

## 3. 契约与状态机（域契约文档）

### 3.1 DownloadStateMachine：实际 8 态（交接「六态」声明偏差）

枚举 `DownloadStateMachine.cs:10-35`：Pending、Queued、Preparing、Downloading、Paused、Cancelled、Failed、Completed。类注释 L6 自称「七态」亦过期。

| 当前态 | 合法目标 | 证据 |
|---|---|---|
| Pending | Queued, Cancelled | 表 L53 |
| Queued | Preparing, Cancelled | 表 L54 |
| Preparing | Downloading, Cancelled | 表 L55 |
| Downloading | Paused, Completed, Failed, Cancelled | 表 L56-59 |
| Paused | Downloading, Cancelled | 表 L60 |
| Failed | Queued（重试） | 表 L61 |
| Completed | 无（终态） | L65-66 |
| Cancelled | 无（终态） | L65-66 |

不变量：①终态=仅 Completed/Cancelled（IsTerminal L65-66，**不含 Failed**）；②写经 TransitionTo 锁内校验（L108-116）；③入队自动 Pending→Queued（DownloadQueue.cs:33-36）；④终态条目不被消费（scheduler L93-94 单查+L97-101 取槽双查）；⑤执行后仅当仍 Downloading 才覆盖终态（scheduler L122-133，防外部暂停/取消被覆盖）。非法迁移抛 InvalidOperationException 含合法目标列表（L76-81；13 非法组合逐一断言 DownloadStateMachineTests.cs:69-81）。
**文档 bug**：枚举注释 L30 称 Failed「终态」，与转移表 Failed→Queued 边矛盾（1.x 学费：失败任务不可原地直下）。

### 3.2 IDownloadProvider 契约
三方法（IDownloadProvider.cs:18-24）：`ExecuteAsync(entry, ct)→Task<bool>`（true=成功；false/异常=失败，scheduler 转 Failed/Cancelled）；`PauseAsync`/`CancelAsync`。错误传播=DownloadProviderException(SteamError)+IReportLastError.LastError（成功后置 null，DownloadProviderException.cs:31-32），不吞异常铁律在本域遵守（SteamCmdProvider.cs:83-102、SteamKitCdnProvider.cs:59/67、HttpDirectProvider.cs:58 均走 IsOk 检查或显式 catch）。

### 3.3 Router 主/回退链
- 主源 SteamKitCdn→回退 SteamCmd；判定点 L90-92 取主 provider LastError 的 SteamError ∈ RouteToFallback（L22-34：Network/Timeout/Blocked/AuthRequired/CircuitOpen/InvalidChecksum/CorruptAsset+实测增补 RateLimited，L31-33 说明 CM 登录可被节流而 steamcmd 不经 CM）。
- 不可路由类快速失败（L94-95：Cancelled/InvalidConfiguration/NotFound）。测试注释 RouterTests.cs:116 把 RateLimited 仍列「不路由类」=**过期注释**。
- 切换=总线中文消息「provider 已切换：X→Y（原因：…）」（L98-102）+CurrentProviderFor 查询（L42-43）。
- **零重试零退避**：单次回退 L108，失败返 false 由 scheduler 转 Failed；Failed→Queued 仅手动 RetryAsync。
- Pause/Cancel 按当前 provider 转发（L120-128，零测试覆盖）。

### 3.4 调度器方法族契约卡（dlk-resume 产出，供 sysfeat 2.1 接线）

**ResumeAsync**（DownloadScheduler.cs:72-85）：`public async ValueTask<bool> ResumeAsync(DownloadTaskId id, CancellationToken ct = default)`。
- 前置：条目存在+CanTransitionTo(Downloading)（:74-75）；**名义契约=Paused，实际还接受 Preparing**（表 L55/L60 以 Downloading 为目标的态）；非合规态**静默返 false 不抛**（测试 :331）。
- 路径：**Paused→Downloading 直转**（ResumeAsync 自身 TransitionTo :82，不经队列通道、不重走 Queued→Preparing→Downloading）→火忘 RunEntryAsync（:83，:116-117 跳过启动转移）→执行器收口 Completed/Failed/Cancelled。
- 异常：自身不抛业务异常；抛 OCE（等槽取消）与 ObjectDisposedException；**边缘竞态待确认**：守卫时 Preparing 且调度循环先完成转移→:82 Downloading→Downloading 非法转移抛 InvalidOperationException 且**槽泄漏**（RunEntryAsync 未启动，finally L136-140 不触达）。
- 并发/取消：与调度循环共用 SemaphoreSlim(2)；调用方 ct 仅 WaitAsync（:76），**返回后对执行无效**（执行器拿 _cts.Token，:83）；无执行级取消 API。
- **消费方**（给 sysfeat）：`bool ok = await scheduler.ResumeAsync(rowTaskId, ct);` 不需先 GetEntry；状态入口 GetEntry(id).State 或总线 GetLatest(taskId)?.State；true≠完成（完成经 ProgressSnapshot.State==Completed）；失败原因在 ProgressSnapshot.Message。载体=sealed 具体类，**域内无 IDownloadScheduler 抽象**。

**RetryAsync**（:60-66）：前置=**Failed**（Failed→Queued 边），经 RequeueAsync 重走队列全链；**全域零测试**。
**CancelQueued**（:50-57）：同步 bool；直接 TransitionTo(Cancelled)，**只标记不杀执行器**（Downloading/Paused 下执行仍跑完）；测试仅 1 例。
**关键域内缺口**：DownloadScheduler **无 _bus 字段**（总线引用仅在 providers），状态翻转不产生任何总线事件→「点恢复→行立即变下载中」需 2.1 在转移点补发状态事件。

### 3.5 其他契约要点
- **Queue**：无界 Channel（DownloadQueue.cs:15，无背压）；注册表仅 TaskId 索引（L18，无 AppId 维度）；PendingCount（L24-27）用 IsTerminal 过滤→**Failed 被计入「非终态」**，UI 粗计偏高（小缺陷）。
- **Segments**：DestinationPath 由 provider 层组装（HttpDirectProvider.cs:46-47 注入 HttpDownloadRequest；SteamKitCdnProvider.cs:78-91 同型），Segments 域不拥有路径策略；Range/续传语义由 HttpSegmentDownloader 承载。
- **Disk**：稀疏预分配（NTFS）+卷探测+并发偏移写；**exFAT 等不支持卷=全量零填充无提示**（退化路径存在但无用户可见警告）。
- **Limiter**：令牌桶突发=0.1s 量（BurstSeconds L37，类注释误写 1 秒=注释 bug）；运行时可调速（UpdateRate）。
- **Events**：ProgressSnapshot（L22-30）无 AppId；总线 ReportProgressAsync 以 TaskId 为主键；check-then-set（L47-53）**确认非原子**但绝对值快照语义使影响=视觉抖动级（重复帧幂等、乱序≤1 节流窗）。

---

## 4. 与交接报告（HANDOVER_NEXT_AI.md）逐条核对

| 交接声明 | 代码实际 | 判定 |
|---|---|---|
| §7「DownloadStateMachine 六态」 | 实际 8 态（+Preparing/Cancelled），类注释「七态」亦过期 | **偏差** |
| §B2「DownloadProviderRouterTests(84 测)」 | 84=程序集展开总数；Router 单文件 13 例 | **偏差**（口径含混，t70 账本同口径） |
| §7「Router 主/回退逃逸异常→显式 Failed+EnsureAsync IO 异常同报」（t70/62bcc90） | 三代码点确证：DownloadProviderRouter.cs:78-86 与 L106-117（逃逸→总线 Failed 消息+false，注释标注 t70/禁止静默卡死）+SteamCmdProvider.cs:84-95；守护测试 RouterTests.cs:167-197 | **一致** |
| §A1「Result<T> 不吞异常铁律」 | 域内遵守（见 3.2）；残余面=scheduler catch L130-134 转 Failed 但**丢弃异常文本**（状态不卡死、诊断信息丢失） | **一致**（1 处残余） |
| §A「Downloads→Steam 一补线」 | csproj:4-6 双引用+消费点 | **一致** |
| §7「Disk 三件套/ResumeStore 断点续传/TokenBucket/EventBus 进度聚合」 | 全部存在且工作；3 处注释/值矛盾（overlap 注释 32↔常量 16；TokenBucket 注释 1 秒↔0.1 秒；RateLimited 路由注释） | **一致**（文档腐败 3 处） |
| §0.5/§5「Downloads 84/0」 | qa 23:05 干净串行 84/0 + 本域 TMP 化复核 84/0/0（见 §5.1） | **一致**（双证实） |
| §B2「RouterFallbackOnline 夜间熔断说明」 | 双环境门（SWDM2_SKIP_ONLINE=1+ACL 诚实降级 [ONLINE-ACL-FAIL]）按设计触发，未假绿 | **一致** |
| §8「假绿治理：落盘按 ApplicationData+SWDM」 | 本域落盘断言=Directory.GetFiles 逐文件 Length>0（RouterFallbackOnline L122-124），不靠布尔 | **一致** |
| 「队列 AppHost 装配」 | 契约/实现齐；装配点在 App 域（未核，标跨域） | 一致 |

---

## 5. 健康度·遗留问题·技术债

### 5.1 疑似 bug 判定（真假红，已结案）
- **背景**：dlk-transfer 沙箱基线复跑 74/10（13773ms）：9×UnauthorizedAccessException（%LOCALAPPDATA%\Temp 写 ACL 沙箱门）+1×`Limiter.SpeedLimiterTests.Chunk_Scheduling_Point_Limiter_Bond` TrueException「provider 应成功（桩 CDN)」。
- **静态证据**（dlk-followup）：失败链=测试 L126 写 `Path.GetTempPath()` 子目录→产品 `SteamKitCdnProvider.cs:81 CreateDirectory` 抛 UA→L124 catch 包 Network→返 false→L138 断言炸。**失败签名=异常驱动的 ok==false，而非节流/带宽断言（L144/L145）**→强支持 ACL 假红、不支持 limiter 产品 bug（且该测试为顺序 chunk 消费，并发槽死锁场景不成立）。10 失败↔10 个写 temp 测试方法 1:1 映射，19 个非 temp 方法全过（误差=0）。ACL-UA 同族异常为本机已记录实测家史（RouterTests L159-165 注释「模拟 ACL 拒绝」）。
- **净跑复现**（dlk-cleanrerun，锁窗释放后 captain 模板）：TMP/TEMP 工作区化（`swdm2/.dtmp`，pwsh 语义复刻口径，exit=0，27366ms）=**84/0/0**，疑似 bug 与 9×UA 均未复现；[ONLINE-ACL-FAIL] 为诚实降级门（pass）；[VOLUME-PROBE] sparse=True；[D47-CHUNK] 61.0KB/s≤66 预算。.dtmp 条目 +13 证 TMP/TEMP 被构建与测试宿主真实继承。
- **判定=环境噪音结案**（双证：qa-lead 23:05 干净串行 84/0 + 本域二重复核 84/0/0）。产品 bug 嫌疑排除，不入遗留区。结案证据链：`swdm2/dlk_clean_out.txt`+`.dtmp/`。

### 5.2 遗留问题（按风险排序，均待 2.1 处理）

| # | 问题 | 风险 | 证据/状态 |
|---|---|---|---|
| L1 | **硬 kill 续传漂移**：ResumeStore 标 Done 的段字节可能仍在 OffsetFileWriter 64KB FileStream 缓冲未落盘→续传跳过该段→最终文件零填充空洞；全流程无 final checksum（拼接校验仅段起点 16B） | 高（数据正确性，静默损坏） | B 级推断（dlk-segments）；现有 kill-续传测试仅测 ct 软取消；**待实测**：kill 进程级场景复现 |
| L2 | scheduler executor 异常丢文本（catch L130-134 转 Failed 不保留原因） | 中（诊断盲区，t70 同族残余面） | A 级（代码行） |
| L3 | ResumeAsync 竞态槽泄漏（Preparing 瞬态+调度循环竞争→非法转移抛异常+槽不释放） | 中低（边缘并发） | B 级（dlk-resume 静态分析），待复现 |
| L4 | HttpDirectProvider 语义降级：ACL/IO 异常标 SteamError.Network（∈RouteToFallback）→回退 steamcmd 对同一 ACL 路径必然再失败一次，消息失真+浪费部署 | 中（错误可读性/资源浪费） | A 级（HttpDirectProvider.cs:69 + Router.cs:24-34） |
| L5 | PendingCount 把 Failed 计入「非终态」（IsTerminal 不含 Failed），UI 粗计偏高 | 低 | A 级（L65-66+L24-27） |
| L6 | exFAT/不支持稀疏卷=全量零填充无用户可见提示 | 低（磁盘占用惊吓） | A 级（Disk 退化路径） |
| L7 | 无界 Channel 无背压（万级批导入内存无上限） | 低（理论） | A 级（DownloadQueue.cs:15） |
| L8 | ResumeStore.Delete（L57-61）无 try 且调用点未包=残留逃逸点（ACL 场景下上游 L64 先抛） | 低 | A 级 |

### 5.3 技术债（文档+结构）
1. 文档腐败 6 处：状态机「七态」注释、Failed「终态」注释、overlap=32 注释（常量 16）、TokenBucket「1 秒」注释（0.1 秒）、RouterTests RateLimited 路由注释、SteamCmdProvider D4.4 阶段注释（已落地）。
2. Router 零重试零退避（对标 IDM 核心差距，§7.3）。
3. 火忘总线调用 2 处（HttpDirectProvider.cs:52、SteamCmdProvider.cs:133）异常不可观测。
4. SteamCmdProvider 225 行五返回路径六报表点=最复杂文件，但分支逐一有测试，债主要在文档非结构。耦合方向干净（Providers→Queue/Events/Steam/Core 单向，Queue 零外域依赖）。

### 5.4 测试覆盖缺口（零覆盖公共成员）
HttpDirectProvider **整文件零测试**；DownloadScheduler.RetryAsync 零；DownloadQueue.RequeueAsync 零；Router.PauseAsync/CancelAsync 转发零；SteamKitCdnProvider 无独立单测（仅经 RouterTests 沙箱链触及，直链分支/manifest 空文件未覆盖）；ResumeAsync 缺「id 不存在→false、终态→false、满槽竞争、ct 取消→OCE、Preparing 接受」五分叉；EventBus 12 测全顺序无并发覆盖。

---

## 6. 经验复验·待重标定参数总表（owner 视角，与 research.md 总表对齐）

**域内参数（全部硬编码 const/构造注入，DownloadOptions 在 src+tests 零引用→双真源风险标跨域）**：

| 参数 | 当前值 | 位置 | 标定状态 | 2.1 重标定 |
|---|---|---|---|---|
| 段并发上限 | 8 | SegmentPlanner.cs:14 | calibration_2 锁（localhost 无判别力，自述） | **是**，真网络复测；先问「能否更小」4/2 对照 8 |
| 最小段长 | 1MB | SegmentPlanner.cs:17 | 同上 | 是（小文件不分段阈值=小图判据输入，§7.1） |
| 段请求超时 | 30s | HttpSegmentDownloader.cs:44 | **从未独立标定**（D4.8 D 节测的是 ChunkTimeoutMs=5000） | 是 |
| 重叠字节 | 16 | HttpSegmentDownloader.cs:22 | calibration_2 锁（注释矛盾见 §5.3） | 真链复测（IDM 重叠比对校验同族） |
| 调度并发槽 | 2 | DownloadScheduler.cs:16 | 未标定；与 calibration_2「MaxConcurrentDownloads 同向保守 1」有口径张力 | 是，扫 {1,2,3,4}：总完成时间/峰值 ActiveCount/失败率 |
| 限速突发窗 | 0.1s | TokenBucketSpeedLimiter.cs:37 | 未标定 | 是 |
| UI 节流窗 | 100ms | DownloadEventBus.cs:19 | 未标定 | 是（体感观测+竞品 PCL2/IDM 参照） |
| EMA alpha | 0.4 | ProgressTracker.cs:20 | 未标定 | 是（速度曲线平滑度观感） |
| steamcmd 偏差阈值 | ±15% | SteamCmdProvider.cs:30-31 | 未标定 | 是（真链 N≥10 跑 p95 落点，指标=误报率/ETA 失真） |

**跨域参数（本域仅消费侧）**：熔断 5/60s（定义在 Steam 域 Resilience，calibration_1 单出口依据，steamcmd-download bucket）→定义侧重标定交 steam-net-lead，我域报消费侧观测（触发频率+开态跳过任务数）；SteamKit loginTimeoutSeconds（App 装配注入，生产值未在我域可见）；Backoff*（Core 定义，本域零消费，若 DL-2 加重试需接入）。research 表 dl-kernel 行（steamcmd 8min/60s 超时=1.x 实测→2.0 部署链真机复测；并发 2-3+AIMD/连接池隔离）并入本表口径。

**重标定工具评估**：HttpSegmentKestrelTests=验证工具非扫描工具；SpeedLimiterTests.Kestrel_Http_Layer 最接近重标定基座，需放大 payload≥8MiB+参数化挡位+csv 落盘；判据沿用「增益≥10%+错误率<2%」。

---

## 7. 2.1 议题输入（三议题+IA 观察项，分析+证据，不做决策）

### 7.1 新闻/价格配图（小图）下载：两路判据
- **路 A 轻量单发 HTTP 直下**（HttpDirectProvider 复用）：已封装 HttpSegmentDownloader+进度桥接，契约同 IDownloadProvider，承载字节流本身**无需接口变更**。证据：HttpDirectProvider.cs:49-63。判据：文件 <minSeg（1MB）本就不分段（SegmentPlanner 阈值），单流直取=固定开销最低，失败 Result 显式可见。
- **路 B 复用分段内核**：小图（几十 KB～数百 KB）走全流程=段表/续存/预分配/并发开销过度；代码证据支持小文件直取（minSeg 阈值以上才分段）。
- **两路共同非目标**：①图片不进 Router 主/回退链（回退目标 steamcmd 只认 pubfile/appid，语义不匹配=必然再失败，见 L4）；②图片缓存/去重/生命周期/预加载=App 缓存层职责（Core AsyncCache 300s，TTL 扩展=跨域 core）；③新闻页量级（几十张图）不分段并发。
- **接入所需（跨域）**：DownloadProvider 枚举（Core）加 HttpDirect 成员+DownloadTask URL 直链字段（现 GetDirectUrl 用 PreviewUrl 冒充=过渡 hack，HttpDirectProvider.cs:76 自注）；HttpClient 池隔离评估（新闻请求 vs 下载链，research B P9）；HttpDirectProvider 真实消费方待 App 域确认（域内+测试零引用）。

### 7.2 多段并发数与限速默认值复验
见 §6 表：9 参数全未真网络标定（calibration_2 自述无判别力）；段级 30s 超时从未独立标定（D4.8 测的是 chunk 级）；SteamCmd 链**无限速**（进程单流不可控=非目标，不给 steamcmd 加限速）；SteamKit 链限速注入点 L25/104，运行时可调。复验首要=真网络条件（Kestrel 基座放大+参数化+真 CDN 复测）。

### 7.3 对标 IDM 体感差距清单（现状→证据）
1. **暂停粒度**：steamcmd 链暂停=杀进程+清半成品（SteamCmdProvider.cs:189-205 KillAsync，注释「steamcmd 不可断点续传」）→无损续传暂停不存在=架构限制（非目标）；SteamKit 链暂停空实现（L131-135）。IDM=字节级。
2. **失败重试**：Router 零重试零退避零重试计数；仅手动 RetryAsync。IDM=自动重试+退避（research A9 同会话重试可低成本移植）。
3. **队列优先级**：FIFO 无界单消费者，无优先级/插队 API。
4. **限速用户可调**：SteamKit 链有注入点+运行时可调，SteamCmd 链零；用户可调面在配置层（App 域）。
5. **错误可读性**：t70 后 provider 层显式带类型+消息；残余=scheduler 丢文本（L2）+HttpDirectProvider 语义降级（L4）；「失败原因不可读」=跨年公认痛点（research A4+#13474）。
6. **速度体感**：ProgressSnapshot 无瞬时/峰值速度字段（仅 EMA 平滑速度+ETA）。
7. **完整性保障**：无 final checksum（L1）；IDM=重叠字节比对校验（本域 overlap=16 已具形态）。
8. **磁盘体感**：exFAT 全量零填充无提示（L6）。

### 7.4 IA 重构对下载队列的影响（captain 观察项）
- 数据层**已齐备**：`entry.Task.AppId` 域内可达（SteamKitCdnProvider.cs:65、SteamCmdProvider.cs:116）；队列注册表仅 TaskId 索引；ProgressSnapshot/ResumeMetadata **均无 appid 语义**。
- 挂载点三档（数据结构层面）：最小侵入=消费侧按 entry.Task.AppId 分组过滤（零新增字段，视图动作，队列 FIFO 不变，与「下载/库=全局分区」不冲突）；中侵入=ProgressSnapshot 加 AppId（契约链+订阅方同步）；高侵入=per-app 队列 API/调度槽（按游戏调度/限流，非 2.1 首选）。
- 2.1 建议走最小侵入；若 GUI 要求「队列 UI 仅凭事件流分组」再评估中侵入。

---

## 8. 下载内核域 2.1 开发计划草案（任务拆分）

> 纪律前提：每项编码前须详实计划经 captain 认可；迭代完成按四要素（全量回归+讨论组三原则+版本号+bug 员连续两轮复测）。全部任务严禁绕过 Result 显式传播。

| # | 任务 | 目标 | 验收判据 | 验证方式 | 依赖其他域 |
|---|---|---|---|---|---|
| DL-1 | 硬 kill 续传可靠性（L1） | 消除 ResumeStore↔OffsetFileWriter 缓冲漂移+补完整性校验 | 硬 kill 后续传文件字节完整（校验通过），无零填充空洞 | 扩展 HttpSegmentKestrelTests 加进程级 kill 用例（现仅 ct 软取消）；加 final checksum 或段完成 flush 语义后 84 测全绿+新增用例绿 | — |
| DL-2 | Router 重试+退避（差距 2/A9） | Network 类错误自动重试（可配置次数/退避），重试状态对用户可见 | 重试期间任务状态与剩余次数经总线可见；重试耗尽才 Failed | RouterTests 补重试用例（含退避注入桩）；真链复测 | Core Backoff*（现零消费，接入需对齐默认值） |
| DL-3 | 限速/并发参数外部化+重标定（§6） | 域内 9 const 收敛到单一真源（DownloadOptions）并真网络重标定 | 参数全部可配置；重标定报告含 4/2 vs 8 对照+真 CDN 数据；ASOF 参数落 calibration 文档 | Kestrel 基座放大 payload≥8MiB+参数化挡位+csv；判据 增益≥10%+错误率<2%；真机复测 | Core DownloadOptions 字段清单（双真源裁决） |
| DL-4 | 小图轻量直下通道（§7.1） | 新闻/价格配图走 HttpDirectProvider 单流，不进 Router 回退链 | <1MB 图片单流完成、失败 Result 显式；HttpDirectProvider 零覆盖清零（补单测） | HttpDirectProviderTests 新建（含 GetDirectUrl 过渡 hack 修正后）；小图端到端落盘断言 | Core 枚举+DownloadTask URL 字段；App 装配消费方确认；HttpClient 池隔离评估（research B P9） |
| DL-5 | 队列 AppId 上下文+PendingCount 修正（§7.4/L5） | 消费侧分组挂载点文档化+计数小缺陷修复 | IsTerminal/PendingCount 语义对 Failed 正确；分组过滤=视图动作不破 FIFO | StateMachineTests/Queue 测试补 Failed 计数分叉 | — |
| DL-6 | Resume 接线域内配套（dlk-resume 契约卡） | 调度器状态转移补发总线事件；前置态口径明确 | 「点恢复→行立即变下载中」事件驱动（非轮询）；ResumeAsync 接受态口径=Paused 文档化并补 Preparing 分叉测试；RetryAsync 零覆盖清零 | 调度器/状态机测试补齐五分叉；sysfeat 联调真实鼠标测试（白天） | sysfeat VM 接线（契约已交付） |
| DL-7 | 错误语义精化（L2/L4） | scheduler 异常文本保留；HttpDirectProvider ACL/IO 归类修正（不再触发必然失败的 steamcmd 回退） | 失败消息包含 ex 类型+message；ACL 类错误不再误标 Network | RouterTests 语义断言扩充 | — |
| DL-8 | 文档一致性修复（§5.3） | 6 处注释/值矛盾清零 | 注释与代码一致（review 或脚本可查） | 纯文档改动+回归全绿 | — |
| DL-9 | 测试基建：temp 注入化 | 测试不依赖系统 temp（ACL 门根除） | 不设 TMP 环境变量时 84 测在沙箱全绿（或显式标注环境门） | SparseAllocatorTests.TempDir/SpeedLimiterTests/HttpSegmentKestrelTests.TempPath 改注入可写基目录 | — |

**优先级建议**：P0=DL-1（数据正确性静默损坏）、DL-9（让后续所有复跑可信）；P1=DL-2、DL-3、DL-6（体感+接线）；P2=DL-4（新模块依赖跨域契约）；P3=DL-5、DL-7、DL-8（债）。依赖：DL-2→Core Backoff；DL-3→Core Options 清单；DL-4→Core/App 字段+枚举；DL-6→sysfeat 接线。
**明确非目标（2.1）**：steamcmd 链限速/无损暂停（进程级架构限制）；图片进 Router 主/回退链；小图分段并发；图片缓存策略（App/Core 缓存层）；队列优先级/插队（评估项，非承诺）。

---

## 9. 跨域对齐清单（请 captain 转交）

1. **core-lead**：DownloadOptions 现有并发/超时/退避默认值清单（裁决双真源：域内 const vs Options）；若图片走 HttpDirect，DownloadProvider 枚举加成员+DownloadTask URL 字段；AsyncCache TTL/持久化层（图片缓存，research 建议归属 core）。
2. **sysfeat-lead**：ResumeAsync/RetryAsync/CancelQueued 契约卡已交付（dlk-resume 产出，含调用说明）；接线修复域内配套=DL-6（调度器补发总线状态事件是「点恢复→行立即变下载中」的前提）。
3. **steam-net-lead**：熔断 bucket「steamcmd-download」5/60s 定义侧重标定时，我域报消费侧观测（触发频率+开态跳过任务数）；SteamKit 链 login 超时生产值同步。
4. **app/装配（sysfeat 或 arch）**：HttpDirectProvider 真实消费方与链路位置（Router 链内？）；SteamKitCdnProvider ctor loginTimeoutSeconds 生产注入值。
5. **gui/sysfeat**：限速用户可调面（ISpeedLimiter 运行时调速已支持，UpdateRate）；速度体感字段（瞬时/峰值=DL-3 标定配套）。

---

## 10. 环境与执行笔记（本轮实测）

1. **ACL 环门**：沙箱驱动进程对 %LOCALAPPDATA%\Temp 只写 ACL（UA 假红家史）；TMP/TEMP 工作区化（workdir\.dtmp，先 mkdir）可完全规避且被构建与测试宿主真实继承（.dtmp 条目 +13 实证）。
2. **重定向坑（新）**：bash 工具 `cmd /c "...&...>file"` 的 & 链+重定向在本机静默失效（exit 0 无产物）；pwsh 语义复刻（`$env:TMP/TEMP`+`>`）正常。后续复跑建议直接 pwsh 语义复刻或简化 cmd 结构。
3. glob/grep 对 tests 目录持续超时→findstr/dir 降级（静态计数差 2 的来源，运行时口径为准）；GBK 控制台乱码≠文件损坏。
4. subagent 工具 worker 运行中不可寻址（增量须 follow-up 委派吸收）；读图工具不可用（我域无 GUI 责任，无影响）。
5. 执行全程遵守 captain 构建挂起令：唯一驱动跑发生在锁窗前（dlk-transfer 基线）与锁窗释放后（dlk-cleanrerun 净跑），未与 buildgate 并发。

——dlk-transfer/dlk-segments/dlk-resume/dlk-followup/dlk-cleanrerun 五份原始报告为本报告的行级证据来源（均已回收归档于 leader 会话）；净跑证据文件 `swdm2/dlk_clean_out.txt`、`swdm2/dlk_baseline_out.txt`、`swdm2/.dtmp/` 保留备查。

## 11. PCL2 实现参考附件（2026-10-09 00:58 追加）

`swdm2/docs/process/takeover_2.1/dlk_pcl2_ref.md`（captain 转用户指令：研究 PCL2 下载实现→SWDM 2.1，不照抄保证效果一致）：dlk-pcl2-engine（64e0291e）+ dlk-pcl2-queue（022817fc）两路只读分析 PCL2_ref。**核心判断**：G1（暂停粒度）/G3（优先级）/G6 瞬时峰值/G8（exFAT）在 PCL2 **无实现可抄**（PCL2 无用户暂停、无优先级队列、无跨次续传、新任务清缓存=反面教材、自更新 OSS 桩化对照 Velopack）；**可移植**=四层重试轮廓（→DL-2）、整文件 SHA+size 校验（→DL-1 final checksum）、30 点滑窗速度+`^0.9` 进度非线性（→G6/DL-3）、令牌补充式限速（→G4/DL-3）、错误聚合四步（→DL-7）、State setter 双通道事件（→DL-6 行级翻转正解）、mod 更新检查五段链（端点换 GetPublishedFileDetails+time_updated+内容/大小双门→2.1 新功能）。参数 24+ 项全标「须实测重标定」。详见该文件 §3 参数表 / §4 映射表 / §6 不照抄清单。
