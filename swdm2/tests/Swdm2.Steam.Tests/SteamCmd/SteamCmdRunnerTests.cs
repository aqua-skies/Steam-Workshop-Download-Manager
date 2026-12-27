using System.Diagnostics;
using System.Text;
using Swdm2.Core.Domain;
using Swdm2.Core.Logging;
using Swdm2.Core.Results;
using Swdm2.Steam.SteamCmd;
using Xunit;

namespace Swdm2.Steam.Tests.SteamCmd;

/// <summary>
/// D3.4 runner 离线测试：cmd /c 批处理伪造 steamcmd 进程（真进程语义：kill 树、
/// 批次行序、退出码、stdout 逐行），1.x 线上回归的离线等价物。
/// 环境教训（沙箱实证）：批处理须无 BOM（cmd 按 GBK 读会破坏首行）+ 纯 ASCII 行
/// （中文路径经 GBK 误解）+ 产物相对路径（CWD=InstallDir）+ 启动参数裸引号转义
/// （ArgumentList 不为 cmd /c 正确处理空格）。
/// 覆盖：成功三元判定（正则+Sweep 非空+退出码∈{0,7}）、M2 偏差&lt;10%、
/// 停滞看门狗、取消无僵尸、失败保留断点、输出脱敏。
/// </summary>
public sealed class SteamCmdRunnerTests
{
    private const ulong Item = 17906;
    private const ulong Item2 = 28906;
    private const int App = 4000;
    private const string ContentRel = @"steamapps\workshop\content\4000\17906";

    private static string ContentRelOf(ulong item) => $@"steamapps\workshop\content\4000\{item}";

    private static string NewInstallDir()
        => Path.Combine(Path.GetTempPath(), "swdm2_d34_" + Guid.NewGuid().ToString("N")[..8]);

    /// <summary>伪造进程启动器：cmd /c 批处理（批处理行为烤进脚本）。</summary>
    private static Process BatchStart(string batchPath, ProcessStartInfo psi)
    {
        var raw = new ProcessStartInfo("cmd.exe", "/c \"" + batchPath + "\"")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true,
            WorkingDirectory = psi.WorkingDirectory,
        };
        var p = Process.Start(raw) ?? throw new InvalidOperationException("fake 进程启动失败");
        return p;
    }

    private sealed class FakeScript
    {
        private readonly List<string> _lines = new();
        private readonly ulong _item;
        private int _bytes;
        private bool _writePartial, _hang, _retryChatter;
        private int _hangSecs, _exitCode = 0;

        public FakeScript(ulong item = Item) => _item = item;

        public string ContentRel => ContentRelOf(_item);

        public FakeScript LoginOk() { _lines.Add("Connecting anonymously to Steam Public...OK"); return this; }
        public FakeScript Downloading() { _lines.Add($"Downloading item {_item}"); return this; }
        public FakeScript WriteProduct(int bytes) { _bytes = bytes; return this; }
        public FakeScript WritePartialOnFail() { _writePartial = true; return this; }
        public FakeScript SuccessLine() { _lines.Add($"Success. Downloaded item {_item} to \"{ContentRel}\\mod.bin\" ({_successBytes} bytes)"); return this; }
        /// <summary>自定义报数字节（区分两任务产物，验证句柄不互覆；须先于 SuccessLine 调用）。</summary>
        public FakeScript WithSuccessBytes(int b) { _successBytes = b; return this; }
        private int _successBytes = 123456;
        public FakeScript FailLine(string l) { _lines.Add(l); return this; }
        public FakeScript StderrFlood()
        {
            _lines.Add("__STDERR_FLOOD__");
            return this;
        }
        public FakeScript Hang() { _hang = true; return this; }
        public FakeScript RetryChatter() { _retryChatter = true; return this; }
        public FakeScript HangSecs(int n) { _hangSecs = n; return this; }
        public FakeScript Exit(int code) { _exitCode = code; return this; }

        /// <summary>写批处理（ASCII 全行、无 BOM、相对路径产物），返回路径。</summary>
        public string WriteTo(string fakeDir, string contentDir)
        {
            Directory.CreateDirectory(fakeDir);
            Directory.CreateDirectory(contentDir);
            var batch = Path.Combine(fakeDir, "fake.cmd");
            var sb = new StringBuilder();
            sb.AppendLine("@echo off");
            foreach (var l in _lines)
            {
                if (l == "__STDERR_FLOOD__")
                    sb.AppendLine("powershell -NoProfile -Command \"[Console]::Error.Write(('x' * 1048576))\"");
                // Batch files consume bare percent signs; preserve the requested literal stdout.
                else sb.AppendLine("echo " + l.Replace("%", "%%"));
            }
            if (_bytes > 0)
                sb.AppendLine($"powershell -NoProfile -Command \"[IO.File]::WriteAllBytes('{ContentRel}\\mod.bin', (New-Object byte[] {_bytes}))\"");
            if (_writePartial)
                sb.AppendLine($"powershell -NoProfile -Command \"[IO.File]::WriteAllBytes('{ContentRel}\\partial.bin', (New-Object byte[] 1000))\"");
            if (_retryChatter)
            {
                sb.AppendLine("for /L %%i in (1,1,8) do (");
                sb.AppendLine("echo ERROR! transient CDN retry");
                sb.AppendLine("ping -n 2 127.0.0.1 > nul");
                sb.AppendLine(")");
            }
            if (_hangSecs > 0)
                sb.AppendLine($"ping -n {_hangSecs} 127.0.0.1 > nul");
            else if (_hang)
                sb.AppendLine("ping -n 60 127.0.0.1 > nul");
            sb.AppendLine($"exit /b {_exitCode}");
            File.WriteAllText(batch, sb.ToString(), new UTF8Encoding(false));
            return batch;
        }

        public int ReportBytes => _successBytes;
    }

    private static SteamCmdRunner NewRunner(FakeScript script, string install,
        TimeSpan? stallTimeout = null, IRedactionPolicy? redaction = null, TimeSpan? waitTimeout = null,
        double? minBytesPerSec = null)
    {
        var batchPath = script.WriteTo(Path.Combine(install, "fake"), Path.Combine(install, script.ContentRel));
        return new SteamCmdRunner(redaction, stallTimeout, minBytesPerSec, waitTimeout,
            psi => BatchStart(batchPath, psi));
    }

    /// <summary>D3.6 并发场景：按请求 item 派发不同脚本（两个任务→两个 production 目录，共享一个 runner=共享进程槽）。</summary>
    private static SteamCmdRunner NewRunnerMulti(string installRoot, IDictionary<ulong, FakeScript> scripts,
        TimeSpan? stallTimeout = null, TimeSpan? waitTimeout = null)
    {
        Process Seam(ProcessStartInfo psi)
        {
            var key = scripts.Keys.Single(k => psi.ArgumentList.Contains(k.ToString()));
            var s = scripts[key];
            var batch = s.WriteTo(Path.Combine(installRoot, "fake_" + key), Path.Combine(installRoot, s.ContentRel));
            return BatchStart(batch, psi);
        }
        return new SteamCmdRunner(null, stallTimeout, null, waitTimeout, (Func<ProcessStartInfo, Process>)Seam);
    }

    private static SteamCmdRunRequest RequestFor(string install, ulong item)
        => new(new PublishedFileId(item), new AppId(App), "cmd.exe", install);

    private static SteamCmdRunRequest Request(string install, string? user = null)
        => new(new PublishedFileId(Item), new AppId(App), "cmd.exe", install, Username: user);

    private sealed class CollectObserver : ISteamCmdLineObserver
    {
        public List<string> Lines { get; } = new();
        public void OnLine(string redactedLine) => Lines.Add(redactedLine);
        public void OnThrottleSignal(string kind, string line) { }
    }

    [Fact]
    public async Task Success_Ternary_Sweeps_NonEmpty_And_M2_Deviation_Below_10Pct()
    {
        var install = NewInstallDir();
        var runner = NewRunner(new FakeScript().LoginOk().Downloading().WriteProduct(123456).SuccessLine(), install);
        var observer = new CollectObserver();

        var result = await runner.DownloadAsync(Request(install), observer: observer);

        Assert.True(result.IsOk);
        Assert.Equal(SteamCmdOutcome.Success, result.Value!.Outcome);
        Assert.Equal(123456, result.Value.BytesDone);
        Assert.Equal(123456, result.Value.EstimatedBytes);            // Sweep == 正则字节 → 偏差 0%
        Assert.True(Math.Abs(result.Value.EstimatedBytes - result.Value.BytesDone) / (double)result.Value.BytesDone < 0.10, "M2 偏差<10%");
        Assert.True(File.Exists(Path.Combine(install, ContentRel, "mod.bin")));
    }

    [Fact]
    public async Task Fake_Success_With_Empty_Product_Rejected()
    {
        // 正则 Success 但产物目录空=假成功（1.x 学费：0 字节假成功被拒）
        var install = NewInstallDir();
        var runner = NewRunner(new FakeScript().LoginOk().Downloading().SuccessLine(), install);

        var result = await runner.DownloadAsync(Request(install));

        Assert.False(result.IsOk);
        Assert.Equal(SteamError.VersionCheck, result.Error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Wrong_Item_Output_Cannot_Publish_Existing_Partial(bool wrongDownloading)
    {
        var install = NewInstallDir();
        Directory.CreateDirectory(Path.Combine(install, ContentRel));
        var partial = Path.Combine(install, ContentRel, "partial.bin");
        File.WriteAllText(partial, "previous partial download");
        var script = new FakeScript().LoginOk();
        if (wrongDownloading)
            script.FailLine($"Downloading item {Item2}").SuccessLine();
        else
            script.Downloading().FailLine($"Success. Downloaded item {Item2} to \"other\" (123456 bytes)");
        var runner = NewRunner(script, install);

        var result = await runner.DownloadAsync(Request(install));

        Assert.True(result.IsOk);
        Assert.NotEqual(SteamCmdOutcome.Success, result.Value!.Outcome);
        Assert.Equal("previous partial download", File.ReadAllText(partial));
    }

    [Fact]
    public async Task Success_Without_Current_Download_Start_Is_Rejected()
    {
        var install = NewInstallDir();
        var runner = NewRunner(new FakeScript().LoginOk().WriteProduct(10).SuccessLine(), install);
        var result = await runner.DownloadAsync(Request(install));
        Assert.True(result.IsOk);
        Assert.Equal(SteamCmdOutcome.ItemNotFound, result.Value!.Outcome);
    }

    [Fact]
    public async Task Failure_After_Success_Cannot_Publish_Partial()
    {
        var install = NewInstallDir();
        var runner = NewRunner(new FakeScript().LoginOk().Downloading().WriteProduct(10)
            .SuccessLine().FailLine("ERROR! Download failed"), install);
        var result = await runner.DownloadAsync(Request(install));
        Assert.True(result.IsOk);
        Assert.Equal(SteamCmdOutcome.Failed, result.Value!.Outcome);
        Assert.Equal(10, new FileInfo(Path.Combine(install, ContentRel, "mod.bin")).Length);
    }

    [Fact]
    public async Task Current_Download_Success_Does_Not_Require_Login_Banner()
    {
        var install = NewInstallDir();
        var runner = NewRunner(new FakeScript().Downloading().WriteProduct(10).SuccessLine(), install);
        var result = await runner.DownloadAsync(Request(install));
        Assert.True(result.IsOk);
        Assert.Equal(SteamCmdOutcome.Success, result.Value!.Outcome);
    }

    [Fact]
    public async Task Large_Unterminated_Stderr_Does_Not_Block_Download()
    {
        var install = NewInstallDir();
        var runner = NewRunner(new FakeScript().LoginOk().Downloading().StderrFlood()
            .WriteProduct(10).SuccessLine(), install, stallTimeout: TimeSpan.FromSeconds(20));
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var result = await runner.DownloadAsync(Request(install), ct: cts.Token);
        Assert.True(result.IsOk);
        Assert.Equal(SteamCmdOutcome.Success, result.Value!.Outcome);
    }

    [Fact]
    public async Task Cancel_After_Stderr_Flood_Returns_And_Preserves_Partial()
    {
        var install = NewInstallDir();
        var runner = NewRunner(new FakeScript().LoginOk().Downloading().StderrFlood()
            .WritePartialOnFail().Hang(), install);
        var partial = Path.Combine(install, ContentRel, "partial.bin");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var task = runner.DownloadAsync(Request(install), ct: cts.Token);
        while (!File.Exists(partial) && !task.IsCompleted && !cts.IsCancellationRequested)
            await Task.Delay(50);
        Assert.True(File.Exists(partial));
        cts.Cancel();
        var result = await task.WaitAsync(TimeSpan.FromSeconds(15));
        Assert.True(result.IsOk);
        Assert.Equal(SteamCmdOutcome.Cancelled, result.Value!.Outcome);
        Assert.Equal(1000, new FileInfo(partial).Length);
    }

    [Fact]
    public async Task Fail_Line_Preserves_Staged_Partial_For_Retry()
    {
        var install = NewInstallDir();
        var runner = NewRunner(new FakeScript().LoginOk().Downloading().WritePartialOnFail()
            .FailLine("ERROR! Download failed").Exit(1), install);

        var result = await runner.DownloadAsync(Request(install));

        Assert.True(result.IsOk);              // 失败 outcome 也走 Result.Ok（不抛异常语义）
        Assert.Equal(SteamCmdOutcome.Failed, result.Value!.Outcome);
        Assert.True(File.Exists(Path.Combine(install, ContentRel, "partial.bin")), "失败保留已下载内容供重试");
    }

    [Fact]
    public async Task Failed_Staged_Update_Preserves_Installed_Mod_And_Native_Checkpoints()
    {
        var root = NewInstallDir();
        var install = Path.Combine(root, ".swdm-staging", "4000", "17906");
        var library = Path.Combine(root, "library", "4000", "17906");
        Directory.CreateDirectory(library);
        File.WriteAllText(Path.Combine(library, "old.bin"), "installed version");
        var checkpoint = Path.Combine(install, "steamapps", "workshop", "downloads", "4000", "17906");
        Directory.CreateDirectory(checkpoint);
        File.WriteAllText(Path.Combine(checkpoint, "chunk.bin"), "resume checkpoint");
        var manifest = Path.Combine(install, "steamapps", "workshop", "appworkshop_4000.acf");
        File.WriteAllText(manifest, "native manifest");
        var runner = NewRunner(new FakeScript().LoginOk().Downloading().WritePartialOnFail()
            .FailLine("ERROR! Download failed").Exit(1), install);
        var result = await runner.DownloadAsync(Request(install));
        Assert.True(result.IsOk);
        Assert.Equal(SteamCmdOutcome.Failed, result.Value!.Outcome);
        Assert.Equal("installed version", File.ReadAllText(Path.Combine(library, "old.bin")));
        Assert.False(File.Exists(Path.Combine(library, "partial.bin")));
        Assert.True(File.Exists(Path.Combine(install, ContentRel, "partial.bin")));
        Assert.Equal("resume checkpoint", File.ReadAllText(Path.Combine(checkpoint, "chunk.bin")));
        Assert.Equal("native manifest", File.ReadAllText(manifest));
    }

    [Fact]
    public async Task Rejected_Success_Exit_Code_Preserves_Staged_Bytes_For_Inspection_And_Retry()
    {
        var install = NewInstallDir();
        var runner = NewRunner(new FakeScript().LoginOk().Downloading().WriteProduct(123456).SuccessLine().Exit(3), install);
        var result = await runner.DownloadAsync(Request(install));
        Assert.False(result.IsOk);
        Assert.Equal(SteamError.VersionCheck, result.Error);
        Assert.Equal(123456, new FileInfo(Path.Combine(install, ContentRel, "mod.bin")).Length);
    }

    [Fact]
    public async Task Login_Failure_Maps_Outcome()
    {
        var install = NewInstallDir();
        var runner = NewRunner(new FakeScript().FailLine("Login Failure: Invalid Password").Exit(3), install);

        var result = await runner.DownloadAsync(Request(install));

        Assert.True(result.IsOk);
        Assert.Equal(SteamCmdOutcome.LoginFailure, result.Value!.Outcome);
    }

    [Fact]
    public async Task No_Download_Line_Maps_ItemNotFound()
    {
        var install = NewInstallDir();
        var runner = NewRunner(new FakeScript().LoginOk(), install);

        var result = await runner.DownloadAsync(Request(install));

        Assert.True(result.IsOk);
        Assert.Equal(SteamCmdOutcome.ItemNotFound, result.Value!.Outcome);
    }

    [Fact]
    public async Task Stall_Watchdog_Kills_Silent_Process()
    {
        // 无输出+无磁盘增长超过 stall 超时→杀进程+StallKilled+保留断点
        var install = NewInstallDir();
        var runner = NewRunner(new FakeScript().Hang(), install, stallTimeout: TimeSpan.FromSeconds(1.5));

        var sw = Stopwatch.StartNew();
        var result = await runner.DownloadAsync(Request(install));
        sw.Stop();

        Assert.True(result.IsOk);
        Assert.Equal(SteamCmdOutcome.StallKilled, result.Value!.Outcome);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10), "看门狗及时收割，不干等 ping 完成");
        Assert.True(Directory.Exists(Path.Combine(install, ContentRel)), "停滞保留 staging 目录");
    }

    private sealed class DownloadStartedObserver : ISteamCmdLineObserver
    {
        public TaskCompletionSource<bool> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void OnLine(string line)
        {
            if (line == $"Downloading item {Item}") Started.TrySetResult(true);
        }
        public void OnThrottleSignal(string kind, string line) { }
    }

    private sealed class CountingProgress : IProgress<SteamCmdProgress>
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<SteamCmdProgress> _values = new();
        public int Reports => _values.Count;
        public IReadOnlyList<SteamCmdProgress> Values => _values.ToArray();
        public void Report(SteamCmdProgress progress) => _values.Enqueue(progress);
    }

    [Fact]
    public async Task Existing_Unchanged_Preallocated_File_Does_Not_Report_Progress_Or_Complete()
    {
        var install = NewInstallDir();
        var content = Path.Combine(install, ContentRel);
        Directory.CreateDirectory(content);
        File.WriteAllBytes(Path.Combine(content, "preallocated.bin"), new byte[4096]);
        var progress = new CountingProgress();
        var runner = NewRunner(new FakeScript().Hang(), install, stallTimeout: TimeSpan.FromSeconds(1.5));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var result = await runner.DownloadAsync(Request(install), progress, deadline.Token);

        Assert.True(result.IsOk);
        Assert.Equal(SteamCmdOutcome.StallKilled, result.Value!.Outcome);
        Assert.Equal(0, progress.Reports);
        Assert.Equal(4096L, new FileInfo(Path.Combine(content, "preallocated.bin")).Length);
    }

    [Fact]
    public async Task Same_Length_Writes_Keep_Running_Without_Inventing_Transferred_Bytes_Or_Success()
    {
        var install = NewInstallDir();
        var content = Path.Combine(install, ContentRel);
        Directory.CreateDirectory(content);
        var path = Path.Combine(content, "preallocated.bin");
        const int preallocatedBytes = 7_370_049;
        File.WriteAllBytes(path, new byte[preallocatedBytes]);
        var baseline = DateTime.UtcNow.AddMinutes(-1);
        File.SetLastWriteTimeUtc(path, baseline);
        var observer = new DownloadStartedObserver();
        var progress = new CountingProgress();
        var runner = NewRunner(new FakeScript().LoginOk().Downloading().Hang(), install,
            stallTimeout: TimeSpan.FromSeconds(2.5), minBytesPerSec: 10_000_000);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var running = runner.DownloadAsync(Request(install) with { TotalHintBytes = preallocatedBytes },
            progress, deadline.Token, observer);
        try
        {
            await observer.Started.Task.WaitAsync(TimeSpan.FromSeconds(8));
            for (var i = 1; i <= 6; i++)
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
                    stream.WriteByte((byte)i);
                File.SetLastWriteTimeUtc(path, baseline);
                await Task.Delay(600);
            }
            Assert.False(running.IsCompleted, "Same-size writes must keep the process alive beyond its stall window.");
            // Stop all writes, retain the same preallocated file, and require the watchdog to fire.
            var stalled = await running.WaitAsync(TimeSpan.FromSeconds(8));
            Assert.Equal(SteamCmdOutcome.StallKilled, stalled.Value!.Outcome);
        }
        finally
        {
            deadline.Cancel();
            await running.WaitAsync(TimeSpan.FromSeconds(10));
        }

        var result = await running;
        Assert.True(result.IsOk);
        Assert.Equal(SteamCmdOutcome.StallKilled, result.Value!.Outcome);
        Assert.Equal((long)preallocatedBytes, new FileInfo(path).Length);
        Assert.Contains(progress.Values, value => value.Message == "文件正在写入，SteamCMD未提供可确认的传输进度");
        Assert.All(progress.Values, value =>
        {
            Assert.Equal(0L, value.BytesEstimated);
            Assert.Equal(-1, value.Percent);
            Assert.False(value.BytesReceivedKnown);
        });
    }

    private sealed class LoginStartedObserver : ISteamCmdLineObserver
    {
        public TaskCompletionSource<bool> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool DownloadingSeen { get; private set; }
        public void OnLine(string line)
        {
            if (line == "Connecting anonymously to Steam Public...OK") Started.TrySetResult(true);
            if (line.StartsWith("Downloading item ", StringComparison.Ordinal)) DownloadingSeen = true;
        }
        public void OnThrottleSignal(string kind, string line) { }
    }

    [Fact]
    public async Task Native_Exact_Item_Rates_Keep_Watchdog_Alive_Without_Downloading_Stdout()
    {
        var install = NewInstallDir();
        var logs = Path.Combine(install, "logs");
        Directory.CreateDirectory(logs);
        var content = Path.Combine(logs, "content_log.txt");
        var workshop = Path.Combine(logs, "workshop_log.txt");
        var observer = new LoginStartedObserver();
        var progress = new CountingProgress();
        // No Downloading stdout line is emitted at all: liveness must cross the native identity path.
        var runner = NewRunner(new FakeScript().LoginOk().Hang(), install,
            stallTimeout: TimeSpan.FromSeconds(2.5));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var running = runner.DownloadAsync(Request(install) with { ExePath = Path.Combine(install, "steamcmd.exe") },
            progress, deadline.Token, observer);
        try
        {
            await observer.Started.Task.WaitAsync(TimeSpan.FromSeconds(8));
            File.AppendAllText(workshop,
                $"[2026-12-07 00:04:29] [AppID {App}] Download item {Item} requested by app\n" +
                $"[2026-12-07 00:04:29] [AppID {App}] Starting Workshop download job (requested item {Item} )\n");
            File.AppendAllText(content, $"AppID {App} Workshop update changed : Running Update,Downloading,Staging,\n");
            var active = Stopwatch.StartNew();
            for (var i = 0; i < 6; i++)
            {
                File.AppendAllText(content, "Current download rate: 0.012 Mbps\n");
                await Task.Delay(600);
                Assert.False(running.IsCompleted, "New exact-item native rates must refresh the real watchdog without stdout item context.");
            }
            Assert.True(active.Elapsed > TimeSpan.FromSeconds(2.5));
            Assert.False(observer.DownloadingSeen);
            var result = await running.WaitAsync(TimeSpan.FromSeconds(8)); // Stop writing: watchdog must still terminate.
            Assert.True(result.IsOk);
            Assert.Equal(SteamCmdOutcome.StallKilled, result.Value!.Outcome);
            Assert.False(File.Exists(Path.Combine(install, ContentRel, "mod.bin")));
            Assert.NotEmpty(progress.Values);
            Assert.All(progress.Values, value =>
            {
                Assert.Equal(0L, value.BytesEstimated);
                Assert.Equal(-1, value.Percent);
                Assert.False(value.BytesReceivedKnown);
            });
        }
        finally
        {
            deadline.Cancel();
            await running.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    [Fact]
    public async Task Native_Positive_Rates_Keep_Alive_Then_Stop_Without_Bytes_Or_Success()
    {
        var install = NewInstallDir();
        Directory.CreateDirectory(Path.Combine(install, "logs"));
        var log = Path.Combine(install, "logs", "content_log.txt");
        File.WriteAllText(log, "AppID 4000 Workshop update changed : Downloading,\nCurrent download rate: 1 Mbps\n");
        var observer = new DownloadStartedObserver();
        var progress = new CountingProgress();
        var runner = NewRunner(new FakeScript().LoginOk().Downloading().Hang(), install,
            stallTimeout: TimeSpan.FromSeconds(2.5));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var running = runner.DownloadAsync(Request(install) with { ExePath = Path.Combine(install, "steamcmd.exe") },
            progress, deadline.Token, observer);
        try
        {
            await observer.Started.Task.WaitAsync(TimeSpan.FromSeconds(8));
            File.AppendAllText(log, "AppID 4000 Workshop update changed : Downloading,\n");
            for (var i = 0; i < 6; i++)
            {
                File.AppendAllText(log, "Current download rate: 0.344 Mbps\n");
                await Task.Delay(600);
            }
            Assert.False(running.IsCompleted);
            var result = await running.WaitAsync(TimeSpan.FromSeconds(8));
            Assert.True(result.IsOk);
            Assert.Equal(SteamCmdOutcome.StallKilled, result.Value!.Outcome);
            Assert.False(File.Exists(Path.Combine(install, ContentRel, "mod.bin")));
            Assert.NotEmpty(progress.Values);
            Assert.All(progress.Values, value => Assert.Equal(0L, value.BytesEstimated));
        }
        finally
        {
            deadline.Cancel();
            await running.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    [Fact]
    public async Task Stdout_Progress_Does_Not_Invent_Bytes_From_Percent_Or_Regress_On_Repeated_Output()
    {
        var install = NewInstallDir();
        var script = new FakeScript().LoginOk().Downloading()
            .FailLine("[ 40 %]").FailLine("[ 20 %]")
            .FailLine("Update state (0x61) progress: 45.0 (12 / 100 KB)")
            .FailLine("Update state (0x61) progress: 10.0 (5 / 100 KB)");
        var progress = new CountingProgress();

        var result = await NewRunner(script, install).DownloadAsync(
            Request(install) with { TotalHintBytes = 7_370_049 }, progress);

        Assert.True(result.IsOk);
        Assert.Equal(SteamCmdOutcome.Failed, result.Value!.Outcome);
        var values = progress.Values.Where(value => value.Message.StartsWith("下载中", StringComparison.Ordinal)).ToArray();
        Assert.Collection(values,
            value => { Assert.Equal(40, value.Percent); Assert.Equal(0L, value.BytesEstimated); Assert.False(value.BytesReceivedKnown); },
            value => { Assert.Equal(40, value.Percent); Assert.Equal(0L, value.BytesEstimated); Assert.False(value.BytesReceivedKnown); },
            value => { Assert.Equal(45, value.Percent); Assert.Equal(12L * 1024, value.BytesEstimated); Assert.True(value.BytesReceivedKnown); },
            value => { Assert.Equal(45, value.Percent); Assert.Equal(12L * 1024, value.BytesEstimated); Assert.True(value.BytesReceivedKnown); });
    }

    [Fact]
    public async Task Repeated_Error_Output_Without_Item_Activity_Still_Stalls()
    {
        var install = NewInstallDir();
        var runner = NewRunner(new FakeScript().LoginOk().Downloading().RetryChatter(), install,
            stallTimeout: TimeSpan.FromSeconds(1.5));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        var result = await runner.DownloadAsync(Request(install), ct: deadline.Token);

        Assert.True(result.IsOk);
        Assert.Equal(SteamCmdOutcome.StallKilled, result.Value!.Outcome);
        Assert.False(deadline.IsCancellationRequested);
    }

    [Fact]
    public async Task Cancel_Kills_Entire_Tree_No_Orphan()
    {
        var install = NewInstallDir();
        var runner = NewRunner(new FakeScript().Downloading().Hang(), install);

        using var cts = new CancellationTokenSource();
        var task = runner.DownloadAsync(Request(install), ct: cts.Token);
        await Task.Delay(800);                       // 等 Downloading 行+ping 起来
        cts.Cancel();                                // 取消=杀全树

        var result = await task;

        Assert.True(result.IsOk);
        Assert.Equal(SteamCmdOutcome.Cancelled, result.Value!.Outcome);
        // 动态上界收尸窗口（D3.2 同族教训：固定 500ms 在系统负载下赶不上 OS 进程收尸；
        // 断言"最终无孤儿"而非"立即无孤儿"——Kill(entireProcessTree) 的语义是终止+回收）
        var orphanSw = Stopwatch.StartNew();
        Process[] orphans;
        do
        {
            orphans = Process.GetProcessesByName("ping");
            if (orphans.Length == 0) break;
            Thread.Sleep(200);
        } while (orphanSw.Elapsed < TimeSpan.FromSeconds(5));
        Assert.Empty(orphans);
        Assert.True(Directory.Exists(Path.Combine(install, ContentRel)), "取消保留 staging 目录供续传");
    }

    [Fact]
    public async Task Output_Redaction_Before_Observer()
    {
        var install = NewInstallDir();
        var secret = "SteamPublic";
        var policy = new ReplacePolicy(secret, "***");
        var runner = NewRunner(new FakeScript().LoginOk().Downloading().WriteProduct(10).SuccessLine(),
            install, redaction: policy);
        var observer = new CollectObserver();

        await runner.DownloadAsync(Request(install), observer: observer);

        Assert.NotEmpty(observer.Lines);
        Assert.DoesNotContain(observer.Lines, l => l.Contains(secret));   // 敏感串不出现在回调
    }

    private sealed class ThrowingRedactionPolicy : IRedactionPolicy
    {
        public string Redact(string? text) => throw new InvalidOperationException("unavailable");
    }

    [Fact]
    public async Task Redaction_Failure_Does_Not_Expose_Raw_Output()
    {
        var install = NewInstallDir();
        var runner = NewRunner(new FakeScript().FailLine("sensitive-password"), install,
            redaction: new ThrowingRedactionPolicy());
        var observer = new CollectObserver();
        await runner.DownloadAsync(Request(install), observer: observer);
        Assert.NotEmpty(observer.Lines);
        Assert.DoesNotContain(observer.Lines, l => l.Contains("sensitive-password"));
    }

    [Fact]
    public void Build_Commands_Batch_Anonymous()
    {
        var req = new SteamCmdRunRequest(new PublishedFileId(Item), new AppId(App), "steamcmd.exe", "C:\\install");
        var cmds = SteamCmdRunner.BuildCommands(req);
        Assert.Equal(new[] { "+force_install_dir", "C:\\install", "+login", "anonymous",
            "+workshop_download_item", "4000", "17906", "+quit" }, cmds);
        Assert.True(req.IsAnonymous);
    }

    [Fact]
    public void Build_Commands_Batch_With_User_Validate()
    {
        var req = new SteamCmdRunRequest(new PublishedFileId(Item), new AppId(App), "steamcmd.exe", "C:\\install",
            Validate: true, Username: "user1", Password: "pw2", GuardCode: "g3");
        var cmds = SteamCmdRunner.BuildCommands(req);
        Assert.Equal(new[] { "+force_install_dir", "C:\\install", "+login", "user1", "pw2", "g3",
            "+workshop_download_item", "4000", "17906", "+validate", "+quit" }, cmds);
        Assert.False(req.IsAnonymous);
    }

    private sealed class ReplacePolicy : IRedactionPolicy
    {
        private readonly string _secret, _replacement;
        public ReplacePolicy(string secret, string replacement) { _secret = secret; _replacement = replacement; }
        public string Redact(string? text) => (text ?? string.Empty).Replace(_secret, _replacement);
    }

    // ================================================== D3.6 串行化与句柄纪律 ==================================

    /// <summary>验收①：并发两任务→第二等待（串行）；两任务各自正确产物=句柄不互覆、无 NRE。</summary>
    [Fact]
    public async Task D36_Concurrent_Second_Task_Waits_Handle_Not_Overwritten()
    {
        var root = NewInstallDir();
        var slow = new FakeScript(Item).LoginOk().Downloading().WriteProduct(123456)
            .SuccessLine().HangSecs(4);          // 占槽 ~4s
        var fast = new FakeScript(Item2).LoginOk().Downloading().WriteProduct(67890)
            .WithSuccessBytes(67890).SuccessLine();
        var runner = NewRunnerMulti(root, new Dictionary<ulong, FakeScript> { [Item] = slow, [Item2] = fast },
            stallTimeout: TimeSpan.FromSeconds(60), waitTimeout: TimeSpan.FromSeconds(30));

        var t1 = runner.DownloadAsync(RequestFor(root, Item));
        await Task.Delay(300);                    // 让任务1拿到槽
        var sw = Stopwatch.StartNew();
        var r2 = await runner.DownloadAsync(RequestFor(root, Item2));
        sw.Stop();
        var r1 = await t1;

        Assert.True(r1.IsOk && r1.Value!.Outcome == SteamCmdOutcome.Success);
        Assert.True(r2.IsOk && r2.Value!.Outcome == SteamCmdOutcome.Success);
        // 第二任务实际等待了（耗时≈任务1剩余时间，而非瞬时）
        Assert.True(sw.Elapsed.TotalSeconds >= 2.0, $"第二任务应等待≥2s，实际 {sw.Elapsed.TotalSeconds:F1}s");
        // 句柄不互覆的证据：两任务各自的正则字节/估算不串号
        Assert.Equal(123456, r1.Value.BytesDone);
        Assert.Equal(67890, r2.Value.BytesDone);
        Assert.Equal(123456, r1.Value.EstimatedBytes);
        Assert.Equal(67890, r2.Value.EstimatedBytes);
        Assert.True(File.Exists(Path.Combine(root, slow.ContentRel, "mod.bin")));
        Assert.True(File.Exists(Path.Combine(root, fast.ContentRel, "mod.bin")));
    }

    /// <summary>验收②(M4)：等待超时→SteamError.Timeout；不产生 NRE、不覆盖句柄（第二进程从未启动）。</summary>
    [Fact]
    public async Task D36_Wait_Timeout_Maps_SteamError_No_Handle_Launched()
    {
        var root = NewInstallDir();
        var starts = 0;
        var slow = new FakeScript(Item).LoginOk().Downloading().WriteProduct(10)
            .SuccessLine().HangSecs(4);
        var runner = new SteamCmdRunner(null, stallTimeout: TimeSpan.FromSeconds(60), null,
            waitTimeout: TimeSpan.FromMilliseconds(600),
            psi => { Interlocked.Increment(ref starts); return BatchStart(slow.WriteTo(Path.Combine(root, "fake"), Path.Combine(root, slow.ContentRel)), psi); });

        var t1 = runner.DownloadAsync(RequestFor(root, Item));
        await Task.Delay(300);
        var r2 = await runner.DownloadAsync(RequestFor(root, Item2));   // relay 同一脚本占位（超时路径不启动进程）
        var r1 = await t1;

        Assert.False(r2.IsOk);
        Assert.Equal(SteamError.Timeout, r2.Error);                     // M4：映射而非挂死
        Assert.Equal(1, starts);                                        // 第二任务从未启动进程→无句柄
        // 不覆盖句柄：任务1照常成功（任务2的超时未碰任务1的进程）
        Assert.True(r1.IsOk && r1.Value!.Outcome == SteamCmdOutcome.Success);
    }

    /// <summary>验收③：等待期间取消→Cancelled；不 NRE、不误杀任务1进程（1.x 句柄 bug 原地断言）。</summary>
    [Fact]
    public async Task D36_Cancel_While_Waiting_Does_Not_Kill_First_Process()
    {
        var root = NewInstallDir();
        var slow = new FakeScript(Item).LoginOk().Downloading().WriteProduct(123456).SuccessLine().HangSecs(3);
        var fast = new FakeScript(Item2).LoginOk().Downloading().WriteProduct(1).SuccessLine();
        var runner = NewRunnerMulti(root, new Dictionary<ulong, FakeScript> { [Item] = slow, [Item2] = fast },
            stallTimeout: TimeSpan.FromSeconds(60), waitTimeout: TimeSpan.FromSeconds(30));

        var t1 = runner.DownloadAsync(RequestFor(root, Item));
        await Task.Delay(300);
        using var cts2 = new CancellationTokenSource();
        var t2 = runner.DownloadAsync(RequestFor(root, Item2), ct: cts2.Token);
        await Task.Delay(400);
        cts2.Cancel();                                  // 任务2 在等待槽时被取消
        var r2 = await t2;
        var r1 = await t1;

        Assert.True(r2.IsOk);
        Assert.Equal(SteamCmdOutcome.Cancelled, r2.Value!.Outcome);     // 等待期取消=Cancelled（未持槽）
        Assert.Equal(0, r2.Value.BytesDone);                             // 无 NRE：字段全部有值
        // 任务1进程未被动（句柄未被任务2触碰）：仍成功下完
        Assert.True(r1.IsOk && r1.Value!.Outcome == SteamCmdOutcome.Success);
        Assert.Equal(123456, r1.Value.BytesDone);
    }

    /// <summary>验收④（释放纪律/防早释）：任务完成后槽已释放→下一任务短超时也能立刻拿到。</summary>
    [Fact]
    public async Task D36_Slot_Released_After_Completion_Next_Task_Immediate()
    {
        var root = NewInstallDir();
        var first = new FakeScript(Item).LoginOk().Downloading().WriteProduct(123456).SuccessLine().HangSecs(1);
        var second = new FakeScript(Item2).LoginOk().Downloading().WriteProduct(5).SuccessLine();
        var runner = NewRunnerMulti(root, new Dictionary<ulong, FakeScript> { [Item] = first, [Item2] = second },
            stallTimeout: TimeSpan.FromSeconds(60), waitTimeout: TimeSpan.FromMilliseconds(800));

        var r1 = await runner.DownloadAsync(RequestFor(root, Item));
        var sw = Stopwatch.StartNew();
        var r2 = await runner.DownloadAsync(RequestFor(root, Item2));
        sw.Stop();

        Assert.True(r1.IsOk && r1.Value!.Outcome == SteamCmdOutcome.Success);
        Assert.True(r2.IsOk && r2.Value!.Outcome == SteamCmdOutcome.Success);  // 800ms 内拿到=已释放
        Assert.True(sw.Elapsed.TotalSeconds < 3.0);
    }
}
