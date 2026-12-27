using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Swdm2.Core.Domain;
using Swdm2.Core.Logging;
using Swdm2.Core.Results;

namespace Swdm2.Steam.SteamCmd;

/// <summary>
/// steamcmd runner 默认实现（D3.4，1.x steamcmd_engine.py 全量移植）：
/// - 命令：exe +force_install_dir &lt;installDir&gt; +login anonymous|user pass guard
///   +workshop_download_item app item [+validate] +quit（批拼=commands 列表顺序拼接）；
/// - 输出逐行解析（1.x 七正则全移植）；
/// - 成功三元判定：_SUCCESS_RE 匹配 **且** Sweep 产物目录递归非空 **且** 退出码 ∈ {0,7}；
/// - 失败/取消保留 native staging 和 manifest，供下次续传；
/// - stdin 关闭（1.x 在 finally 写 quit 的替代=Close，同 D3.3 probe 实证可行）；
/// - 看门狗：有效输出进展与当前物品文件变化均停滞超时→终止；
///   ③取消（CancellationToken）→ Kill(entireProcessTree) 全树无僵尸；
/// - 输出脱敏：IRedactionPolicy（Core D1.5）在回调/解析前应用——解析正则只匹配固定串，
///   替换用户名/密码不影响解析（1.x _redact_secrets 同语义）。
/// </summary>
public sealed class SteamCmdRunner : ISteamCmdRunner
{
    // ---------- 1.x 七正则（全量移植，不改语义） ----------
    private static readonly Regex DlRe = new(@"Downloading item (\d+)", RegexOptions.Compiled);
    private static readonly Regex SuccessRe = new(@"Success\. Downloaded item (\d+) to ""([^""]+)"" \((\d+) bytes\)", RegexOptions.Compiled);
    private static readonly Regex FailRe = new(@"(ERROR! .*|Failed to download item \d+.*|Timeout .*|Not Logged On.*)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex LoginOkRe = new(@"(Logged-in OK|Waiting for user info.*OK|Connecting anonymously to Steam Public.*OK)", RegexOptions.Compiled);
    private static readonly Regex LoginFailRe = new(@"(Login Failure|Invalid Password|Not Logged On|rate limit|RateLimit)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex PercentRe = new(@"\[\s*(\d{1,3})\s*%\s*\]", RegexOptions.Compiled);
    private static readonly Regex UpdateStateRe = new(
        @"Update state \(0x[0-9a-fA-F]+\)[^(]*progress:\s*([\d.]+)\s*\(\s*([\d.]+)\s*/\s*([\d.]+)\s*([KkMmGg]?[Bb])",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Dictionary<string, long> UnitBytes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["b"] = 1, ["kb"] = 1024, ["mb"] = 1024L * 1024, ["gb"] = 1024L * 1024 * 1024,
    };

    /// <summary>
    /// ⚠️[参数待实测] 无有效输出进展且当前物品文件不变的宽限起点为 120s。
    /// 依据 Nov2 GUI 约 46s 的 CDN 换服与 CLI 51.7s 的外部进度静默；尚非标定终值。
    /// </summary>
    public static readonly TimeSpan DefaultStallTimeout = TimeSpan.FromSeconds(120);

    /// <summary>⚠️[参数待重标定] 1.x 经验值：最小期望速率 200KB/s（原子落盘大文件放宽用）。</summary>
    public const double DefaultMinBytesPerSec = 200_000.0;

    /// <summary>⚠️[参数待重标定] 看门狗轮询间隔（1.x 0.3s）。</summary>
    public static readonly TimeSpan WatchdogInterval = TimeSpan.FromMilliseconds(300);

    /// <summary>
    /// ⚠️[参数待重标定] D3.6 进程槽等待超时（M4：超时映射 SteamError.Timeout 而非挂死 UI/队列）。
    /// 1.x 经验值=无上限串行等待；0.2 队列调度上线后按实测收紧（先问"能否更短"再标定）。
    /// </summary>
    public static readonly TimeSpan DefaultWaitTimeout = TimeSpan.FromSeconds(120);

    private static readonly int[] AcceptExitCodes = { 0, 7 };   // D3.3 实证锚：7=自更新重拉

    internal Action<string>? WatchdogDiagnostic { get; set; }

    private void DiagnoseWatchdog(bool dlSeen, SteamCmdNativeProgressProbe native, TimeSpan age, string decision)
    {
        try { WatchdogDiagnostic?.Invoke(FormattableString.Invariant(
            $"stage=watchdog;dlSeen={dlSeen};nativeNewLines={native.NewLines};recognition={native.Recognition};lastActivityAgeMs={age.TotalMilliseconds:F0};decision={decision}")); }
        catch { /* Diagnostic observers cannot change download behavior. */ }
    }

    private readonly IRedactionPolicy? _redaction;
    private readonly TimeSpan _stallTimeout;
    private readonly double _minBytesPerSec;
    private readonly Func<ProcessStartInfo, Process> _start;
    /// <summary>D3.6 进程级单槽（steamcmd 进程全局串行；1.x 学费：并发实例互相覆盖句柄→NRE）。</summary>
    private readonly SemaphoreSlim _processSlot = new(1, 1);
    private readonly TimeSpan _waitTimeout;

    /// <summary>进程启动 seam（默认 Process.Start；测试注入 cmd /c 批处理伪造进程）。</summary>
    private static Process DefaultStart(ProcessStartInfo psi)
        => Process.Start(psi) ?? throw new InvalidOperationException("Process.Start did not return a process.");

    public SteamCmdRunner(IRedactionPolicy? redaction = null, TimeSpan? stallTimeout = null,
        double? minBytesPerSec = null, TimeSpan? waitTimeout = null)
        : this(redaction, stallTimeout, minBytesPerSec, waitTimeout, DefaultStart) { }

    internal SteamCmdRunner(IRedactionPolicy? redaction, TimeSpan? stallTimeout, double? minBytesPerSec,
        TimeSpan? waitTimeout, Func<ProcessStartInfo, Process> start)
    {
        _redaction = redaction;
        _stallTimeout = stallTimeout ?? DefaultStallTimeout;
        _minBytesPerSec = minBytesPerSec ?? DefaultMinBytesPerSec;
        _waitTimeout = waitTimeout ?? DefaultWaitTimeout;
        _start = start ?? DefaultStart;
    }

    public async Task<Result<SteamCmdRunResult, SteamError>> DownloadAsync(
        SteamCmdRunRequest request, IProgress<SteamCmdProgress>? progress = null, CancellationToken ct = default,
        ISteamCmdLineObserver? observer = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        var sw = Stopwatch.StartNew();

        var contentDir = Path.Combine(request.InstallDir, "steamapps", "workshop", "content",
            request.App.Value.ToString(), request.ItemId.Value.ToString());
        // 1.x 注释：content 向上剥 3 层（item→appid→content）到 workshop，downloads 在同层
        var dlTmpDir = Path.Combine(
            Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(contentDir))!)!,
            "downloads", request.App.Value.ToString(), request.ItemId.Value.ToString());
        Directory.CreateDirectory(contentDir);
        Directory.CreateDirectory(dlTmpDir);

        var commands = BuildCommands(request);
        var psi = new ProcessStartInfo(request.ExePath)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true,
            WorkingDirectory = request.InstallDir,
        };
        foreach (var a in commands) psi.ArgumentList.Add(a);

        // D3.6 进程槽：WaitAsync(timeout, ct) 串行化（M4 超时映射 SteamError.Timeout 而非挂死队列/UI；
        // steamcmd 进程级单实例语义=1.x 并发句柄覆盖 bug 的根除）
        bool slotAcquired;
        try { slotAcquired = await _processSlot.WaitAsync(_waitTimeout, ct).ConfigureAwait(false); }
        catch (OperationCanceledException)   // 等待期间取消：未持槽、未启进程→无句柄可覆盖
        {
            return Result<SteamCmdRunResult, SteamError>.Ok(
                new SteamCmdRunResult(SteamCmdOutcome.Cancelled, string.Empty, 0, 0, "等待进程槽时取消", 0));
        }
        if (!slotAcquired)
        {
            // 超时映射（M4）：不挂死 UI/队列；未持槽→不 Release（配对纪律）
            return Result<SteamCmdRunResult, SteamError>.Fail(SteamError.Timeout);
        }
        // 释放纪律（防早释）：全完成后才 Release——进程退出→资源清理→出 try 块→finally Release
        try
        {

        // Capture existing checkpoints before starting SteamCMD, not as newly downloaded bytes.
        var diskProgress = new SteamCmdFileProgressProbe(contentDir, dlTmpDir);
        var nativeProgress = new SteamCmdNativeProgressProbe(
            Path.Combine(Path.GetDirectoryName(Path.GetFullPath(request.ExePath))!, "logs", "content_log.txt"),
            request.App.Value, request.ItemId.Value);
        Process p;
        try { p = _start(psi); }   // seam：测试注入伪造进程（cmd /c 批处理等）
        catch (Exception) { return Result<SteamCmdRunResult, SteamError>.Fail(SteamError.Network); }
        using var __d = p;   // using 拆分：seam 返回已启动进程

        var state = new RunState();
        if (observer is not null) state.Observer = observer;
        // 外部取消=杀全树（不在此标 Cancelled——取消态判定用 ct.IsCancellationRequested，
        // finally 的清理取消不能误标；1.x bug7 同族教训）
        using var killRegistration = ct.Register(() =>
        {
            try { p.Kill(entireProcessTree: true); } catch { /* 尽力；自然退出兜底 */ }
        });
        // 内部清理 token：只给看门狗/读循环用，不影响取消态判定
        using var cleanup = CancellationTokenSource.CreateLinkedTokenSource(ct);

        p.StandardInput.Close();   // stdin 关闭（1.x 纪律：steamcmd 不等控制台输入；+quit 兜底）

        // 仅有效输出进展或当前物品文件变化刷新；取消走外部 ct 杀全树。
        var wd = WatchdogAsync(p, state, diskProgress, nativeProgress, request.TotalHintBytes, progress, cleanup.Token);
        var reader = ReadLinesAsync(p, state, request, progress, contentDir, cleanup.Token);
        var stderr = DrainErrorAsync(p.StandardError, cleanup.Token);
        var outputComplete = false;

        try
        {
            await p.WaitForExitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { /* 外部取消=已杀全树 */ }
        finally
        {
            // Both pipes must drain concurrently; inherited pipe handles get only a bounded grace period.
            try
            {
                await Task.WhenAll(reader, stderr).WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
                outputComplete = true;
            }
            catch { }
            cleanup.Cancel();   // 停看门狗（内部 token，不标 Cancelled）
            try { await wd.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false); } catch { }
            if (!p.HasExited)
            {
                try { p.Kill(entireProcessTree: true); } catch { }
                try { await p.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false); } catch { }
            }
            // Observe cancellation/faults without retaining a reader after its Process is disposed.
            try { await Task.WhenAll(reader, stderr).WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(false); } catch { }
        }

        var elapsed = sw.Elapsed.TotalSeconds;

        // 三元判定 + 收尾
        if (state.StallKilled && !state.Success)
            return Finalize(request, contentDir, dlTmpDir, SteamCmdOutcome.StallKilled,
                state.StallReason, state, elapsed, progress);

        if (ct.IsCancellationRequested && !state.Success)
            return Finalize(request, contentDir, dlTmpDir, SteamCmdOutcome.Cancelled, "已取消", state, elapsed, progress);

        if (!state.Success)
        {
            var outcome = !state.LoginOk ? SteamCmdOutcome.LoginFailure
                : !state.DlSeen ? SteamCmdOutcome.ItemNotFound
                : SteamCmdOutcome.Failed;
            var msg = state.Err ?? (!state.LoginOk
                ? "登录失败（可能账号/密码错误，或触发 Steam Guard）"
                : !state.DlSeen ? "未开始下载（物品可能不存在或该游戏不支持匿名下载）" : "下载未完成（可能超时）");
            return Finalize(request, contentDir, dlTmpDir, outcome, msg, state, elapsed, progress);
        }

        // 成功路径：Sweep 完成点估算（M2）
        var estimated = PathSize(new[] { contentDir, dlTmpDir });
        var sweepOk = estimated > 0 && Directory.EnumerateFiles(contentDir, "*", SearchOption.AllDirectories).Any();
        if (!outputComplete || !p.HasExited || !AcceptExitCodes.Contains(p.ExitCode) || !sweepOk)
        {
            // 正则报成功但产物空或退出码非法=假成功（1.x 学费：0 字节假成功被拒绝）
            // Preserve native staging and manifests so a retry can resume; never publish this failed result.
            return Result<SteamCmdRunResult, SteamError>.Fail(SteamError.VersionCheck);
        }

        var result = new SteamCmdRunResult(SteamCmdOutcome.Success, state.SuccessPath!, state.BytesDone,
            estimated, "下载成功", elapsed);
        progress?.Report(new SteamCmdProgress(100, state.BytesDone, "完成"));
        return Result<SteamCmdRunResult, SteamError>.Ok(result);
        }
        finally
        {
            // D3.6 释放纪律：所有 return 之后必执行（防早释=第二任务在第一进程未退完前拿槽）
            _processSlot.Release();
        }
    }

    // ------------------------------------------------------------------ 命令批拼
    internal static List<string> BuildCommands(SteamCmdRunRequest request)
    {
        var cmds = new List<string> { "+force_install_dir", request.InstallDir };
        cmds.Add("+login");
        if (request.IsAnonymous)
            cmds.Add("anonymous");
        else
        {
            cmds.Add(request.Username!);
            if (request.Password is not null) cmds.Add(request.Password);
            if (request.GuardCode is not null) cmds.Add(request.GuardCode);
        }
        cmds.Add("+workshop_download_item");
        cmds.Add(request.App.Value.ToString());
        cmds.Add(request.ItemId.Value.ToString());
        if (request.Validate) cmds.Add("+validate");
        cmds.Add("+quit");
        return cmds;
    }

    // ------------------------------------------------------------------ 输出解析
    private async Task ReadLinesAsync(Process p, RunState state, SteamCmdRunRequest request,
        IProgress<SteamCmdProgress>? progress, string contentDir, CancellationToken ct)
    {
        using var reader = p.StandardOutput;
        while (await reader.ReadLineAsync(ct).ConfigureAwait(false) is { } raw)
        {
            var line = raw;
            if (string.IsNullOrWhiteSpace(line)) continue;
            line = Redact(line);
            state.Observer.OnLine(line);
            var failure = FailRe.Match(line);

            if (!failure.Success && !state.LoginOk && LoginOkRe.IsMatch(line))
            {
                state.LoginOk = true;
                state.Touch();
            }
            var m = LoginFailRe.Match(line);
            if (m.Success && state.Err is null) state.Err = m.Groups[1].Value.Trim();

            m = DlRe.Match(line);
            if (!failure.Success && m.Success && IsRequestedItem(m.Groups[1].Value, request))
            {
                if (!state.DlSeen) state.Touch();
                state.DlSeen = true;
                state.Success = false;
                var current = state.ReportedProgress;
                progress?.Report(new SteamCmdProgress(current.Percent, current.Bytes, $"正在下载物品 {m.Groups[1].Value}…")
                    { BytesReceivedKnown = current.BytesReceivedKnown });
            }

            // 实时进度（百分比/Update State；1.x 同源防御性解析）
            if (!failure.Success && state.DlSeen && !state.Success)
            {
                m = PercentRe.Match(line);
                if (m.Success)
                {
                    var pct = Math.Clamp(int.Parse(m.Groups[1].Value), 0, 99);
                    // A reported percentage does not establish a transferred byte count.
                    state.ObserveProgress(pct, -1);
                    var current = state.ReportedProgress;
                    progress?.Report(new SteamCmdProgress(current.Percent, current.Bytes, $"下载中 {current.Percent}%")
                        { BytesReceivedKnown = current.BytesReceivedKnown });
                }
                else
                {
                    m = UpdateStateRe.Match(line);
                    if (m.Success)
                    {
                        var pct = Math.Clamp((int)double.Parse(m.Groups[1].Value), 0, 99);
                        var unit = m.Groups[4].Value.ToLowerInvariant();
                        var mult = UnitBytes.TryGetValue(unit, out var mu) ? mu : 1;
                        var done = (long)(double.Parse(m.Groups[2].Value) * mult);
                        state.ObserveProgress(pct, done);
                        var current = state.ReportedProgress;
                        progress?.Report(new SteamCmdProgress(current.Percent, current.Bytes, $"下载中 {current.Percent}%")
                            { BytesReceivedKnown = current.BytesReceivedKnown });
                    }
                }
            }

            m = SuccessRe.Match(line);
            if (m.Success && state.DlSeen && IsRequestedItem(m.Groups[1].Value, request))
            {
                state.SuccessPath = m.Groups[2].Value;
                state.BytesDone = long.Parse(m.Groups[3].Value);
                state.Success = true;
            }

            if (failure.Success)
            {
                state.Success = false;
                state.Err ??= failure.Groups[1].Value.Trim();
            }
        }
    }

    private static bool IsRequestedItem(string value, SteamCmdRunRequest request)
        => ulong.TryParse(value, out var item) && item == request.ItemId.Value;

    private static async Task DrainErrorAsync(StreamReader reader, CancellationToken ct)
    {
        // Discard diagnostics rather than retaining unbounded lines or exposing credentials.
        var buffer = new char[4096];
        while (await reader.ReadAsync(buffer.AsMemory(), ct).ConfigureAwait(false) != 0) { }
    }

    // ------------------------------------------------------------------ 三段式看门狗
    private async Task WatchdogAsync(Process p, RunState state, SteamCmdFileProgressProbe diskProgress,
        SteamCmdNativeProgressProbe nativeProgress,
        long totalHint, IProgress<SteamCmdProgress>? progress, CancellationToken ct)
    {
        var maxSilence = _stallTimeout;
        if (totalHint > 0)
            maxSilence = TimeSpan.FromSeconds(Math.Max(maxSilence.TotalSeconds, totalHint / _minBytesPerSec));

        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(WatchdogInterval, ct).ConfigureAwait(false);
                if (state.Success || p.HasExited) return;

                var (_, hasActivity) = diskProgress.Sample();
                hasActivity |= nativeProgress.Sample(state.DlSeen, ct);
                if (ct.IsCancellationRequested) return;
                if (nativeProgress.NewLines > 0)
                    DiagnoseWatchdog(state.DlSeen, nativeProgress, DateTime.UtcNow - state.LastActivityUtc,
                        hasActivity ? "activity" : "no-activity");
                if (hasActivity)
                {
                    state.Touch();
                    if (!state.Success)
                    {
                        // Preallocation and in-place writes establish liveness, not bytes received.
                        var current = state.ReportedProgress;
                        progress?.Report(new SteamCmdProgress(current.Percent, current.Bytes,
                            "文件正在写入，SteamCMD未提供可确认的传输进度")
                            { BytesReceivedKnown = current.BytesReceivedKnown });
                    }
                }

                if (DateTime.UtcNow - state.LastActivityUtc > maxSilence)
                {
                    DiagnoseWatchdog(state.DlSeen, nativeProgress, DateTime.UtcNow - state.LastActivityUtc, "stall-kill");
                    state.StallKilled = true;
                    state.StallReason = $"下载停滞超时（{(DateTime.UtcNow - state.LastActivityUtc).TotalSeconds:F0}s 无进展）";
                    try { p.Kill(entireProcessTree: true); } catch { }
                    return;
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    // ------------------------------------------------------------------ 工具
    private string Redact(string line)
    {
        if (_redaction is null) return line;
        try { return _redaction.Redact(line); }
        catch { return "[output suppressed: redaction failed]"; }
    }

    private static Result<SteamCmdRunResult, SteamError> Finalize(SteamCmdRunRequest request,
        string contentDir, string dlTmpDir, SteamCmdOutcome outcome, string? message,
        RunState state, double elapsed, IProgress<SteamCmdProgress>? progress)
    {
        // InstallDir is a persistent, isolated native staging root owned by the provider.
        // Failed/cancelled/stalled attempts retain content, downloads and Steam manifests for retry.
        // Only a validated Success may be published into the visible Mod library.
        return Result<SteamCmdRunResult, SteamError>.Ok(
            new SteamCmdRunResult(outcome, string.Empty, 0, 0, message ?? string.Empty, elapsed));
    }

    /// <summary>递归求目录总字节数（容错，忽略不可访问项；1.x _path_size 同源）。</summary>
    internal static long PathSize(string[] dirs)
    {
        var total = 0L;
        foreach (var d in dirs)
        {
            try
            {
                if (!Directory.Exists(d)) continue;
                foreach (var f in Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories))
                {
                    try { total += new FileInfo(f).Length; } catch (IOException) { }
                }
            }
            catch (IOException) { }
        }
        return total;
    }

    /// <summary>可变运行状态（单次 DownloadAsync 生命周期内；线程安全需求=输出线程与看门狗并发 touch）。</summary>
    internal sealed class RunState
    {
        public bool LoginOk, DlSeen, Success, StallKilled;
        public string? SuccessPath, Err, StallReason;
        public long BytesDone;
        private DateTime _lastActivityUtc = DateTime.UtcNow;
        private readonly object _actLock = new();
        private int _highestPercent = -1;
        private long _highestBytes = -1;

        public DateTime LastActivityUtc
        {
            get { lock (_actLock) return _lastActivityUtc; }
        }

        public (int Percent, long Bytes, bool BytesReceivedKnown) ReportedProgress
        {
            get { lock (_actLock) return (_highestPercent, Math.Max(0, _highestBytes), _highestBytes >= 0); }
        }

        public void Touch()
        {
            lock (_actLock) _lastActivityUtc = DateTime.UtcNow;
        }

        public void ObserveProgress(int percent, long bytes)
        {
            lock (_actLock)
            {
                if (percent <= _highestPercent && bytes <= _highestBytes) return;
                _highestPercent = Math.Max(_highestPercent, percent);
                _highestBytes = Math.Max(_highestBytes, bytes);
                _lastActivityUtc = DateTime.UtcNow;
            }
        }

        public ISteamCmdLineObserver Observer { get; set; } = new NullObserver();

        internal sealed class NullObserver : ISteamCmdLineObserver
        {
            public void OnLine(string redactedLine) { }
            public void OnThrottleSignal(string kind, string line) { }
        }
    }
}
