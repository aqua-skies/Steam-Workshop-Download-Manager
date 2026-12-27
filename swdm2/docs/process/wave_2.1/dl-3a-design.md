# DL-3a 限速/并发参数重标定基座 · 设计文档

type:goal · 派发：captain 04:37 派发令（DEV_PLAN_2.1 DL-3 波次 B） · 执行：dl-kernel 开发 subagent → dl-kernel-lead

---

## 0. 任务定位与边界（先读）

- **DL-3a=重标定基座+参数化测试挡位**：对 dl-kernel.md §6 权威 9 参数逐一"测现 const 的真实行为"，Kestrel 负载 payload≥8MiB 真实测量，参数化挡位（不硬编码新 const），csv 输出。
- **DL-3b 挂账本波不实现**：DownloadOptions 唯一真源 + Router ctor 接 FromSteamOptions + AppHost:132 同波接线；DownloadRetryPolicy.Default 降 internal 的前提=NoRetry/FastNoBackoff 保持 public。本波**不动产品 src 默认值、不做单真源接线**。
- **产品 src 零改**（硬约束）。参数外部化是 DL-3b 的事。本波所有参数注入走**既有构造参数/属性/internal seam**（src/Swdm2.Downloads 已设 `InternalsVisibleTo("Swdm2.Downloads.Tests")`，csproj 声明，internal seam 可用）。
- **作用域**：新增测试文件 `tests/Swdm2.Downloads.Tests/Limiter/RateLimitCalibrationTests.cs` + 可能的 helper（同一程序集内）。域契约禁碰清单（Core/Steam/App/src 域源码、UiTests、Core/Steam 测试、docs/research2、docs/design）全程不触。
- 判据来源：dl-kernel.md §8 DL-3 行 + §6 待重标定总表 + PCL2 参考附件 §3「参数待重标定总表」（16 行，全标"须重标定"）。
- 经验复验纪律（用户 2026-10-02）：先问"能否更短/能否更小"再采纳 → 挡位设计**以下探方向为主**（并发挡位含 2/4，超时含 10s/5s，节流含 25/50ms，不只有放大方向）。

## 1. 9 参数测试矩阵（逐一；dl-kernel.md §6 权威清单）

| # | 参数 | const | 当前值 | 位置（file:line） | 注入点（本波用） | 挡位 | 测量法 | 指标 |
|---|---|---|---|---|---|---|---|---|
| 1 | 段并发上限 | `SegmentPlanner.DefaultMaxSegments` | 8 | `src/Swdm2.Downloads/Segments/SegmentPlanner.cs:14` | `HttpSegmentDownloader(client, store, maxParallel)` ctor → SegmentPlanner | {2,4,8,16} | Kestrel 8MiB `/calib-big`（Results.File Range),每挡位 3 次采样 | 耗时 ms、吞吐 B/s、全字节匹配 |
| 2 | 最小段长 | `SegmentPlanner.DefaultMinSegmentBytes` | 1MiB | `Segments/SegmentPlanner.cs:17` | `HttpSegmentDownloader.MinSegmentBytes` internal seam(L41) | {256KiB,512KiB,1MiB,2MiB} | 同上（总长 8MiB)+`Snapshot.Count` 断言 | 初始段数、耗时、碎段风险观察（段数×overlap 开销） |
| 3 | 段请求超时 | `HttpSegmentDownloader.RequestTimeout` | 30s | `Segments/HttpSegmentDownloader.cs:53/57` | 公开属性 `RequestTimeout`(L57) | {5s,10s,30s} | Kestrel `/calib-slow`(每 16KB chunk 延时参数化）→ 慢端点中途 Timeout 判定 | 超时触发确定性（Timeout 而非 Network 混淆）、慢端点错误率拐点观察 |
| 4 | 重叠字节 | `HttpSegmentDownloader.Overlap` | 16 | `Segments/HttpSegmentDownloader.cs:22/60` | 公开属性 `Overlap`(L60);const `OverlapBytes=16`(D4.8 已锁，本波只复测） | {16,32,64} | 8MiB 全字节匹配+拼接点校验过 | 完整性通过率（0 错位）、带宽开销（overlap×段数/总长） |
| 5 | 调度并发槽 | `DownloadScheduler.DefaultMaxConcurrent` | 2 | `src/Swdm2.Downloads/Queue/DownloadScheduler.cs:18` | `DownloadScheduler(queue, executor, maxConcurrent)` ctor | {1,2,3,4} | 桩 executor(确定性延时 800ms)+8 任务入队；测总完成时间 | 总完成时间、峰值 ActiveCount ≤ MaxConcurrent 不变量、失败率 0 |
| 6 | 限速突发窗 | `TokenBucketSpeedLimiter.BurstSeconds` | 0.1s | `src/Swdm2.Downloads/Limiter/TokenBucketSpeedLimiter.cs:37` | **private const 无注入点=DL-3b 外部化对象**；本波=行为测量 | 测量点：0.1s 突发容量比例 | 低速令牌桶（如 200B/s)突发-节流时序（现有 SpeedLimiterTests 形态放大）+8MiB 限速下载起步超限测量 | 突发期实测带宽 vs 配置倍率、节流收敛时间、1.1× 容差内收敛断言 |
| 7 | UI 节流窗 | `DownloadEventBus.DefaultProgressThrottleMs` | 100ms | `src/Swdm2.Downloads/Events/DownloadEventBus.cs:19` | `DownloadEventBus(progressThrottleMs)` ctor | {25,50,100,250} | 高频采样（2ms 间隔×500 报告）订阅计数投递 | 投递次数下限/上限、尾帧必达（停发后窗内最后样本必达）、相邻投递间隔 ≥ 窗口 |
| 8 | EMA alpha | `ProgressTracker.DefaultAlpha` | 0.4 | `src/Swdm2.Downloads/Events/ProgressTracker.cs:20` | `ProgressTracker.Sample(..., alpha)` 参数（L34) | {0.2,0.4,0.6,0.8} | 合成确定性采样（速度阶梯 1000→100 B/s,固定 50ms 间隔；10 预样本+30 阶跃后样本） | 阶跃后首速度=alpha*100+(1-alpha)*1000 精确断言、收敛步数（|s-100|<5)=23/12/8/5 单调递减、RMSE |
| 9 | steamcmd 偏差阈值 | `SteamCmdProvider.DeviationThreshold` | 0.15 | `src/Swdm2.Downloads/Providers/SteamCmdProvider.cs:30-31` | **const 只读无注入点**（消费点 L147-158 的降级文案）→ 边界扫描：偏差矩阵 | deviation ∈ {0.00,0.05,0.10,0.14,0.16,0.20,0.30} | `ISteamCmdRunner` 桩返回 EstimatedBytes/BytesDone 组合（既有 SteamCmdProviderTests 桩模式）→ 快照 Message 含/不含「⚠进度估算偏差」N/A 降级文案 | 触发边界精确性（0.14 不触发/0.16 触发=阈值边界坐实） |

**备注（跨域参数不入本矩阵）**：Backoff*(Core 定义，DL-2 消费）与熔断 5/60s(Steam 域）属跨域，本波只测 Downloads 域内 9 const(dl-kernel.md §6 表口径，与 DL-2 Backoff 分界清楚）。

## 2. Kestrel 负载基座设计

- **payload≥8MiB**:`const int PayloadSize = 8 * 1024 * 1024;`确定性内容 `payload[i] = (byte)(i % 251)`（可逐字节比对，复用 HttpSegmentKestrelTests 模式）。
- 端点（随机端口 `http://127.0.0.1:0`,禁公网）：
  - `/calib-big`:`Results.File(payload, enableRangeProcessing: true)` → 自动 206 分段。
  - `/calib-slow`:手动 Range 解析（复用 `HttpSegmentKestrelTests.TryParseRange`)+每 chunk 参数化延时（挡位：快=0ms/中=250ms/慢=4000ms，chunk 16KiB)→ 慢端点/超时判别。
- 复用既有 fixture 形态（`WebApplication.CreateBuilder`+`Logging.ClearProviders()`+`UseUrls("http://127.0.0.1:0")`)；每测试类一个 fixture 实例，Dispose 停服。
- 临时文件一律 `TempRoot.NewFilePath/NewDir`（DL-9 基建，`tests/Swdm2.Downloads.Tests/TempRoot.cs`),不触系统 temp。

## 3. 参数化挡位形状（测试=驱动 countable)

- **每参数一个 `[Fact]`，方法内遍历挡位数组**（挡位=方法内局部常量数组=参数化挡位形状，不硬编码产品 const）。理由：driver 按 [Fact] 方法数 + InlineData 数据点计数，[Theory]×挡位会把 N 顶到 30+（超 8~12 预算）；[Fact] 内部挡位循环 → **N=10**（9 参数各 1 + csv 自检 1）。
- 挡位断言带 gear 值消息（失败可定位挡位）。
- helper(同文件内私有类/方法，不新增公共 API):Kestrel fixture 懒共享（静态 Lazy,8MiB payload 一次分配）+ csv 行写入器（文件锁内追加）+ 方法名字母序保证 csv 写入先于 csv 自检（全 `Calibration_*` 写、`Verify_Csv` 最后跑）。
- **csv 落盘路径**=`swdm2/dlk_dl3a_calib.csv`（专属命名，判据要求；AppContext.BaseDirectory 上溯 5 级=swdm2 根，driver 与 testhost 双路径一致）。
- 采样纪律：参数 1/2/4 每挡位 ≥2 次采样取最小值作为稳健中位（localhost 抖动治理=dl-kernel.md §6 "calibration_2 自述无判别力"教训）;参数 3/5/7/8/9 确定性合成单跑即可。

## 4. csv schema

```
param,gear,const_value,location,measured_value,metric,payload_bytes,samples,elapsed_ms,note
```

- `param`=参数中文名（对 §6 表）;`gear`=挡位值；`const_value`=当前 const 真值；`location`=`文件：行`;`measured_value`+`metric`=该挡位实测指标值+指标名；`payload_bytes`≥8388608(8MiB) 或合成负载标注；`samples`=采样数；`elapsed_ms`=整挡位耗时；`note`=异常/观察。
- 编码 UTF-8(Excel 可读），构建门后手写 header+逐挡位 append。

## 5. 新增测数预算（N∈[8,12]）

目标 N=10（终门期望 131/0):
1. `Calibration_MaxSegments_Gears`(Theory×4)：8MiB 分段下载挡位 2/4/8/16
2. `Calibration_MinSegmentBytes_Gears`(Theory×4):Snapshot.Count + 吞吐
3. `Calibration_RequestTimeout_SlowEndpoint`(Theory×2):5s 挡位在 /calib-slow(4s/chunk 延时）触发 Timeout；30s 挡位正常完成
4. `Calibration_Overlap_Gears`(Theory×3):16/32/64 全字节匹配
5. `Calibration_Scheduler_Concurrency_Gears`(Theory×4):1/2/3/4 槽不变量+总时间
6. `Calibration_Burst_Behavior`(Fact):突发期超出=0.1s 量容许，节流收敛 1.1× 内（8MiB 限速链）
7. `Calibration_Throttle_Gears`(Theory×4):25/50/100/250ms 投递计数+尾帧必达
8. `Calibration_EmaAlpha_Gears`(Theory×4):RMSE + 阶跃响应
9. `Calibration_SteamCmd_Deviation_Boundary`(Theory×7):边界扫描
10. `Calibration_Csv_Reported`(Fact):csv 9 参数逐行存在性断言（防漂移）

（若某挡位耗时超预算，压缩采样数但保挡位形状；预算 ±2 弹性。）

## 6. 验收判据（交付时逐条自证）

1. 终门 `dlk_dl3a_out.txt`=pass=121+N fail=0(N∈[8,12]，与新增测数一致）。
2. 构建 0-0 证据链 `dlk_dl3a_b*.txt`（含一次清 bin+obj 全量校验证绿=nullable 假绿教训）。
3. csv=9 参数逐行（参数名+const 值+文件：行+实测值+负载 payload 大小+采样数）。
4. git 作用域干净=只新增测试文件+design 文档+csv+证据 txt（`git status` 自证）。
5. 设计文档+消费面清单（9 参数全标"待重标定"→ DL-3b 单真源波次对接清单，含 DownloadOptions 字段建议清单）。

## 7. 回滚策略

- 全部产出=新增文件（测试 cs+design md+csv+dlk_dl3a_*.txt 证据），**零产品 src 改动**；`git checkout`/删除新增文件即完整回滚。
- 证据文件全专属命名 `dlk_dl3a_*`（通用名 build.txt/test.txt 拒收）。
- 不 commit(captain 窗口统一提交）。

## 8. 构建纪律（P0)

- 每次编辑后立即构建 `dotnet build src\Swdm2.Downloads.Tests\Swdm2.Downloads.Tests.csproj -warnaserror -p:NuGetAudit=false -nowarn:NU1900` 必须 0-0;周期性清 bin+obj 全量校验。
- 串行锁 `swdm2/.buildtmp`（取锁前 `Get-Process dotnet` 确认无他域构建在飞；try/finally 删锁）。
- 驱动跑：TMP 化 `$env:TMP=$env:TEMP="$PWD\.dtmp"` + pwsh 原生捕获 `& dotnet run ... 2>&1 | Out-String | Set-Content -Encoding Unicode -Path 绝对路径`；Set-Location swdm2 写死。
- 构建超时≤120s,驱动跑≤150s。

## 9. DL-3b 消费面清单（对接交接，本波不实现）

DownloadOptions(Core 域 options, DL-3b 新增）建议字段 → 本波实测基座提供的判据输入：

| DownloadOptions 建议字段 | 来源 const(文件：行） | 2.1 重标定输入（本波 csv 提供实测） |
|---|---|---|
| `MaxSegments` | SegmentPlanner.cs:14(8) | 挡位 2/4/8/16 耗时对照（先问"能否更小") |
| `MinSegmentBytes` | SegmentPlanner.cs:17(1MiB) | 小文件不分段阈值+碎段风险 |
| `SegmentRequestTimeout` | HttpSegmentDownloader.cs:53/57(30s) | 慢端点超时拐点（PCL2 自适应超时候选对照） |
| `OverlapBytes` | HttpSegmentDownloader.cs:22(16) | 16-64 区间复测（D4.8 锁 16，DL-3b 复核） |
| `MaxConcurrentDownloads` | DownloadScheduler.cs:18(2) | 挡位 {1,2,3,4} 总完成时间/峰值/失败率 |
| `RateLimitBurstSeconds` | TokenBucketSpeedLimiter.cs:37(0.1) | 突发期实测超限倍率+收敛容差 |
| `ProgressThrottleMs` | DownloadEventBus.cs:19(100) | 投递次数/尾帧/间隔挡位 |
| `ProgressEmaAlpha` | ProgressTracker.cs:20(0.4) | RMSE/阶跃响应挡位 |
| `SteamCmdDeviationThreshold` | SteamCmdProvider.cs:30-31(0.15) | 边界扫描（0.14/0.16 精确性） |

接线点（DL-3b 波次）：Router ctor 接 FromSteamOptions;AppHost:132 同波接线；DownloadRetryPolicy.Default 降 internal 前提=NoRetry/FastNoBackoff 保持 public。真网络复测（§6 判据增益≥10%+错误率<2%)留 DL-3b 白天窗（本波 localhost 基座只提供**测量基座**，无真 CDN 判别力声明=calibration_2 教训诚实标注）。

## 10. 执行序列（按序落盘证据）

0. 自检循环：后台 960s sleep job,唤醒即首行声明"存活+一句话进度"并重挂（用户 2026-10-09 自检纪律）。
1. 本设计文档落盘（done at write)→不停手。
2. 基线门：TMP 化复跑 pass=121 fail=0 → `dlk_dl3a_base.txt`。
3. 逐参数实现（每编辑一次构建 0-0 → `dlk_dl3a_b<N>.txt`)+Kestrel 长驱动 csv → `dlk_dl3a_calib.csv`。
4. 终门：全量驱动 pass=121+N fail=0 → `dlk_dl3a_out.txt`。
5. 交付回执发 parent(10c3e47d-0e03-41f5-8f5a-3131fe4b6849)+报告 `docs/process/wave_2.1/dl-3a_report.md`。
