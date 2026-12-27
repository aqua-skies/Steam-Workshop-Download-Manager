# DL-3a 限速并发参数重标定基座 — 交付报告

**subagent**: dl-kernel 域开发 subagent · **波次**: DEV_PLAN_2.1 DL-3 波次 B (captain 04:37 派发令)
**交付时间**: 2026-10-11 05:25 · **产品 src 零改**（DL-3b 单真源波次才动）

---

## 一、验收判据逐条自证

| # | 判据 | 结果 | 证据 |
|---|------|------|------|
| 1 | 终门 = pass=121+N fail=0, N∈[8,12] | ✅ **pass=131 fail=0 skip=0**（121→131, N=10) | `swdm2/dlk_dl3a_out.txt` (62.3s) |
| 2 | 构建 0-0 证据链 | ✅ b1 增量 0-0 + b2 清 bin+obj 全量 0-0 + b3 修复后 0-0（-warnaserror, NU1900 双保险） | `dlk_dl3a_b1/b2/b3.txt` |
| 3 | csv = 9 参数逐行 | ✅ 33 数据行 × 9 参数全（参数+挡位+const 值+文件：行+实测值+metric+payload_bytes+采样数+note) | `dlk_dl3a_calib.csv` |
| 4 | git 作用域干净 | ✅ 仅 7×`dlk_dl3a_*` 证据+1 新测试文件+本报告；产品 src 零改（src/ 下 M 条目=既往波次未提交件） | `git status --porcelain` 05:23 |
| 5 | 设计文档+消费面清单 | ✅ `dl-3a-design.md`（10 节）+ 本报告 §三 消费面清单（9 参数全标"待重标定") | 见下 |

计数分解（诚实口径，driver 计 [Fact]+[Theory]+[InlineData] 数据点）:
- 基线 121 = 114 既有 + 6 DL-7 + 1 DL-9 门控（dlk_dl3a_base.txt 复跑 121/0 @28.8s 锁定）
- 新增 10 = RateLimitCalibrationTests.cs 的 10 个 [Fact]（内部挡位循环不占 driver 计数——这正是设计 §3 从 [Theory] 改 [Fact] 的原因：[Theory]×挡位会给 N=34 超预算）
- 终门 131/0 = 121 + 10 ✓

---

## 二、9 参数重标定实测矩阵（csv 摘录）

负载：Kestrel 本地 `127.0.0.1:0`,payload=8MiB(`calib-big`,字节 i%251);慢端点 `calib-slow?delayMs=6000`。

| # | 参数 | const 值 | 位置 | 挡位 | 实测（metric) | 读数 |
|---|------|---------|------|------|--------------|------|
| 1 | 段并发上限 | 8 | `SegmentPlanner.cs:14` | {2,4,8,16} | elapsed_ms_min_of_2 | 46.7/26.3/27.7/26.6 ms — **4 挡已饱和**（loopback 非带宽受限，16 无增益；4→8 反而 +1.4ms 调度开销） |
| 2 | 最小段长 | 1MiB | `SegmentPlanner.cs:17` | {256K,512K,1M,2M} | elapsed_ms + initial_segments | 38.4/30.8/34.7/19.3 ms,段数 32/16/8/4 ✓公式 `min(maxSeg,ceil(total/minSeg))` — **2MiB 最快，小段更慢**（每段 HTTP 请求开销主导） |
| 3 | 段请求超时 | 30s | `HttpSegmentDownloader.cs:53/57` | {5s,30s} | timeout_triggered | 5s→1@5022ms(SteamError.Timeout 优雅分离）;30s→0@18042ms — **5s 挡对慢首块过紧，30s 挡安全** |
| 4 | 重叠字节 | 16 | `HttpSegmentDownloader.cs:22` | {16,32,64} | integrity_full_byte_match | 全 1(8MiB 逐字节一致）—32/64 无完整性损失，重叠成本=每段多读 Overlap 字节 |
| 5 | 调度并发槽 | 2 | `DownloadScheduler.cs:18` | {1,2,3,4} | peak_active_tasks(6任务×350ms stub) | 1/2/3/4 ✓（peak 精确=挡位）+ elapsed 2147/1081/727/742 ms — 串行→2 槽近 2× 加速，3→4 已饱和 |
| 6 | 限速突发窗 | 0.1s | `TokenBucketSpeedLimiter.cs:37`（私有 const, 无注入点） | n/a(行为推导） | derived_burst_seconds | **0.1017**(rate=2000B/s,Wait(200)×2: 首次 0.4ms+二次 101.7ms) — 行为反推 const 成立 |
| 7 | UI 节流窗 | 100ms | `DownloadEventBus.cs:19` | {25,50,100,250}ms | delivered_count_of_500,min_interval | 40/21/11/5 投递，min_interval 25.2/50.0/100.0/250.1 ms — **实测投递间隔≈挡位**（tail flush 保底，999000 尾字节必达） |
| 8 | EMA alpha | 0.4 | `ProgressTracker.cs:20` | {0.2,0.4,0.6,0.8} | post_step1_speed_Bps(确定性合成） | 820/640/460/280 = 精确 `alpha*100+(1-alpha)*1000` ✓;conv_steps(|s-100|<5)=24/11/6/4 单调↓;RMSE 219/123/72/34 |
| 9 | steamcmd 偏差阈值 | 0.15 | `SteamCmdProvider.cs:30-31` | {0,.05,.10,.14,.16,.20,.30} | degradation_triggered | 0/0/0/0/1/1/1 — **边界确认 0.14 不触发 / 0.16 触发**（BytesDone=1000,est=1000(1+d)) |

**先问"能否更小/更短"（经验复验纪律）的实测回答**：
- 最小段长能够更大：2MiB 挡最快（19.3ms)，1MiB 默认值有上调空间 → DL-3b 建议默认 2MiB 或按 payload 自适应。
- 段并发上限能够更小：4 挡已饱和（26.3ms vs 8 挡 27.7ms),默认 8 偏高 → 建议 4。
- 调度并发槽：2→3 有 1.5× 收益（1081→727ms),3→4 饱和 → 建议 3（PCL2 参考值待 DL-3b 对照）。
- UI 节流窗能够更短：25ms 挡投递 40 次/1000ms 仍远低于 UI 渲染负担，100ms 默认偏保守 → 50ms 挡（21 次/s)是体感/性能平衡点候选。
- 段请求超时：5s 过紧（慢首块必杀），30s 安全但 18s 实测完成 → 建议保持 30s 或 20s（夜间真实 CDN 复测后定）。
- EMA alpha:0.4→0.6 响应快 1.5×(conv 11→6)RMSE 仅 +17.5% → 0.6 候选。
- 突发窗 0.1s 行为反推成立（0.1017)→ 保持。
- 偏差阈值 0.15 边界行为确认 → 保持。
- 重叠字节 16→32/64 无完整性增益（全 1)→ 保持 16。

---

## 三、DL-3b 消费面清单（9 参数全标"待重标定"）

DL-3b 范围（本波不实现，挂账）：DownloadOptions(Core 域 options) 唯一真源 + Router ctor 接 FromSteamOptions + AppHost:132 同波接线；DownloadRetryPolicy.Default 降 internal 的前提 = NoRetry/FastNoBackoff 保持 public。

| # | 参数 | 真源位置 | 注入点形态（本波实测确认） | DL-3b 对接 |
|---|------|---------|---------------------------|-----------|
| 1 | 段并发上限 | `SegmentPlanner.cs:14` DefaultMaxSegments | ctor `(long totalLength, int? maxSegments=null, long? minSegmentBytes=null)`,maxSeg 钳位 [1,64] | DownloadOptions.MaxSegments → SegmentPlanner ctor |
| 2 | 最小段长 | `SegmentPlanner.cs:17` DefaultMinSegmentBytes | ctor 参数 minSegmentBytes | DownloadOptions.MinSegmentBytes → SegmentPlanner ctor |
| 3 | 段请求超时 | `HttpSegmentDownloader.cs:53/57` | ctor `(..., TimeSpan? requestTimeout=null)` + public settable `RequestTimeout` | DownloadOptions.SegmentRequestTimeout → ctor |
| 4 | 重叠字节 | `HttpSegmentDownloader.cs:22` OverlapBytes | public settable `Overlap`（默认=const) | DownloadOptions.OverlapBytes |
| 5 | 调度并发槽 | `DownloadScheduler.cs:18` DefaultMaxConcurrent | ctor `(queue, executor, maxConcurrent=2, bus=null)` | DownloadOptions.MaxConcurrentDownloads |
| 6 | 限速突发窗 | `TokenBucketSpeedLimiter.cs:37` **私有 const BurstSeconds,无注入点** | ⚠️ 需 DL-3b 加 ctor 参数（唯一需改产品 src 的注入点） | DownloadOptions.BurstSeconds → 新 ctor 参数 |
| 7 | UI 节流窗 | `DownloadEventBus.cs:19` DefaultProgressThrottleMs | ctor `(int? progressThrottleMs=null)` | DownloadOptions.ProgressThrottleMs |
| 8 | EMA alpha | `ProgressTracker.cs:20` DefaultAlpha | `Sample(..., alpha=DefaultAlpha)` 参数已存在 | DownloadOptions.SpeedEmaAlpha |
| 9 | steamcmd 偏差阈值 | `SteamCmdProvider.cs:30-31` DeviationThreshold const | 消费点 L147-158(out-of-tolerance→Completed+Message"偏差…降级"+Eta null) | DownloadOptions.SteamCmdDeviationThreshold → ctor 注入 |

PCL2 参考 `dlk_pcl2_ref.md` §3 的 16 行"待重标定"表与本 9 参数的映射在 DL-3b 设计时逐行对照。

---

## 四、方法与不变量（复用要点）

- **测试形状**：10 个 [Fact] + 内部挡位循环（`[Theory]` 会以数据点计入 driver,N 会炸预算）；方法名字典序 `Calibration_*` 前 `Verify_Csv_RowCoverage` 最后 → csv 行先于自检写入。
- **csv 路径推导**：`AppContext.BaseDirectory` 上溯 5 级 = swdm2 根（driver bin `tests/DownloadsTestsDriver/bin/Debug/net8.0` 与 testhost bin 同构）。
- **合成确定性采样**:ProgressTracker.Sample 的 `sampleUtc` 参数是唯一可控时钟入口（DownloadEventBus.ReportProgressAsync 内部用 UtcNow,不可注入）→ EMA 测试必须直调 Sample。
- **节流测试禁用 Task.Delay**:Windows 定时器分辨率 15.6ms,用 `Stopwatch+Thread.SpinWait` 忙等产生确定采样流；tail flush(`999000` 尾字节）验证 Timer 兜底投递。
- **突发窗反推**：无注入点的私有 const 用行为测量（borrow 缺口→Task.Delay 缺口时长）反推 = derived_burst_seconds。
- **超时边界测量**：`CreateRequestScope` 的 CancelAfter 覆盖读流；慢端点首块延迟 6s 卡在 5s/30s 挡之间 → 优雅分离 Timeout vs Ok。
- **构建纪律**：派发令模板里 `src\Swdm2.Downloads.Tests\` 是笔误，真路径 `tests\...`(MSB1009 已坐实）;每步编辑后即时构建 0-0 + 周期性清 bin+obj 全量证绿。

## 五、交付物清单

- `swdm2/tests/Swdm2.Downloads.Tests/Limiter/RateLimitCalibrationTests.cs`（新增，~560 行，10 [Fact])
- `swdm2/docs/process/wave_2.1/dl-3a-design.md`（设计文档，10 节，已按实测修订 EMA 挡位）
- `swdm2/docs/process/wave_2.1/dl-3a_report.md`（本报告）
- `swdm2/dlk_dl3a_calib.csv`（33 行实测）
- `swdm2/dlk_dl3a_base.txt`(121/0 基线门）+ `dlk_dl3a_b1.txt`/`b2.txt`/`b3.txt`(构建门）+ `dlk_dl3a_out.txt`(131/0 终门）

**回滚策略**：删除 RateLimitCalibrationTests.cs → 回 121/0(产品 src 零改，无副作用）。csv/evidence 为纯数据产物。
