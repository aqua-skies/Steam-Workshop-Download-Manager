using System.IO.Compression;
using System.Diagnostics;
using System.Net;
using System.Text;
using Swdm2.Core.Domain;
using Swdm2.Core.Paths;
using Swdm2.Core.Results;
using Swdm2.Steam.Resilience;
using Swdm2.Steam.SteamCmd;
using Swdm2.Steam.Web;
using Xunit;

namespace Swdm2.Steam.Tests.SteamCmd;

/// <summary>
/// D3.3 部署器离线测试（桩 HTTP + 桩探针）：
/// - 幂等快路径（0 请求 0 进程）；
/// - 损坏 zip 重下一次（幂等）；
/// - 版本校验语义（exit∈{0,7} + banner 版本串）；
/// - 非 ASCII 路径门控（实测约束：Fatal exit=-2）；
/// - 熔断器接入（RateLimited 记失败）。
/// </summary>
public sealed class SteamCmdDeployerTests
{
    private const string Banner = "Steam Console Client (c) Valve Corporation - version 1788292693";

    [Fact]
    public async Task Probe_Diagnostics_Expose_Only_Metadata_And_Preserve_Start_Exception()
    {
        var diagnostics = new List<SteamCmdProbeDiagnostic>();
        var secret = "private-path login password token stdout";
        var failure = new System.ComponentModel.Win32Exception(5, secret);
        var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");
        string? failedWorkingDirectory = null;
        var probe = new SteamCmdProcessProbe(null, psi =>
        {
            failedWorkingDirectory = psi.WorkingDirectory;
            Assert.NotEqual(Path.GetDirectoryName(exe), failedWorkingDirectory);
            throw failure;
        }, diagnostics.Add);
        var thrown = await Assert.ThrowsAsync<System.ComponentModel.Win32Exception>(() => probe.ProbeAsync(exe));
        Assert.Same(failure, thrown);
        Assert.NotNull(failedWorkingDirectory);
        Assert.False(Directory.Exists(failedWorkingDirectory));
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("start-failed", diagnostic.Stage);
        Assert.Equal(5, diagnostic.NativeErrorCode);
        Assert.Equal(typeof(System.ComponentModel.Win32Exception).FullName, diagnostic.ExceptionType);
        Assert.Null(diagnostic.ExitCode);
        Assert.False(diagnostic.BannerDetected);
        var metadata = System.Text.Json.JsonSerializer.Serialize(diagnostic);
        Assert.DoesNotContain(secret, metadata);
        Assert.DoesNotContain(exe, metadata);
        var failingCallback = new SteamCmdProcessProbe(null, _ => throw failure,
            _ => throw new InvalidOperationException("callback failure"));
        Assert.Same(failure, await Assert.ThrowsAsync<System.ComponentModel.Win32Exception>(
            () => failingCallback.ProbeAsync(exe)));
    }

    [Fact]
    public void Probe_Unicode_Temp_Falls_Back_To_Unique_Ascii_Exe_Child_And_Rejects_System_Directory()
    {
        var root = Path.Combine(Path.GetTempPath(), "swdm-probe-fallback-" + Guid.NewGuid().ToString("N"));
        if (root.Any(c => c > 127))
            root = Path.Combine(Environment.GetEnvironmentVariable("SWDM2_ASCII_ROOT")
                ?? throw new InvalidOperationException("Set SWDM2_ASCII_ROOT for the native cwd regression."),
                "probe-fallback-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string? first = null, second = null;
        try
        {
            var unicodeTemp = Path.Combine(root, "临时");
            var exe = Path.Combine(root, "steamcmd.exe");
            first = SteamCmdProcessProbe.CreateProbeWorkingDirectory(exe, unicodeTemp);
            second = SteamCmdProcessProbe.CreateProbeWorkingDirectory(exe, unicodeTemp);
            Assert.Equal(root, Path.GetDirectoryName(first));
            Assert.NotEqual(first, second);
            Assert.All(first, c => Assert.True(c <= 127));
            Assert.StartsWith("swdm-probe-", Path.GetFileName(first));
            Assert.Empty(Directory.GetFileSystemEntries(first));
            var systemExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");
            Assert.Throws<IOException>(() => SteamCmdProcessProbe.CreateProbeWorkingDirectory(systemExe, unicodeTemp));
        }
        finally
        {
            if (first is not null) Directory.Delete(first, recursive: false);
            if (second is not null) Directory.Delete(second, recursive: false);
            Directory.Delete(root, recursive: false);
        }
    }

    [Fact]
    public async Task Probe_Cleanup_Preserves_Native_Files_And_Start_Failure()
    {
        string? workingDirectory = null;
        var failure = new InvalidOperationException("Expected native stand-in start failure.");
        var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");
        var probe = new SteamCmdProcessProbe(null, psi =>
        {
            workingDirectory = psi.WorkingDirectory;
            File.WriteAllText(Path.Combine(workingDirectory, "native-evidence.txt"), "owned test evidence");
            throw failure;
        });
        try
        {
            Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => probe.ProbeAsync(exe)));
            Assert.NotNull(workingDirectory);
            Assert.Equal("owned test evidence", File.ReadAllText(Path.Combine(workingDirectory!, "native-evidence.txt")));
        }
        finally
        {
            if (workingDirectory is not null)
            {
                File.Delete(Path.Combine(workingDirectory, "native-evidence.txt"));
                Directory.Delete(workingDirectory, recursive: false);
            }
        }
    }

    [Fact]
    public async Task Process_Probe_Uses_Independent_Ascii_Child_Cwd_With_Unicode_Caller()
    {
        var root = Path.Combine(Path.GetTempPath(), "swdm-probe-cwd-" + Guid.NewGuid().ToString("N"));
        // TEMP may itself contain Unicode on a developer machine. Use the explicit ASCII test root then.
        if (root.Any(c => c > 127))
            root = Path.Combine(Environment.GetEnvironmentVariable("SWDM2_ASCII_ROOT")
                ?? throw new InvalidOperationException("Set SWDM2_ASCII_ROOT for the native cwd regression."),
                "probe-cwd-" + Guid.NewGuid().ToString("N"));
        var unicodeCaller = Path.Combine(root, "调用方");
        var exeDirectory = Path.Combine(root, "native");
        Directory.CreateDirectory(unicodeCaller);
        Directory.CreateDirectory(exeDirectory);
        var powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell", "v1.0", "powershell.exe");
        var originalCwd = Environment.CurrentDirectory;
        var diagnostics = new List<SteamCmdProbeDiagnostic>();
        string? childWorkingDirectory = null;
        var probe = new SteamCmdProcessProbe(TimeSpan.FromSeconds(15), psi =>
        {
            Assert.Equal(Path.GetFullPath(Path.Combine(exeDirectory, "steamcmd.exe")), psi.FileName);
            childWorkingDirectory = psi.WorkingDirectory;
            Assert.NotEqual(exeDirectory, childWorkingDirectory);
            Assert.True(Path.IsPathFullyQualified(childWorkingDirectory));
            Assert.All(childWorkingDirectory, c => Assert.True(c <= 127));
            Assert.StartsWith("swdm-probe-", Path.GetFileName(childWorkingDirectory));
            Assert.True(Directory.Exists(childWorkingDirectory));
            Assert.Empty(Directory.GetFileSystemEntries(childWorkingDirectory));
            // A separate caller process really starts in Unicode cwd; the nested native stand-in
            // receives the probe's cwd and prints its actual cwd plus a version banner. No global chdir.
            static string Quote(string value) => "'" + value.Replace("'", "''") + "'";
            var childCommand = "[Console]::WriteLine('CHILD_CWD_B64=' + [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes([Environment]::CurrentDirectory))); "
                + "[Console]::WriteLine('" + Banner + "')";
            var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(childCommand));
            var script = "[Console]::WriteLine('CALLER_CWD_B64=' + [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes([Environment]::CurrentDirectory))); "
                + "$s = New-Object Diagnostics.ProcessStartInfo; $s.FileName = " + Quote(powershell) + "; "
                + "$s.Arguments = '-NoProfile -NonInteractive -EncodedCommand " + encoded + "'; "
                + "$s.WorkingDirectory = " + Quote(psi.WorkingDirectory) + "; "
                + "$s.UseShellExecute = $false; $s.CreateNoWindow = $true; $s.RedirectStandardOutput = $true; "
                + "$p = [Diagnostics.Process]::Start($s); [Console]::Write($p.StandardOutput.ReadToEnd()); "
                + "$p.WaitForExit(); exit $p.ExitCode";
            var caller = new ProcessStartInfo(powershell)
            {
                WorkingDirectory = unicodeCaller, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
            };
            caller.ArgumentList.Add("-NoProfile"); caller.ArgumentList.Add("-NonInteractive");
            caller.ArgumentList.Add("-EncodedCommand");
            caller.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(script)));
            return Process.Start(caller)!;
        }, diagnostics.Add);
        try
        {
            var result = await probe.ProbeAsync(Path.Combine(exeDirectory, "steamcmd.exe"));
            Assert.Equal(0, result.ExitCode);
            // ASCII transport avoids Windows PowerShell's redirected console code-page loss.
            // Decode the actual child measurements and compare complete paths, including Unicode.
            string ActualCwd(string prefix)
            {
                var line = Assert.Single(result.StdOut.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries),
                    value => value.StartsWith(prefix, StringComparison.Ordinal));
                return Encoding.UTF8.GetString(Convert.FromBase64String(line[prefix.Length..]));
            }
            Assert.Equal(unicodeCaller, ActualCwd("CALLER_CWD_B64="));
            Assert.Equal(childWorkingDirectory, ActualCwd("CHILD_CWD_B64="));
            Assert.NotNull(childWorkingDirectory);
            Assert.False(Directory.Exists(childWorkingDirectory), "Successful probe must remove its empty cwd.");
            Assert.Contains(Banner, result.StdOut);
            Assert.Collection(diagnostics,
                d => Assert.Equal("started", d.Stage),
                d => { Assert.Equal("exited", d.Stage); Assert.Equal(0, d.ExitCode); Assert.True(d.BannerDetected); });
            Assert.Equal(originalCwd, Environment.CurrentDirectory);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Process_Probe_Caller_Cancellation_Kills_Parent_And_Child_Before_Returning()
    {
        var root = Path.Combine(Path.GetTempPath(), "swdm-probe-cancel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var childPidFile = Path.Combine(root, "child.pid");
        var powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell", "v1.0", "powershell.exe");
        var parentPid = 0;
        var childPid = 0;
        string? childWorkingDirectory = null;
        var originalCwd = Environment.CurrentDirectory;
        var diagnostics = new List<SteamCmdProbeDiagnostic>();
        using var caller = new CancellationTokenSource();
        var probe = new SteamCmdProcessProbe(TimeSpan.FromSeconds(30), psi =>
        {
            childWorkingDirectory = psi.WorkingDirectory;
            Assert.All(childWorkingDirectory, c => Assert.True(c <= 127));
            Assert.NotEqual(Path.GetDirectoryName(powershell), childWorkingDirectory);
            psi.FileName = powershell;
            psi.Arguments = string.Empty;
            psi.ArgumentList.Clear();
            psi.ArgumentList.Add("-NoProfile"); psi.ArgumentList.Add("-NonInteractive"); psi.ArgumentList.Add("-Command");
            psi.ArgumentList.Add("$child = Start-Process -FilePath '" + powershell.Replace("'", "''")
                + "' -ArgumentList '-NoProfile -NonInteractive -Command Start-Sleep -Seconds 60' -WindowStyle Hidden -PassThru; "
                + "[IO.File]::WriteAllText('" + childPidFile.Replace("'", "''") + "', $child.Id.ToString()); Start-Sleep -Seconds 60");
            var process = Process.Start(psi)!;
            parentPid = process.Id;
            return process;
        }, diagnostics.Add);
        try
        {
            var task = probe.ProbeAsync(powershell, caller.Token);
            var deadline = Stopwatch.StartNew();
            while (!File.Exists(childPidFile) && deadline.Elapsed < TimeSpan.FromSeconds(10))
                await Task.Delay(25);
            Assert.True(File.Exists(childPidFile), "The real fake-process child must start before cancellation.");
            childPid = int.Parse(await File.ReadAllTextAsync(childPidFile));
            Assert.True(IsAlive(parentPid)); Assert.True(IsAlive(childPid));
            caller.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task.WaitAsync(TimeSpan.FromSeconds(8)));
            Assert.False(IsAlive(parentPid), "Cancelled probe left its parent process running.");
            Assert.False(IsAlive(childPid), "Cancelled probe left its child process running.");
            Assert.NotNull(childWorkingDirectory);
            Assert.False(Directory.Exists(childWorkingDirectory), "Cancelled probe must remove its empty cwd.");
            Assert.Equal(originalCwd, Environment.CurrentDirectory);
            Assert.Contains(diagnostics, d => d.Stage == "cancelled"
                && (d.ExceptionType == typeof(OperationCanceledException).FullName
                    || d.ExceptionType == typeof(TaskCanceledException).FullName));
        }
        finally
        {
            caller.Cancel();
            foreach (var pid in new[] { parentPid, childPid })
            {
                try { if (pid > 0) using (var process = Process.GetProcessById(pid)) process.Kill(entireProcessTree: true); }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
            }
            Directory.Delete(root, true);
        }

        static bool IsAlive(int pid)
        {
            try { using var process = Process.GetProcessById(pid); return !process.HasExited; }
            catch (ArgumentException) { return false; }
        }
    }

    [Fact]
    public async Task Configured_Existing_Exe_Is_Probed_Without_Zip_Or_Download_And_Bad_Path_Is_Actionable()
    {
        var paths = new StubPaths();
        Directory.CreateDirectory(paths.Root);
        var exe = Path.Combine(paths.Root, "existing", "steamcmd.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
        await File.WriteAllBytesAsync(exe, "stub executable"u8.ToArray());
        var factory = new StubHttpFactory(MakeZip()); var probe = new StubProbe();
        var deployer = new SteamCmdDeployer(paths, factory, probe, configuredExePath: exe);
        var result = await deployer.EnsureAsync();
        Assert.True(result.IsOk); Assert.Equal(exe, result.Value!.ExePath);
        Assert.Equal(1, probe.Calls); Assert.Equal(0, factory.CreateCalls);
        Assert.Equal(string.Empty, result.Value.ZipSha256); Assert.Equal(0, result.Value.ZipBytes);
        Assert.False(Directory.Exists(paths.SteamCmdDirectory));
        var invalid = new SteamCmdDeployer(paths, factory, probe, configuredExePath: Path.Combine(paths.Root, "missing.exe"));
        Assert.Equal(SteamError.InvalidConfiguration, (await invalid.EnsureAsync()).Error);
        Assert.Equal(0, factory.CreateCalls);
    }

    private sealed class HangingBody : HttpContent
    {
        public TaskCompletionSource<bool> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<bool> Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CancellationToken BodyToken { get; private set; }
        public bool Disposed { get; private set; }
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
            => SerializeToStreamAsync(stream, context, CancellationToken.None);
        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken ct)
        {
            BodyToken = ct;
            await stream.WriteAsync(new byte[] { 1 }, ct);
            Started.TrySetResult(true);
            await Release.Task; // Deliberately ignores cancellation, like a stalled body transport.
        }
        protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
    }
    private sealed class HangingFactory(HangingBody body) : IHttpClientFactory
    {
        public Result<HttpClient, SteamError> CreateClient()
            => Result<HttpClient, SteamError>.Ok(new HttpClient(new OneShotHandler(_ =>
                new HttpResponseMessage(HttpStatusCode.OK) { Content = body })) { Timeout = TimeSpan.FromSeconds(10) });
    }

    [Fact]
    public async Task Download_Total_Deadline_Bounds_Body_After_Headers_And_Removes_Part()
    {
        var paths = new StubPaths(); var body = new HangingBody(); var probe = new StubProbe();
        var deployer = new SteamCmdDeployer(paths, new HangingFactory(body), probe,
            downloadTimeout: TimeSpan.FromMilliseconds(100));
        try
        {
            var run = deployer.EnsureAsync();
            await body.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
            var result = await run.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.False(result.IsOk); Assert.Equal(SteamError.Timeout, result.Error);
            Assert.True(body.BodyToken.IsCancellationRequested); Assert.True(body.Disposed);
            Assert.Equal(0, probe.Calls);
            Assert.False(File.Exists(Path.Combine(paths.SteamCmdDirectory, "steamcmd.zip.part")));
            Assert.False(File.Exists(Path.Combine(paths.SteamCmdDirectory, "steamcmd.fingerprint.json")));
        }
        finally { body.Release.TrySetResult(true); }
    }

    [Fact]
    public async Task Caller_Cancellation_Ends_Noncooperative_Body_Without_Reporting_Timeout()
    {
        var paths = new StubPaths(); var body = new HangingBody(); var probe = new StubProbe();
        using var caller = new CancellationTokenSource();
        var deployer = new SteamCmdDeployer(paths, new HangingFactory(body), probe,
            downloadTimeout: TimeSpan.FromSeconds(5));
        try
        {
            var run = deployer.EnsureAsync(caller.Token);
            await body.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
            caller.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(TimeSpan.FromSeconds(2)));
            Assert.True(body.BodyToken.IsCancellationRequested); Assert.True(body.Disposed);
            Assert.Equal(0, probe.Calls);
            Assert.False(File.Exists(Path.Combine(paths.SteamCmdDirectory, "steamcmd.zip.part")));
        }
        finally { body.Release.TrySetResult(true); }
    }

    /// <summary>桩 HTTP 工厂：按 Url 返回预设 zip 字节或状态码；计数 CreateClient 调用。</summary>
    private sealed class StubHttpFactory : IHttpClientFactory
    {
        private readonly byte[] _zip;
        public int CreateCalls { get; private set; }
        public HttpStatusCode? FailStatus { get; set; }

        public StubHttpFactory(byte[] zip) => _zip = zip;

        public Result<HttpClient, SteamError> CreateClient()
        {
            CreateCalls++;
            if (FailStatus is { } code)
                return Result<HttpClient, SteamError>.Ok(OneShotClient(code));
            return Result<HttpClient, SteamError>.Ok(OneShotClient(_zip));
        }

        private static HttpClient OneShotClient(HttpStatusCode code)
            => new HttpClient(new OneShotHandler(_ => new HttpResponseMessage(code))) { Timeout = TimeSpan.FromSeconds(5) };

        private static HttpClient OneShotClient(byte[] bytes)
            => new HttpClient(new OneShotHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }))
            { Timeout = TimeSpan.FromSeconds(5) };
    }

    private sealed class OneShotHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;
        private int _used;
        public OneShotHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (Interlocked.Exchange(ref _used, 1) == 1)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            return Task.FromResult(_respond(request));
        }
    }

    /// <summary>桩探针：预设 (exit, stdout)；计数调用。</summary>
    private sealed class StubProbe : ISteamCmdVersionProbe
    {
        public int Calls { get; private set; }
        private readonly Queue<(int exit, string stdout)> _results = new();

        public void Enqueue(int exit, string stdout) => _results.Enqueue((exit, stdout));

        public Task<VersionProbeResult> ProbeAsync(string exePath, CancellationToken ct = default)
        {
            Calls++;
            var (exit, stdout) = _results.Count > 0 ? _results.Dequeue() : (0, Banner);
            return Task.FromResult(new VersionProbeResult(exit, stdout));
        }
    }

    /// <summary>ASCII 临时根的 PathService 桩（沙箱工作区路径含中文→steamcmd 实测不可启动）。</summary>
    private sealed class StubPaths : IPathService
    {
        public string Root { get; }
        public PathMode Mode => PathMode.Portable;
        public string SteamCmdDirectory { get; }
        public StubPaths()
        {
            // GetTempPath 在 driver 下重定向到工作区 .dtmp（沙箱拒 dotnet 进程写真实 %TEMP%）；
            // 中文路径无害——ASCII 门控在探针级，桩探针不启动进程。
            Root = Path.Combine(Path.GetTempPath(), "swdm2_d33_" + Guid.NewGuid().ToString("N")[..8]);
            SteamCmdDirectory = Path.Combine(Root, "steamcmd");
        }
        public string WorkshopContent(AppId app) => Path.Combine(Root, "content", app.Value.ToString());
        public string DownloadStaging(DownloadTaskId taskId) => Path.Combine(Root, "staging", taskId.Value.ToString());
        public string LogDirectory => Path.Combine(Root, "logs");
        public string ConfigFile => Path.Combine(Root, "config.json");
        public string CredentialsFile => Path.Combine(Root, "credentials.bin");
        public void EnsureDirectories() { if (!Directory.Exists(Root)) Directory.CreateDirectory(Root); }
    }

    /// <summary>ASCII 临时基：GetTempPath 在 driver 下被重定向到含中文的 .dtmp（实测 steamcmd Fatal exit=-2），LocalApplicationData 不受 TMP 重定向影响。</summary>
    private static string AsciiTempBase()
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp");

    private static byte[] MakeZip()
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = zip.CreateEntry("steamcmd.exe");
            using var es = entry.Open();
            es.Write("MZ stub"u8);
        }
        return ms.ToArray();
    }

    [Fact]
    public async Task First_Deploy_Downloads_Extracts_Probes_And_Records_Baseline()
    {
        var zip = MakeZip();
        var factory = new StubHttpFactory(zip);
        var probe = new StubProbe();
        probe.Enqueue(0, Banner);
        var paths = new StubPaths();
        var d = new SteamCmdDeployer(paths, factory, probe, zipUrl: "https://test.invalid/steamcmd.zip");

        var result = await d.EnsureAsync();

        Assert.True(result.IsOk);
        Assert.Equal(1, factory.CreateCalls);
        Assert.Equal(1, probe.Calls);
        Assert.Equal("1788292693", result.Value!.Version);
        Assert.True(File.Exists(Path.Combine(paths.SteamCmdDirectory, "steamcmd.exe")));
        Assert.True(File.Exists(Path.Combine(paths.SteamCmdDirectory, "steamcmd.fingerprint.json")));
        Assert.True(d.Current is not null);
    }

    [Fact]
    public async Task Second_Deploy_Is_Idempotent_Zero_Request_Zero_Process()
    {
        var zip = MakeZip();
        var factory = new StubHttpFactory(zip);
        var probe = new StubProbe();
        probe.Enqueue(0, Banner);
        var paths = new StubPaths();
        var d = new SteamCmdDeployer(paths, factory, probe);

        await d.EnsureAsync();
        var beforeCalls = factory.CreateCalls;
        var beforeProbes = probe.Calls;

        var second = await d.EnsureAsync();

        Assert.True(second.IsOk);
        Assert.Equal(beforeCalls, factory.CreateCalls);   // 0 次下载
        Assert.Equal(beforeProbes, probe.Calls);          // 0 次探针
        Assert.Equal("1788292693", second.Value!.Version);
    }

    [Fact]
    public async Task Corrupt_Local_Zip_Triggers_Redownload_Once()
    {
        var zip = MakeZip();
        var factory = new StubHttpFactory(zip);
        var probe = new StubProbe();
        probe.Enqueue(0, Banner);
        probe.Enqueue(0, Banner);
        var paths = new StubPaths();
        var d = new SteamCmdDeployer(paths, factory, probe);

        var first = await d.EnsureAsync();
        Assert.True(first.IsOk);

        // 损坏本地 zip（基线不符）
        File.WriteAllBytes(Path.Combine(paths.SteamCmdDirectory, "steamcmd.zip"), "not-a-zip"u8.ToArray());

        var second = await d.EnsureAsync();
        Assert.True(second.IsOk);
        Assert.True(factory.CreateCalls >= 2);     // 至少重下一次
        Assert.True(second.Value!.Version == "1788292693");
    }

    [Fact]
    public async Task Download_Failure_Maps_RateLimited_And_Records_Breaker()
    {
        var factory = new StubHttpFactory(MakeZip()) { FailStatus = HttpStatusCode.TooManyRequests };
        var probe = new StubProbe();
        var time = new FakeTime();
        var breaker = new CircuitBreaker(time);
        var paths = new StubPaths();
        var d = new SteamCmdDeployer(paths, factory, probe, breaker: breaker);

        var result = await d.EnsureAsync();

        Assert.False(result.IsOk);
        Assert.Equal(SteamError.RateLimited, result.Error);
        Assert.Equal(1, breaker.GetFailureCount(SteamCmdDeployer.Bucket));
    }

    [Fact]
    public async Task Bad_Exit_Code_Fails_VersionCheck()
    {
        var factory = new StubHttpFactory(MakeZip());
        var probe = new StubProbe();
        probe.Enqueue(9, Banner);   // 非法退出码
        var paths = new StubPaths();
        var d = new SteamCmdDeployer(paths, factory, probe);

        var result = await d.EnsureAsync();

        Assert.False(result.IsOk);
        Assert.Equal(SteamError.VersionCheck, result.Error);
        Assert.False(File.Exists(Path.Combine(paths.SteamCmdDirectory, "steamcmd.fingerprint.json"))); // 失败不写基线
    }

    [Fact]
    public async Task Banner_Version_Unparseable_Fails_VersionCheck()
    {
        var factory = new StubHttpFactory(MakeZip());
        var probe = new StubProbe();
        probe.Enqueue(0, "some output without banner version line");
        var paths = new StubPaths();
        var d = new SteamCmdDeployer(paths, factory, probe);

        var result = await d.EnsureAsync();

        Assert.False(result.IsOk);
        Assert.Equal(SteamError.VersionCheck, result.Error);
    }

    [Fact]
    public async Task Restart_Exit_Seven_Is_Accepted_After_Self_Update()
    {
        var factory = new StubHttpFactory(MakeZip());
        var probe = new StubProbe();
        probe.Enqueue(7, Banner);   // 自更新重启语义
        var paths = new StubPaths();
        var d = new SteamCmdDeployer(paths, factory, probe);

        var result = await d.EnsureAsync();

        Assert.True(result.IsOk);
        Assert.Equal("1788292693", result.Value!.Version);
    }

    [Fact]
    public async Task Non_Ascii_Deploy_Directory_Rejected_By_Probe_As_InvalidConfiguration()
    {
        var factory = new StubHttpFactory(MakeZip());
        // 真实探针（ASCII 门控在其内部——沙箱中文路径不启动进程）
        var paths = new NonAsciiStubPaths();
        var d = new SteamCmdDeployer(paths, factory, new SteamCmdProcessProbe());

        var result = await d.EnsureAsync();

        Assert.False(result.IsOk);
        Assert.Equal(SteamError.InvalidConfiguration, result.Error);
        Assert.Equal(0, factory.CreateCalls); // Reject the unusable auto directory before downloading a zip.
    }

    [Fact]
    public async Task Circuit_Open_Short_Circuits_Without_Request()
    {
        var factory = new StubHttpFactory(MakeZip());
        var probe = new StubProbe();
        probe.Enqueue(0, Banner);
        var time = new FakeTime();
        var breaker = new CircuitBreaker(time);
        for (var i = 0; i < 5; i++) breaker.RecordFailure(SteamCmdDeployer.Bucket);
        var paths = new StubPaths();
        var d = new SteamCmdDeployer(paths, factory, probe, breaker: breaker);

        var result = await d.EnsureAsync();

        Assert.False(result.IsOk);
        Assert.Equal(SteamError.CircuitOpen, result.Error);
        Assert.Equal(0, factory.CreateCalls);
    }

    private sealed class NonAsciiStubPaths : IPathService
    {
        // 固定/相对根会在 bin 下残留上轮基线（快路径命中→不再探针，测试假过）；每次唯一
        public string Root => Path.Combine(Path.GetTempPath(), "非ASCII根_" + _id);
        private readonly string _id = Guid.NewGuid().ToString("N")[..8];
        public PathMode Mode => PathMode.Portable;
        public string SteamCmdDirectory => Path.Combine(Root, "steamcmd");
        public string WorkshopContent(AppId app) => throw new NotImplementedException();
        public string DownloadStaging(DownloadTaskId taskId) => throw new NotImplementedException();
        public string LogDirectory => throw new NotImplementedException();
        public string ConfigFile => throw new NotImplementedException();
        public string CredentialsFile => throw new NotImplementedException();
        public void EnsureDirectories() { }
    }

    /// <summary>假钟（推进逻辑时间测熔断；ResilienceTests 同模式）。</summary>
    private sealed class FakeTime : ITimeProvider
    {
        public DateTime UtcNow { get; set; } = new DateTime(2026, 10, 2, 0, 0, 0, DateTimeKind.Utc);
        public Task DelayAsync(TimeSpan delay, CancellationToken ct = default) => Task.CompletedTask;
    }
}
