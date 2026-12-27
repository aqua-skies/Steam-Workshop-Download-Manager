// SWDM 2.1 SN-8/RS-2 新闻域三阶段白天重标定（steam-net.md §5.2 / DEV_PLAN §3.3 SN-8）
// A 指纹基线：指纹头四件套（SteamHttpHeaders 单一常量源，不复制）+ 0 间隔连发 20 发探 api 域门控
// B 间隔梯度：{50,100,250,1000}ms × 3 rep（rep 前 120s 静置），判据沿用 calibration_1 方法学
//   （错误率<2% + 无 ≥10% 增益取最小档）
// C 熔断标定：真实 CircuitBreaker + SystemTimeProvider，注入失败测 {3,5}×{15,30,60}s
//   半开成功率与恢复时间（纯本地，无网络）
// 独立控制台程序（不入 sln，同 CalibBench 先例）。输出：swdm2/docs/calibration_3.csv + calibration_3.json
// 网络：api.steampowered.com 本机直连可用（W2-C 实测拓扑）；SWDM2_SN_PROXY 环境变量可覆盖（空=直连）
// 纪律：全部请求一律指纹头（不诱导限流）；单次运行单出口 IP；不 commit。
using System.Diagnostics;
using System.Text.Json;
using Swdm2.Steam.Resilience;
using Swdm2.Steam.Web;

// ---------- 配置 ----------
const string NewsUrl = "https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid=440&count=1&maxlength=100";
const int PhaseARequests = 20;
int[] phaseBIntervalsMs = { 50, 100, 250, 1000 };
const int PhaseBReqsPerRep = 20;
const int PhaseBReps = 3;
const int QuiesceBeforeRepSec = 120; // rep 前 120s 静置（兼作档间冷却）
int[] cbThresholds = { 3, 5 };
int[] cbCooldownsSec = { 15, 30, 60 };
const int CbPollMaxWaitSec = 120; // 单次恢复轮询上限（>60s 最大冷却+裕度）

var phaseArg = args.FirstOrDefault(a => a.StartsWith("--phase="))?["--phase=".Length..] ?? "all";
var proxy = Environment.GetEnvironmentVariable("SWDM2_SN_PROXY") ?? "";
var docsDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "docs"));
Directory.CreateDirectory(docsDir);
var csvPath = Path.Combine(docsDir, "calibration_3.csv");
File.WriteAllText(csvPath, "idx,phase,candidate,rep,req,status,ms,len,gap_ms,result,note,ts\n");
var records = new List<Rec>();
var phaseCResults = new List<ComboResult>();
var swAll = Stopwatch.StartNew();
int idx = 0;

// ---------- HttpClient：指纹头四件套，取自产品常量（XD7 不复制） ----------
var handler = new SocketsHttpHandler
{
    PooledConnectionLifetime = TimeSpan.FromMinutes(2),
    AutomaticDecompression = System.Net.DecompressionMethods.None,
    Proxy = string.IsNullOrEmpty(proxy) ? null : new System.Net.WebProxy(proxy, false),
};
using var fpHttp = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
fpHttp.DefaultRequestHeaders.Add(SteamHttpHeaders.Names.UserAgent, SteamHttpHeaders.UserAgent);
fpHttp.DefaultRequestHeaders.Add(SteamHttpHeaders.Names.Accept, SteamHttpHeaders.Accept);
fpHttp.DefaultRequestHeaders.Add(SteamHttpHeaders.Names.AcceptLanguage, SteamHttpHeaders.AcceptLanguage);
fpHttp.DefaultRequestHeaders.Add(SteamHttpHeaders.Names.XRequestedWith, SteamHttpHeaders.XRequestedWith);

// ---------- 环境标注 ----------
var envExitIp = "(unmeasured)";
try
{
    using var ipProbe = new HttpClient(new SocketsHttpHandler { Proxy = string.IsNullOrEmpty(proxy) ? null : new System.Net.WebProxy(proxy, false) }) { Timeout = TimeSpan.FromSeconds(15) };
    envExitIp = ipProbe.GetStringAsync("https://api.ipify.org").GetAwaiter().GetResult().Trim();
}
catch (Exception ex) { envExitIp = $"probe-failed:{ex.GetType().Name}"; }
Log("env", 0, 0, 0, 200, 0, 0, "env", $"exit-ip={envExitIp}; proxy={(string.IsNullOrEmpty(proxy) ? "direct" : proxy)}; utc={DateTime.UtcNow:O}; headers=SteamHttpHeaders(4-piece)");

// ---------- 请求原语 ----------
async Task<(int status, long ms, long len)> OneNewsRequestAsync()
{
    var sw = Stopwatch.StartNew();
    try
    {
        using var resp = await fpHttp.GetAsync(NewsUrl, HttpCompletionOption.ResponseHeadersRead);
        var len = resp.Content.Headers.ContentLength ?? (await resp.Content.ReadAsByteArrayAsync()).Length;
        return ((int)resp.StatusCode, sw.ElapsedMilliseconds, len);
    }
    catch (Exception)
    {
        return (-1, sw.ElapsedMilliseconds, 0);
    }
}

void Log(string phase, int candidate, int rep, int req, int status, long ms, long len, string result, string note)
{
    var gap = records.Count > 0 ? (long)(DateTime.UtcNow - records[^1].TsUtc).TotalMilliseconds : -1;
    var r = new Rec(idx++, phase, candidate, rep, req, status, ms, len, gap, result, note, DateTime.UtcNow);
    records.Add(r);
    File.AppendAllText(csvPath, $"{r.Idx},{r.Phase},{r.Candidate},{r.Rep},{r.Req},{r.Status},{r.Ms},{r.Len},{r.GapMs},{r.Result},{Escape(r.Note)},{r.TsUtc:O}\n");
    Console.WriteLine($"[{phase} c={candidate} r={rep} q={req}] status={status} ms={ms} len={len} gap={gap} {result} {note}");
}

string Escape(string s) => s.Replace(",", ";").Replace("\"", "'").Replace("\n", " ").Replace("\r", "");

// ---------- Phase A：指纹基线（0 间隔连发 20 发） ----------
if (phaseArg is "all" or "a")
{
    Console.WriteLine($"== Phase A start (fingerprint baseline, {PhaseARequests} shots, 0 interval) ==");
    _ = await OneNewsRequestAsync(); // 预热连接（不计入统计，排除冷启动首发延迟）
    for (int q = 1; q <= PhaseARequests; q++)
    {
        var (status, ms, len) = await OneNewsRequestAsync();
        var ok = status == 200;
        Log("A-fingerprint", 0, 1, q, status, ms, len, ok ? "ok" : "fail", ok ? "" : "non-200-or-exception");
    }
    var aOks = records.Where(r => r.Phase == "A-fingerprint" && r.Status == 200).ToList();
    Console.WriteLine($"== Phase A done: 200={aOks.Count}/{PhaseARequests}, avg_ms={(aOks.Count > 0 ? aOks.Select(r => r.Ms).Average() : -1):F0}, max_ms={(aOks.Count > 0 ? aOks.Max(r => r.Ms) : -1)} ==");
}

// ---------- Phase B：间隔梯度 {50,100,250,1000}ms × 3 rep ----------
if (phaseArg is "all" or "b")
{
    Console.WriteLine("== Phase B start (interval gradient, rep quiesce 120s) ==");
    foreach (var interval in phaseBIntervalsMs)
    {
        for (var rep = 1; rep <= PhaseBReps; rep++)
        {
            Console.WriteLine($"-- interval={interval}ms rep={rep}: quiescing {QuiesceBeforeRepSec}s --");
            await Task.Delay(TimeSpan.FromSeconds(QuiesceBeforeRepSec));
            for (int q = 1; q <= PhaseBReqsPerRep; q++)
            {
                var (status, ms, len) = await OneNewsRequestAsync();
                var ok = status == 200;
                Log("B-interval", interval, rep, q, status, ms, len, ok ? "ok" : "fail", ok ? "" : "non-200-or-exception");
                if (q < PhaseBReqsPerRep)
                    await Task.Delay(TimeSpan.FromMilliseconds(interval));
            }
            var repOk = records.Count(r => r.Phase == "B-interval" && r.Candidate == interval && r.Rep == rep && r.Status == 200);
            Console.WriteLine($"-- interval={interval}ms rep={rep}: 200={repOk}/{PhaseBReqsPerRep} --");
        }
    }
    Console.WriteLine("== Phase B done ==");
}

// ---------- Phase C：熔断注入失败标定（真实 CircuitBreaker，本地无网络） ----------
if (phaseArg is "all" or "c")
{
    Console.WriteLine("== Phase C start (CircuitBreaker injected-failure, {3,5}×{15,30,60}s) ==");
    foreach (var threshold in cbThresholds)
    {
        foreach (var cooldownSec in cbCooldownsSec)
        {
            var bucket = $"sn-calib-{threshold}-{cooldownSec}";
            var breaker = new CircuitBreaker(SystemTimeProvider.Instance, threshold: threshold, cooldownMs: cooldownSec * 1000);
            var combo = new ComboResult(threshold, cooldownSec, bucket);

            // 周期 1：连续失败至阈值 → 开态 → 轮询至半开放行（测恢复时间）→ 成功 → 关闭
            for (int i = 0; i < threshold; i++) breaker.RecordFailure(bucket);
            combo.OpenAfterFailures = breaker.IsOpen(bucket);
            var (recoveryMs, polled) = await PollUntilHalfOpenAsync(breaker, bucket);
            combo.RecoveryMsCycle1 = recoveryMs;
            combo.HalfOpenAllowedCycle1 = polled;
            breaker.RecordSuccess(bucket); // 半开试探成功
            combo.ClosedAfterHalfOpenSuccess = !breaker.IsOpen(bucket);

            // 周期 2：再次开 → 等恢复 → 半开试探失败 → 应重新开 + 重新计时 → 再等恢复（验证重计时）
            for (int i = 0; i < threshold; i++) breaker.RecordFailure(bucket);
            combo.OpenRefail = breaker.IsOpen(bucket);
            var (recovery2, _) = await PollUntilHalfOpenAsync(breaker, bucket);
            combo.RecoveryMsBeforeHalfFail = recovery2;
            breaker.RecordFailure(bucket); // 半开试探失败
            combo.ReopenAfterHalfOpenFailure = breaker.IsOpen(bucket);
            var (recovery3, allowed3) = await PollUntilHalfOpenAsync(breaker, bucket);
            combo.RecoveryMsAfterRetimed = recovery3;
            combo.HalfOpenAllowedAfterRetimed = allowed3;
            breaker.RecordSuccess(bucket);
            combo.ClosedFinal = !breaker.IsOpen(bucket);

            combo.Pass = combo.OpenAfterFailures && combo.ClosedAfterHalfOpenSuccess && combo.ReopenAfterHalfOpenFailure
                        && combo.HalfOpenAllowedAfterRetimed && combo.ClosedFinal;
            phaseCResults.Add(combo);
            Log("C-breaker", threshold * 1000 + cooldownSec, 1, 1, combo.Pass ? 200 : 500, recoveryMs, 0,
                combo.Pass ? "ok" : "fail",
                $"t={threshold} cd={cooldownSec}s rec1={recoveryMs}ms rec_retimed={recovery3}ms reopen={combo.ReopenAfterHalfOpenFailure} closed_final={combo.ClosedFinal}");
            Console.WriteLine($"-- C combo t={threshold} cd={cooldownSec}s: pass={combo.Pass} rec1={recoveryMs}ms rec_after_retimed={recovery3}ms --");
        }
    }
    Console.WriteLine("== Phase C done ==");
}

// ---------- 汇总 JSON ----------
var phaseARows = records.Where(r => r.Phase == "A-fingerprint").ToList();
var phaseASum = new
{
    shots = phaseARows.Count,
    ok = phaseARows.Count(r => r.Status == 200),
    fail = phaseARows.Count(r => r.Status != 200),
    err_rate = $"{(phaseARows.Count(r => r.Status != 200) * 100.0 / Math.Max(1, phaseARows.Count)):F1}%",
    avg_ms = phaseARows.Any() ? phaseARows.Select(r => r.Ms).Average() : 0,
    min_ms = phaseARows.Any() ? phaseARows.Min(r => r.Ms) : 0,
    max_ms = phaseARows.Any() ? phaseARows.Max(r => r.Ms) : 0,
    gap_min_ms = phaseARows.Where(r => r.GapMs >= 0).Any() ? phaseARows.Where(r => r.GapMs >= 0).Min(r => r.GapMs) : -1,
    gap_avg_ms = phaseARows.Where(r => r.GapMs >= 0).Any() ? phaseARows.Where(r => r.GapMs >= 0).Select(r => (double)r.GapMs).Average() : -1,
    statuses = string.Join(",", phaseARows.Select(r => r.Status).Distinct().OrderBy(x => x)),
};
var phaseBSum = phaseBIntervalsMs.Select(interval =>
{
    var rows = records.Where(r => r.Phase == "B-interval" && r.Candidate == interval).ToList();
    var byRep = Enumerable.Range(1, PhaseBReps).Select(rep =>
    {
        var rr = rows.Where(r => r.Rep == rep).ToList();
        return new
        {
            rep,
            ok = rr.Count(r => r.Status == 200),
            total = rr.Count,
            err_rate = $"{(rr.Count(r => r.Status != 200) * 100.0 / Math.Max(1, rr.Count)):F1}%",
            avg_ms = rr.Any() ? rr.Select(r => r.Ms).Average() : 0,
        };
    });
    return new
    {
        interval_ms = interval,
        total = rows.Count,
        ok = rows.Count(r => r.Status == 200),
        err_rate = $"{(rows.Count(r => r.Status != 200) * 100.0 / Math.Max(1, rows.Count)):F1}%",
        avg_ms = rows.Any() ? rows.Select(r => r.Ms).Average() : 0,
        reps = byRep,
    };
});
var json = new
{
    meta = new
    {
        generated = DateTimeOffset.Now.ToString("O"),
        task = "SWDM 2.1 SN-8/RS-2 新闻域三阶段重标定（steam-net 波次1）",
        bench = "tools/Swdm2.SnCalib（独立控制台，不入 sln）",
        env = new { exit_ip = envExitIp, proxy = string.IsNullOrEmpty(proxy) ? "direct" : proxy, endpoint = NewsUrl, headers = "SteamHttpHeaders 4-piece（产品常量源引用）" },
        discipline = "经验复验纪律：参数类结论一律标「实测标定值」；判据=错误率<2% + 无 ≥10% 增益取最小档；单出口 IP 单次运行",
        elapsed_sec = swAll.Elapsed.TotalSeconds,
    },
    phaseA = phaseASum,
    phaseB = phaseBSum,
    phaseC = phaseCResults,
    verdict_notes = new[]
    {
        "参数类结论一律标「实测标定值」；本机单出口 IP 单次运行，跨环境须复测（calibration_1 局限纪律同源）",
        "api 域 GetNewsForApp 匿名 200 基线=Phase A；news bucket 起点候选取错误率<2% 的最小档（先问能否更短/更小）",
        "Phase C=纯本地 CircuitBreaker 行为验证（真实生产类 SystemTimeProvider），恢复时间=冷却参数的行为实测，非网络量",
    },
};
File.WriteAllText(Path.Combine(docsDir, "calibration_3.json"), JsonSerializer.Serialize(json, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"== ALL DONE elapsed={swAll.Elapsed.TotalSeconds:F0}s; csv={csvPath}; json={Path.Combine(docsDir, "calibration_3.json")} ==");

// ---------- 辅助 ----------
async Task<(long ms, bool allowed)> PollUntilHalfOpenAsync(ICircuitBreaker b, string bucket)
{
    var sw = Stopwatch.StartNew();
    while (sw.Elapsed.TotalMilliseconds < CbPollMaxWaitSec * 1000)
    {
        if (!b.IsOpen(bucket)) return ((long)sw.ElapsedMilliseconds, true); // 冷却届满首次询问即放行=半开
        await Task.Delay(200);
    }
    return ((long)sw.ElapsedMilliseconds, false);
}

record ComboResult(int Threshold, int CooldownSec, string Bucket)
{
    public bool OpenAfterFailures { get; set; }
    public long RecoveryMsCycle1 { get; set; }
    public bool HalfOpenAllowedCycle1 { get; set; }
    public bool ClosedAfterHalfOpenSuccess { get; set; }
    public bool OpenRefail { get; set; }
    public long RecoveryMsBeforeHalfFail { get; set; }
    public bool ReopenAfterHalfOpenFailure { get; set; }
    public long RecoveryMsAfterRetimed { get; set; }
    public bool HalfOpenAllowedAfterRetimed { get; set; }
    public bool ClosedFinal { get; set; }
    public bool Pass { get; set; }
}
record Rec(int Idx, string Phase, int Candidate, int Rep, int Req, int Status, long Ms, long Len, long GapMs, string Result, string Note, DateTime TsUtc);
