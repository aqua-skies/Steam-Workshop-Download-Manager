using System.Diagnostics;
using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Limiter;
using Swdm2.Downloads.Providers;
using Swdm2.Downloads.Queue;
using Swdm2.Downloads.Segments;
using Swdm2.Steam.Resilience;
using Swdm2.Steam.SteamCmd;
using Xunit;

namespace Swdm2.Downloads.Tests.Limiter;

/// <summary>
/// DL-3a 限速并发参数重标定基座（dl-kernel.md §6 九参数逐一实测；产品 src 零改）。
/// 测量对象=9 个 const 的真实行为（不是外部化——外部化属 DL-3b 单真源波次）:
/// 1) 段并发上限 SegmentPlanner.DefaultMaxSegments=8 — /calib-big 8MiB 挡位 {2,4,8,16}
/// 2) 最小段长 SegmentPlanner.DefaultMinSegmentBytes=1MiB — 挡位 {256KiB,512KiB,1MiB,2MiB}+初始段数断言
/// 3) 段请求超时 HttpSegmentDownloader.RequestTimeout=30s — /calib-slow 首块延迟 6s 挡位 {5s,30s}
/// 4) 重叠字节 HttpSegmentDownloader.OverlapBytes=16 — 挡位 {16,32,64} 全字节匹配
/// 5) 调度并发槽 DownloadScheduler.DefaultMaxConcurrent=2 — 挡位 {1,2,3,4} 峰值≤槽位不变量
/// 6) 限速突发窗 TokenBucketSpeedLimiter.BurstSeconds=0.1（private const 无注入点=行为反推）
/// 7) UI 节流窗 DownloadEventBus.DefaultProgressThrottleMs=100 — 挡位 {25,50,100,250}ms
/// 8) EMA alpha ProgressTracker.DefaultAlpha=0.4 — 挡位 {0.2,0.4,0.6,0.8} 合成阶梯
/// 9) steamcmd 偏差阈值 SteamCmdProvider.DeviationThreshold=0.15 — 挡位含 0.14/0.16 边界
/// 落盘=swdm2/dlk_dl3a_calib.csv（AppContext.BaseDirectory 上溯 5 级=swdm2 根；driver/testhost 双路径一致）。
/// 计数=N=10 [Fact]（挡位=方法内循环；driver 按方法计数=与 8~12 预算对齐）。
/// 方法名字母序=Calibration_* 全部先于 Verify_Csv_*（driver 按 Name 排序→csv 写入先于自检）。
/// </summary>
[Trait("Category", "Downloads")]
public sealed class RateLimitCalibrationTests
{
    private const int PayloadSize = 8 * 1024 * 1024; // dl-kernel.md §8: Kestrel 负载 ≥8MiB

    // Match the provider's real ASCII-path requirement while keeping staged/installed data isolated per run.
    private static readonly string s_asciiRoot = Path.Combine(
        Environment.GetEnvironmentVariable("SWDM2_ASCII_TEST_ROOT") ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "swdm2-tests", "d3a-" + Guid.NewGuid().ToString("N"));

    private static readonly string s_csvPath = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "..", "dlk_dl3a_calib.csv"));

    private static readonly object s_csvGate = new();

    private static readonly Lazy<CalibrationFixture> s_fixture = new(static () => new CalibrationFixture());

    static RateLimitCalibrationTests()
    {
        // 每次 driver 进程=全新 csv（旧文件删除=防陈旧行混入 DL-3b 消费面）
        lock (s_csvGate)
        {
            var dir = Path.GetDirectoryName(s_csvPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir!);
            if (File.Exists(s_csvPath)) File.Delete(s_csvPath);
            File.WriteAllText(s_csvPath,
                "param,gear,const_value,location,measured_value,metric,payload_bytes,samples,note" + Environment.NewLine);
        }
    }

    // ---------- 1) 段并发上限（DefaultMaxSegments=8) ----------

    /// <summary>挡位 {2,4,8,16}×2 采样：8MiB 分段下载全字节匹配+耗时（localhost 抖动治理=取 2 采样最小值）。</summary>
    [Fact]
    public async Task Calibration_MaxSegments_Gears()
    {
        var fixture = s_fixture.Value;
        foreach (var gear in new[] { 2, 4, 8, 16 })
        {
            var elapsed = new List<double>();
            for (var sample = 0; sample < 2; sample++)
            {
                var dest = TempRoot.NewFilePath("swdm-d3a-ms-", $"g{gear}s{sample}.bin");
                var downloader = new HttpSegmentDownloader(new HttpClient(), new JsonResumeStore(), maxParallel: gear);
                var sw = Stopwatch.StartNew();
                var result = await downloader.DownloadAsync(
                    new HttpDownloadRequest($"{fixture.BaseAddress}/calib-big", dest));
                sw.Stop();
                Assert.True(result.IsOk, $"gear={gear} sample={sample} 失败={result.Error}");
                Assert.Equal(fixture.Payload, await File.ReadAllBytesAsync(dest));
                elapsed.Add(sw.Elapsed.TotalMilliseconds);
            }
            CsvRow("段并发上限", gear.ToString(), "8", "SegmentPlanner.cs:14",
                elapsed.Min().ToString("F1", CultureInfo.InvariantCulture), "elapsed_ms_min_of_2",
                PayloadSize, 2, "worker=min(gear,初始段数) 负载=calib-big 8MiB");
        }
    }

    // ---------- 2) 最小段长（DefaultMinSegmentBytes=1MiB) ----------

    /// <summary>挡位 {256KiB,512KiB,1MiB,2MiB}(maxParallel=64):初始段数=ceil(8MiB/gear) 断言+下载耗时。</summary>
    [Fact]
    public async Task Calibration_MinSegmentBytes_Gears()
    {
        var fixture = s_fixture.Value;
        foreach (var gear in new[] { 256 * 1024, 512 * 1024, 1024 * 1024, 2048 * 1024 })
        {
            var expectedSegments = PayloadSize / gear; // 32/16/8/4（planner initial=min(64, ceil)）
            var planner = new SegmentPlanner(PayloadSize, 64, gear);
            Assert.Equal(expectedSegments, planner.Snapshot.Count);

            var dest = TempRoot.NewFilePath("swdm-d3a-msg-", $"g{gear}.bin");
            var downloader = new HttpSegmentDownloader(new HttpClient(), new JsonResumeStore(), maxParallel: 64)
            {
                MinSegmentBytes = gear
            };
            var sw = Stopwatch.StartNew();
            var result = await downloader.DownloadAsync(
                new HttpDownloadRequest($"{fixture.BaseAddress}/calib-big", dest));
            sw.Stop();
            Assert.True(result.IsOk, $"gear={gear} 失败={result.Error}");
            Assert.Equal(fixture.Payload, await File.ReadAllBytesAsync(dest));
            CsvRow("最小段长", gear.ToString(), "1048576", "SegmentPlanner.cs:17",
                sw.Elapsed.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture), "elapsed_ms",
                PayloadSize, 1, $"initial_segments={expectedSegments} 负载=calib-big 8MiB");
        }
    }

    // ---------- 3) 段请求超时（RequestTimeout=30s) ----------

    /// <summary>挡位 {5s,30s} /calib-slow 首块后延迟 6s:5s→Timeout 优雅失败；30s→正常完成+全字节匹配。</summary>
    [Fact]
    public async Task Calibration_RequestTimeout_Gears()
    {
        var fixture = s_fixture.Value;
        foreach (var gearSec in new[] { 5, 30 })
        {
            var dest = TempRoot.NewFilePath("swdm-d3a-to-", $"g{gearSec}.bin");
            var downloader = new HttpSegmentDownloader(new HttpClient(), new JsonResumeStore(),
                maxParallel: 2, requestTimeout: TimeSpan.FromSeconds(gearSec));
            var sw = Stopwatch.StartNew();
            var result = await downloader.DownloadAsync(
                new HttpDownloadRequest($"{fixture.BaseAddress}/calib-slow?delayMs=6000", dest));
            sw.Stop();

            if (gearSec == 5)
            {
                Assert.False(result.IsOk, "5s 挡位意外成功（慢读流应触发超时作用域）");
                Assert.Equal(SteamError.Timeout, result.Error);
                CsvRow("段请求超时", gearSec.ToString(), "30", "HttpSegmentDownloader.cs:53/57",
                    "1", "timeout_triggered", PayloadSize, 1,
                    $"elapsed_ms={sw.Elapsed.TotalMilliseconds:F0} 慢端点首块延迟 6s=Timeout 优雅分离");
            }
            else
            {
                Assert.True(result.IsOk, $"30s 挡位失败={result.Error}");
                Assert.Equal(fixture.Payload, await File.ReadAllBytesAsync(dest));
                CsvRow("段请求超时", gearSec.ToString(), "30", "HttpSegmentDownloader.cs:53/57",
                    "0", "timeout_triggered", PayloadSize, 1,
                    $"elapsed_ms={sw.Elapsed.TotalMilliseconds:F0} 6s 延迟在窗内=正常完成");
            }
        }
    }

    // ---------- 4) 重叠字节（OverlapBytes=16, D4.8 锁定区间 16-64) ----------

    /// <summary>挡位 {16,32,64}:拼接点校验全过+8MiB 全字节匹配（integrity 通过=1)。</summary>
    [Fact]
    public async Task Calibration_Overlap_Gears()
    {
        var fixture = s_fixture.Value;
        foreach (var gear in new[] { 16, 32, 64 })
        {
            var dest = TempRoot.NewFilePath("swdm-d3a-ov-", $"g{gear}.bin");
            var downloader = new HttpSegmentDownloader(new HttpClient(), new JsonResumeStore(), maxParallel: 8)
            {
                Overlap = gear
            };
            var sw = Stopwatch.StartNew();
            var result = await downloader.DownloadAsync(
                new HttpDownloadRequest($"{fixture.BaseAddress}/calib-big", dest));
            sw.Stop();
            Assert.True(result.IsOk, $"gear={gear} 失败={result.Error}");
            Assert.Equal(fixture.Payload, await File.ReadAllBytesAsync(dest));
            CsvRow("重叠字节", gear.ToString(), "16", "HttpSegmentDownloader.cs:22",
                "1", "integrity_full_byte_match", PayloadSize, 1,
                $"elapsed_ms={sw.Elapsed.TotalMilliseconds:F1} 负载=calib-big 8MiB");
        }
    }

    // ---------- 5) 调度并发槽（DefaultMaxConcurrent=2) ----------

    /// <summary>挡位 {1,2,3,4} 槽位×6 任务×350ms stub:峰值并发≤槽位（不变量）+实际并发观察+非串行耗时。</summary>
    [Fact]
    public async Task Calibration_Scheduler_Concurrency_Gears()
    {
        foreach (var gear in new[] { 1, 2, 3, 4 })
        {
            var probe = new ConcurrencyProbe();

            await using var queue = new DownloadQueue();
            await using var scheduler = new DownloadScheduler(queue,
                async (entry, ct) =>
                {
                    probe.Enter();
                    try { await Task.Delay(350, ct); }
                    finally { probe.Exit(); }
                    return true;
                },
                maxConcurrent: gear);

            var entries = new List<DownloadTaskEntry>();
            for (var i = 0; i < 6; i++)
                entries.Add(await queue.EnqueueAsync(NewStubTask($"sch-g{gear}-{i}")));

            var sw = Stopwatch.StartNew();
            var allDone = SpinWaitFor(
                () => entries.All(e => e.State == DownloadState.Completed),
                TimeSpan.FromSeconds(20));
            sw.Stop();

            Assert.True(allDone,
                $"gear={gear} 未全部完成 states=[{string.Join(",", entries.Select(e => e.State.ToString()))}]");
            Assert.True(probe.Peak <= gear, $"gear={gear} 峰值并发={probe.Peak} 超过槽位上限");
            Assert.True(probe.Peak >= Math.Min(2, gear), $"gear={gear} 峰值并发={probe.Peak} 未观察到实际并发");
            if (gear >= 2)
                Assert.True(sw.Elapsed.TotalMilliseconds < 6 * 350 * 0.9,
                    $"gear={gear} 耗时={sw.Elapsed.TotalMilliseconds:F0}ms 未优于串行（6x350ms=2100ms)");

            CsvRow("调度并发槽", gear.ToString(), "2", "DownloadScheduler.cs:18",
                probe.Peak.ToString(), "peak_active_tasks", 0, 6,
                $"elapsed_ms={sw.Elapsed.TotalMilliseconds:F0} stub=6任务x350ms（结构测非带宽）");
        }
    }

    // ---------- 6) 限速突发窗（BurstSeconds=0.1,private const 无注入点=行为反推） ----------

    /// <summary>rate=2000B/s→突发容量=200B:首次 Wait(200) 立即；第二次 Wait(200)≈100ms（200B@2000B/s=0.1s 标称）。</summary>
    [Fact]
    public async Task Calibration_BurstWindow_Behavior()
    {
        var limiter = new TokenBucketSpeedLimiter(bytesPerSecond: 2000);

        var first = Stopwatch.StartNew();
        await limiter.WaitAsync(200);
        first.Stop();

        var second = Stopwatch.StartNew();
        await limiter.WaitAsync(200);
        second.Stop();

        Assert.True(first.Elapsed.TotalMilliseconds < 50,
            $"首次等待={first.Elapsed.TotalMilliseconds:F1}ms 非立即（突发容量未生效）");
        Assert.InRange(second.Elapsed.TotalMilliseconds, 85, 115);

        CsvRow("限速突发窗", "n/a", "0.1", "TokenBucketSpeedLimiter.cs:37",
            (second.Elapsed.TotalMilliseconds / 1000.0).ToString("F4", CultureInfo.InvariantCulture),
            "derived_burst_seconds", 0, 1,
            $"first_wait_ms={first.Elapsed.TotalMilliseconds:F1} second_wait_ms={second.Elapsed.TotalMilliseconds:F1} rate=2000B/s borrow=200B");
    }

    // ---------- 7) UI 节流窗（DefaultProgressThrottleMs=100) ----------

    /// <summary>挡位 {25,50,100,250}ms:500 样本@~2ms（busy-loop 规避 Task.Delay 15.6ms 分辨率）+
    /// 尾帧必达+交付数在 span/window±slack 内+最小交付间隔≥窗*0.9。</summary>
    [Fact]
    public async Task Calibration_ThrottleWindow_Gears()
    {
        foreach (var gear in new[] { 25, 50, 100, 250 })
        {
            var delivered = new List<(long Ticks, ulong Bytes)>();
            var deliveredGate = new object();
            var taskId = new DownloadTaskId(Guid.NewGuid());

            await using var bus = new DownloadEventBus(progressThrottleMs: gear);
            bus.Subscribe(s =>
            {
                lock (deliveredGate) delivered.Add((DateTime.UtcNow.Ticks, s.BytesReceived));
                return Task.CompletedTask;
            });

            var sw = Stopwatch.StartNew();
            const int samples = 500;
            for (var i = 1; i <= samples; i++)
            {
                await bus.ReportProgressAsync(taskId, (ulong)(i * 1000), 500000, DownloadState.Downloading);
                var deadline = sw.ElapsedTicks + TimeSpan.TicksPerMillisecond * 2;
                while (sw.ElapsedTicks < deadline) Thread.SpinWait(20);
            }
            var spanMs = sw.Elapsed.TotalMilliseconds;

            // 尾帧必达（源停发后最后样本=Timer flush 保证）
            await bus.ReportProgressAsync(taskId, 999000, 500000, DownloadState.Downloading);
            await Task.Delay(gear + 200);

            int count;
            double minIntervalMs;
            ulong lastBytes;
            lock (deliveredGate)
            {
                count = delivered.Count;
                minIntervalMs = delivered.Count > 1
                    ? Enumerable.Range(1, delivered.Count - 1)
                        .Min(k => (delivered[k].Ticks - delivered[k - 1].Ticks) / (double)TimeSpan.TicksPerMillisecond)
                    : double.MaxValue;
                lastBytes = delivered.Count > 0 ? delivered[^1].Bytes : 0UL;
            }

            var expected = (int)(spanMs / gear);
            Assert.True(count >= 2 && count <= expected + 5,
                $"gear={gear}ms 交付数={count} 期望≈{expected}(span={spanMs:F0}ms) 节流失效或越界");
            Assert.Equal(999000UL, lastBytes);
            Assert.True(minIntervalMs >= gear * 0.9,
                $"gear={gear}ms 最小交付间隔={minIntervalMs:F1}ms < {gear * 0.9:F1}ms");

            CsvRow("UI节流窗", gear.ToString(), "100", "DownloadEventBus.cs:19",
                count.ToString(), "delivered_count_of_500", 0, samples,
                $"span_ms={spanMs:F0} min_interval_ms={minIntervalMs:F1} tail_bytes=999000");
        }
    }

    // ---------- 8) EMA alpha（DefaultAlpha=0.4) ----------

    /// <summary>挡位 {0.2,0.4,0.6,0.8} 合成阶梯：10 样本@1000B/s→30 样本@100B/s（固定 sampleUtc=确定性）。
    /// 阶跃后首速度=alpha*100+(1-alpha)*1000;收敛步数（|speed-100|&lt;5）随 alpha 单调递减。</summary>
    [Fact]
    public void Calibration_Ema_Alpha_Smoothing()
    {
        var oneStep = new Dictionary<double, double>();
        var convSteps = new Dictionary<double, int>();

        foreach (var alpha in new[] { 0.2, 0.4, 0.6, 0.8 })
        {
            var post = PostStepSpeeds(alpha);
            Assert.Equal(30, post.Count);

            var expectedOneStep = alpha * 100 + (1 - alpha) * 1000;
            Assert.Equal(expectedOneStep, post[0], 2); // 确定性合成=精确断言
            oneStep[alpha] = post[0];

            var steps = post.Select((s, i) => (Speed: s, Index: i))
                .First(x => Math.Abs(x.Speed - 100) < 5).Index + 1;
            Assert.True(steps <= 30, $"alpha={alpha} 收敛步数={steps}>30 样本不足");
            convSteps[alpha] = steps;

            var rmse = Math.Sqrt(post.Average(s => (s - 100) * (s - 100)));
            CsvRow("EMA alpha", alpha.ToString(CultureInfo.InvariantCulture), "0.4", "ProgressTracker.cs:20",
                post[0].ToString("F2", CultureInfo.InvariantCulture), "post_step1_speed_Bps", 0, 40,
                $"conv_steps_5pct={steps} rmse={rmse:F1} 合成阶梯 1000B/s→100B/s");
        }

        Assert.True(convSteps[0.2] > convSteps[0.4] && convSteps[0.4] > convSteps[0.6]
                    && convSteps[0.6] > convSteps[0.8],
            $"收敛步数非单调递减={string.Join("/", convSteps.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}:{kv.Value}"))}");
        Assert.True(oneStep[0.8] < oneStep[0.4] && oneStep[0.4] < oneStep[0.2],
            "alpha 越大阶跃后首速度应越贴近瞬时真值 100");
    }

    // ---------- 9) steamcmd 偏差阈值（DeviationThreshold=0.15) ----------

    /// <summary>挡位 {0.00..0.30} 含 0.14/0.16 边界：BytesDone=1000 EstimatedBytes=1000*(1+d)→
    /// d&gt;0.15 触发降级（消息含"偏差"）;d≤0.15 正常完成（消息无"偏差"）。</summary>
    [Fact]
    public async Task Calibration_DeviationThreshold_Boundary()
    {
        const long bytesDone = 1000;
        foreach (var d in new[] { 0.00, 0.05, 0.10, 0.14, 0.16, 0.20, 0.30 })
        {
            var est = bytesDone + (long)(bytesDone * d);
            var runner = new StubRunner
            {
                Behavior = (req, p, ct) => Task.FromResult(Result<SteamCmdRunResult, SteamError>.Ok(
                    new SteamCmdRunResult(SteamCmdOutcome.Success, "content",
                        BytesDone: bytesDone, EstimatedBytes: est, "ok", 1.0)))
            };
            await using var bus = new DownloadEventBus(progressThrottleMs: 1);
            var provider = new SteamCmdProvider(new StubDeployer(), runner, bus, new StubBreaker());

            var entry = ManuallyStartedEntry();
            var ok = await provider.ExecuteAsync(entry, CancellationToken.None);
            var latest = bus.GetLatest(entry.Task.Id)!;
            Assert.True(ok, $"gear={d} 执行失败：{latest.Message}");
            var request = Assert.Single(runner.Requests);
            Assert.Equal(entry.Task.AppId, request.App);
            Assert.Equal(entry.Task.Item.Id, request.ItemId);
            var published = Path.Combine(entry.Task.DestinationDirectory, "payload.bin");
            Assert.True(File.Exists(published), $"gear={d} 完成后缺少发布内容");
            Assert.Equal(bytesDone, new FileInfo(published).Length);
            Assert.Equal(DownloadState.Completed, latest.State);
            var triggered = (latest.Message ?? string.Empty).Contains("偏差");
            Assert.Equal(d > 0.15, triggered);

            CsvRow("steamcmd偏差阈值", d.ToString(CultureInfo.InvariantCulture), "0.15",
                "SteamCmdProvider.cs:30-31", triggered ? "1" : "0", "degradation_triggered", bytesDone, 1,
                $"BytesDone={bytesDone} EstimatedBytes={est} 边界 0.14=未触发 0.16=触发 staging按请求身份写入且真实发布");
        }
    }

    // ---------- csv 自检（方法名字母序最后=所有 Calibration_* 已写行） ----------

    /// <summary>判据=csv 9 参数逐行覆盖（param 列 9 个参数名齐全+行数≥9)。</summary>
    [Fact]
    public async Task Verify_Csv_RowCoverage()
    {
        Assert.True(File.Exists(s_csvPath), $"csv 不存在={s_csvPath}");
        var lines = await File.ReadAllLinesAsync(s_csvPath);
        var rows = lines.Skip(1).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        Assert.True(rows.Count >= 9, $"csv 数据行数={rows.Count} < 9");
        var present = rows.Select(l => l.Split(',')[0]).ToHashSet();
        foreach (var expected in new[]
                 {
                     "段并发上限", "最小段长", "段请求超时", "重叠字节", "调度并发槽",
                     "限速突发窗", "UI节流窗", "EMA alpha", "steamcmd偏差阈值"
                 })
            Assert.Contains(expected, present);
    }

    // ---------- 工具 ----------

    private static List<double> PostStepSpeeds(double alpha)
    {
        var tracker = new ProgressTracker(new DownloadTaskId(Guid.NewGuid()));
        var t0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var samples = new List<(DateTime T, ulong Bytes)>();
        var bytes = 0UL;
        for (var i = 1; i <= 10; i++) // 1000 B/s @50ms 采样
        {
            bytes += 50;
            samples.Add((t0.AddMilliseconds(50 * i), bytes));
        }
        for (var i = 1; i <= 30; i++) // 阶跃到 100 B/s @50ms（alpha=0.2 收敛 23 步≤30)
        {
            bytes += 5;
            samples.Add((t0.AddMilliseconds(50 * (10 + i)), bytes));
        }

        var speeds = new List<double>();
        foreach (var (t, b) in samples)
        {
            var snap = tracker.Sample(b, null, null, null, null, t, alpha);
            speeds.Add(snap.SpeedBytesPerSec);
        }
        return speeds.Skip(10).ToList(); // 阶跃后 30 个速度
    }

    private static DownloadTask NewStubTask(string tag)
    {
        var item = new WorkshopItem(new PublishedFileId(17906), new AppId(4000), $"stub-{tag}")
        {
            FileSize = null
        };
        var destDir = TempRoot.NewDir($"swdm-d3a-{tag}-");
        return new DownloadTask(new DownloadTaskId(Guid.NewGuid()), item, new AppId(4000), destDir)
        {
            Provider = DownloadProvider.SteamCmd
        };
    }

    private static DownloadTaskEntry ManuallyStartedEntry()
    {
        var item = new WorkshopItem(new PublishedFileId(17906), new AppId(4000), "calib")
        {
            FileSize = null
        };
        var task = new DownloadTask(new DownloadTaskId(Guid.NewGuid()), item, new AppId(4000),
            Path.Combine(s_asciiRoot, "content", Guid.NewGuid().ToString("N")))
        {
            Provider = DownloadProvider.SteamCmd
        };
        var entry = new DownloadTaskEntry(task);
        entry.TransitionTo(DownloadState.Queued);
        entry.TransitionTo(DownloadState.Preparing);
        entry.TransitionTo(DownloadState.Downloading);
        return entry;
    }

    private static bool SpinWaitFor(Func<bool> predicate, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (predicate()) return true;
            Thread.Sleep(15);
        }
        return predicate();
    }

    private static void CsvRow(string param, string gear, string constValue, string location,
        string measured, string metric, long payloadBytes, int samples, string note)
    {
        var line = string.Join(",",
            param, gear, constValue, location, measured, metric,
            payloadBytes.ToString(CultureInfo.InvariantCulture),
            samples.ToString(CultureInfo.InvariantCulture),
            note.Replace(',', ';'));
        lock (s_csvGate) File.AppendAllText(s_csvPath, line + Environment.NewLine);
    }

    // 复制自 HttpSegmentKestrelTests.TryParseRange（校准基座自洽=不依赖他测试类 internal）
    private static bool TryParseRange(string header, long total, out long start, out long end)
    {
        start = end = 0;
        if (string.IsNullOrEmpty(header) || !header.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase))
            return false;
        var spec = header.Substring("bytes=".Length).Trim();
        var dash = spec.IndexOf('-');
        if (dash <= 0) return false;
        if (!long.TryParse(spec.AsSpan(0, dash), out start)) return false;
        var endPart = spec.Substring(dash + 1);
        end = string.IsNullOrEmpty(endPart) ? total - 1 : long.Parse(endPart);
        end = Math.Min(end, total - 1);
        return start <= end && start < total;
    }

    private sealed class ConcurrencyProbe
    {
        public int Active;
        public int Peak;

        public void Enter()
        {
            var c = Interlocked.Increment(ref Active);
            int seen;
            do
            {
                seen = Volatile.Read(ref Peak);
                if (c <= seen) return;
            } while (Interlocked.CompareExchange(ref Peak, c, seen) != seen);
        }

        public void Exit() => Interlocked.Decrement(ref Active);
    }

    /// <summary>本地 Kestrel 负载（禁公网）：/calib-big=8MiB Range 直出；/calib-slow=首块后可配延迟。</summary>
    private sealed class CalibrationFixture : IDisposable
    {
        public readonly byte[] Payload = new byte[PayloadSize];
        public readonly string BaseAddress;
        private readonly WebApplication _app;

        public CalibrationFixture()
        {
            for (var i = 0; i < Payload.Length; i++) Payload[i] = (byte)(i % 251); // 确定性内容=可逐字节比对

            var builder = WebApplication.CreateBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.UseUrls("http://127.0.0.1:0"); // 随机端口=禁公网/无冲突
            _app = builder.Build();

            _app.MapGet("/calib-big",
                () => Results.File(Payload, "application/octet-stream", "calib.bin",
                    enableRangeProcessing: true));

            _app.MapGet("/calib-slow", async ctx =>
            {
                var rangeHeader = ctx.Request.Headers.Range.ToString();
                if (!TryParseRange(rangeHeader, Payload.Length, out var start, out var end))
                {
                    ctx.Response.StatusCode = 200;
                    ctx.Response.ContentLength = Payload.Length;
                    await ctx.Response.Body.WriteAsync(Payload);
                    return;
                }
                var delayMs = 0;
                if (ctx.Request.Query.TryGetValue("delayMs", out var d)
                    && int.TryParse(d.ToString(), out var dv))
                    delayMs = dv;

                ctx.Response.StatusCode = 206;
                ctx.Response.Headers.AcceptRanges = "bytes";
                ctx.Response.Headers.ContentRange = $"bytes {start}-{end}/{Payload.Length}";
                ctx.Response.ContentLength = end - start + 1;
                ctx.Response.ContentType = "application/octet-stream";

                var pos = start;
                var first = true;
                while (pos <= end)
                {
                    var take = (int)Math.Min(64 * 1024, end - pos + 1);
                    await ctx.Response.Body.WriteAsync(Payload.AsMemory((int)pos, take));
                    if (first) // 首块flush头后延迟=读流卡顿（header 阶段不卡）
                    {
                        if (delayMs > 0) await Task.Delay(delayMs);
                        first = false;
                    }
                    pos += take;
                }
            });

            _app.Start();
            BaseAddress = _app.Urls.First();
        }

        public void Dispose()
        {
            try { _app.StopAsync().Wait(TimeSpan.FromSeconds(5)); } catch { }
            (_app as IDisposable).Dispose();
        }
    }

    // ---------- steamcmd 桩（复制自 SteamCmdProviderTests 形状） ----------

    private sealed class StubDeployer : ISteamCmdDeployer
    {
        public SteamCmdDeployment? Current { get; } =
            new(Path.Combine(s_asciiRoot, "engine", Guid.NewGuid().ToString("N"), "steamcmd.exe"),
                "1788292693", "sha-baseline", 774825, DateTimeOffset.UtcNow);

        public Task<Result<SteamCmdDeployment, SteamError>> EnsureAsync(CancellationToken ct = default)
            => Task.FromResult(Result<SteamCmdDeployment, SteamError>.Ok(Current!));
    }

    private sealed class StubRunner : ISteamCmdRunner
    {
        public List<SteamCmdRunRequest> Requests { get; } = new();

        public Func<SteamCmdRunRequest, IProgress<SteamCmdProgress>, CancellationToken,
            Task<Result<SteamCmdRunResult, SteamError>>>? Behavior { get; set; }

        public async Task<Result<SteamCmdRunResult, SteamError>> DownloadAsync(SteamCmdRunRequest request,
            IProgress<SteamCmdProgress>? progress = null, CancellationToken ct = default,
            ISteamCmdLineObserver? observer = null)
        {
            lock (Requests) Requests.Add(request);
            var result = Behavior is null
                ? Result<SteamCmdRunResult, SteamError>.Ok(
                    new SteamCmdRunResult(SteamCmdOutcome.Success,
                        Path.Combine(request.InstallDir, "content"), 90_000, 90_000, "ok", 1.0))
                : await Behavior(request, progress!, ct);
            if (result.IsOk && result.Value!.Outcome == SteamCmdOutcome.Success && !ct.IsCancellationRequested)
            {
                var staged = Path.Combine(request.InstallDir, "steamapps", "workshop", "content",
                    request.App.Value.ToString(CultureInfo.InvariantCulture),
                    request.ItemId.Value.ToString(CultureInfo.InvariantCulture));
                Directory.CreateDirectory(staged);
                await File.WriteAllBytesAsync(Path.Combine(staged, "payload.bin"),
                    new byte[checked((int)result.Value.BytesDone)], ct);
            }
            return result;
        }
    }

    private sealed class StubBreaker : ICircuitBreaker
    {
        public bool Open { get; set; }
        public int Failures { get; private set; }
        public int Successes { get; private set; }
        public bool IsOpen(string bucket) => Open;
        public void RecordSuccess(string bucket) => Successes++;
        public void RecordFailure(string bucket) => Failures++;
    }
}
