using System.Globalization;
using System.Security.Cryptography;
using Swdm2.Core.Domain;
using Swdm2.Core.Options;
using Swdm2.Core.Paths;
using Swdm2.Core.Results;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Providers;
using Swdm2.Downloads.Queue;
using Swdm2.Steam.Resilience;
using Swdm2.Steam.SteamCmd;
using Swdm2.Steam.Web;
using Xunit;

namespace Swdm2.Downloads.Tests.Providers;

/// <summary>Real anonymous deployer/runner fallback; success requires published final files.</summary>
public sealed class RouterFallbackOnlineIntegrationTests
{
    [Fact]
    public async Task Router_Fallback_To_Real_SteamCmd_Lands_File()
    {
        if (Environment.GetEnvironmentVariable("SWDM2_SKIP_ONLINE") == "1")
        {
            Console.WriteLine("[ONLINE-SKIP] SWDM2_SKIP_ONLINE=1; no real download validated.");
            return;
        }

        var (app, itemId) = Identity();
        var parent = Environment.GetEnvironmentVariable("SWDM2_ASCII_ROOT");
        if (string.IsNullOrWhiteSpace(parent)) parent = Path.Combine(Path.GetTempPath(), "swdm2-online-evidence");
        var configuredExe = ConfiguredExe(parent);
        var root = Path.GetFullPath(Path.Combine(parent, "router-" + Guid.NewGuid().ToString("N")));
        Assert.True(root.All(c => c <= 127), "Set SWDM2_ASCII_ROOT to a writable ASCII evidence directory.");
        Directory.CreateDirectory(root);
        var gate = new object();
        void Diag(string line)
        {
            lock (gate)
            {
                var text = $"{DateTimeOffset.UtcNow:O} DIAG {line}";
                Console.WriteLine(text);
                File.AppendAllText(Path.Combine(root, "diagnostic.log"), text + Environment.NewLine);
            }
        }

        var paths = new OnlinePaths(root);
        var destination = Path.Combine(paths.WorkshopContent(app), itemId.ToString());
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(4));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Diag($"configuredSteamCmdExe={configuredExe ?? "<fresh deployment>"}");
        Diag($"root={root}; app={app}; item={itemId}; destination={destination}; deadlineSeconds=240; anonymous=true");
        try
        {
            var factory = new SteamHttpClientFactory(new SteamOptions { Proxy = ProxyMode.SystemProxy });
            var deployer = new RecordingDeployer(new SteamCmdDeployer(paths, factory, new SteamCmdProcessProbe(),
                configuredExePath: configuredExe), Diag);
            var runner = new RecordingRunner(new SteamCmdRunner(), Diag);
            var bus = new RecordingBus(Diag);
            var fallback = new SteamCmdProvider(deployer, runner, bus, new CircuitBreaker(new SystemTimeProvider()));
            var router = new DownloadProviderRouter(new FailingPrimary(), fallback, bus);
            var item = new WorkshopItem(itemId, app, $"Online workshop item {itemId}");
            var task = new DownloadTask(DownloadTaskId.New(), item, app, destination) { Provider = DownloadProvider.SteamCmd };
            var ok = await router.ExecuteAsync(new DownloadTaskEntry(task), deadline.Token);
            Diag($"routerOk={ok}; elapsedSeconds={watch.Elapsed.TotalSeconds:F1}; cancelled={deadline.IsCancellationRequested}");
            Assert.Contains(bus.Messages, message => message.Contains("provider 已切换", StringComparison.Ordinal));
            Assert.True(ok, $"Real router fallback failed. See {root}/diagnostic.log");
            Assert.True(runner.LastResult.HasValue, "The real runner must have executed.");
            var result = runner.LastResult!.Value;
            Assert.True(result.IsOk, $"Real runner failed: {result.Error}");
            Assert.True(result.Value?.Outcome == SteamCmdOutcome.Success,
                $"Runner IsOk alone is insufficient: {result.Value?.Outcome}; {result.Value?.Message}");
            Assert.True(result.Value!.BytesDone > 0);
            Assert.Contains(DownloadState.Completed, bus.States);
            Assert.True(Directory.Exists(destination), $"Exact final item directory missing: {destination}");
            Assert.False(Directory.Exists(Path.Combine(destination, "steamapps")), "Final Mod directory must not contain native SteamCMD layout.");
            var files = Directory.GetFiles(destination, "*", SearchOption.AllDirectories);
            Assert.NotEmpty(files);
            Assert.True(files.Sum(file => new FileInfo(file).Length) > 0, "Final files must contain downloaded bytes.");
        }
        catch (OperationCanceledException ex) when (deadline.IsCancellationRequested)
        {
            Diag($"outcome=TotalDeadlineExpired; elapsedSeconds={watch.Elapsed.TotalSeconds:F1}");
            throw new TimeoutException("Real fallback exceeded its four-minute deployment/download deadline.", ex);
        }
        finally
        {
            WriteEvidence(root, destination, Diag);
            Diag($"evidence retained; elapsedSeconds={watch.Elapsed.TotalSeconds:F1}");
        }
    }

    private static string? ConfiguredExe(string evidenceBase)
    {
        var value = Environment.GetEnvironmentVariable("SWDM2_ONLINE_STEAMCMD_EXE");
        if (value is null) return null; // Default remains a fresh production deployment.
        Assert.True(Path.IsPathFullyQualified(value) && value.All(c => c <= 127) && File.Exists(value),
            "SWDM2_ONLINE_STEAMCMD_EXE must be an explicit existing absolute ASCII executable path.");
        var exe = Path.GetFullPath(value);
        var prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(evidenceBase)) + Path.DirectorySeparatorChar;
        Assert.True(exe.StartsWith(prefix, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal),
            "Reused SteamCMD must remain inside SWDM2_ASCII_ROOT test evidence, never a user installation.");
        Assert.Equal("steamcmd.exe", Path.GetFileName(exe), ignoreCase: true);
        var deploymentRoot = Path.GetDirectoryName(exe)!;
        Assert.True(File.Exists(Path.Combine(deploymentRoot, "steamcmd.fingerprint.json"))
            && File.Exists(Path.Combine(deploymentRoot, "..", "diagnostic.log")),
            "Reused executable must come from a retained real test deployment.");
        return exe;
    }

    private static (AppId App, PublishedFileId Item) Identity()
    {
        var app = Environment.GetEnvironmentVariable("SWDM2_ONLINE_APP_ID");
        var item = Environment.GetEnvironmentVariable("SWDM2_ONLINE_ITEM_ID");
        if (app is null && item is null) return (new AppId(4000), new PublishedFileId(135509255));
        Assert.True(app is not null && item is not null, "SWDM2_ONLINE_APP_ID and SWDM2_ONLINE_ITEM_ID must be supplied together.");
        Assert.True(int.TryParse(app, NumberStyles.None, CultureInfo.InvariantCulture, out var appValue) && appValue > 0, "Invalid online AppId.");
        Assert.True(ulong.TryParse(item, NumberStyles.None, CultureInfo.InvariantCulture, out var itemValue) && itemValue > 0, "Invalid online workshop ID.");
        return (new AppId(appValue), new PublishedFileId(itemValue));
    }

    private static void WriteEvidence(string root, string destination, Action<string> diag)
    {
        var files = Directory.Exists(destination) ? Directory.GetFiles(destination, "*", SearchOption.AllDirectories) : Array.Empty<string>();
        var rows = new List<string> { "relative-path\tbytes\tsha256" };
        foreach (var file in files.OrderBy(file => file, StringComparer.Ordinal))
        {
            using var stream = File.OpenRead(file);
            var hash = Convert.ToHexString(SHA256.HashData(stream));
            rows.Add($"{Path.GetRelativePath(destination, file)}\t{stream.Length}\t{hash}");
            diag($"landedFile={file}; bytes={stream.Length}; sha256={hash}");
        }
        File.WriteAllLines(Path.Combine(root, "landed-files.tsv"), rows);
        File.WriteAllLines(Path.Combine(root, "retained-files.txt"),
            Directory.GetFiles(root, "*", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(root, file)));
        diag($"landedCount={files.Length}; landedBytes={files.Sum(file => new FileInfo(file).Length)}; manifest={Path.Combine(root, "landed-files.tsv")}");
    }

    private sealed class FailingPrimary : IDownloadProvider, IReportLastError
    {
        public Exception? LastError { get; private set; }
        public Task<bool> ExecuteAsync(DownloadTaskEntry entry, CancellationToken ct)
        {
            LastError = new DownloadProviderException(SteamError.AuthRequired, "Controlled primary failure to exercise the real anonymous fallback.");
            return Task.FromResult(false);
        }
        public Task PauseAsync(DownloadTaskId taskId) => Task.CompletedTask;
        public Task CancelAsync(DownloadTaskId taskId) => Task.CompletedTask;
        public Func<DownloadTask, CancellationToken, Task>? ProcessSlotAcquirer { get; set; }
    }

    private sealed class RecordingDeployer(ISteamCmdDeployer inner, Action<string> diag) : ISteamCmdDeployer
    {
        public SteamCmdDeployment? Current => inner.Current;
        public async Task<Result<SteamCmdDeployment, SteamError>> EnsureAsync(CancellationToken ct = default)
        {
            var result = await inner.EnsureAsync(ct);
            diag($"deploymentIsOk={result.IsOk}; error={result.Error}; exe={result.Value?.ExePath}; version={result.Value?.Version}");
            return result;
        }
    }

    private sealed class RecordingRunner(ISteamCmdRunner inner, Action<string> diag) : ISteamCmdRunner
    {
        public Result<SteamCmdRunResult, SteamError>? LastResult { get; private set; }
        public async Task<Result<SteamCmdRunResult, SteamError>> DownloadAsync(SteamCmdRunRequest request,
            IProgress<SteamCmdProgress>? progress = null, CancellationToken ct = default, ISteamCmdLineObserver? observer = null)
        {
            diag($"runnerNativeInstall={request.InstallDir}; app={request.App}; item={request.ItemId}; anonymous={request.IsAnonymous}");
            var result = await inner.DownloadAsync(request, progress, ct, observer);
            LastResult = result;
            diag($"runnerIsOk={result.IsOk}; outcome={result.Value?.Outcome}; error={result.Error}; bytes={result.Value?.BytesDone}; product={result.Value?.ProductPath}; message={result.Value?.Message}");
            return result;
        }
    }

    private sealed class RecordingBus(Action<string> diag) : IDownloadEventBus
    {
        public List<string> Messages { get; } = new();
        public List<DownloadState> States { get; } = new();
        public Task ReportProgressAsync(DownloadTaskId taskId, ulong bytesReceived, ulong? totalBytes,
            DownloadState? state = null, IReadOnlyList<int>? segments = null, string? message = null, CancellationToken ct = default, bool bytesReceivedKnown = true)
        {
            lock (Messages)
            {
                if (message is not null) Messages.Add(message);
                if (state.HasValue) States.Add(state.Value);
            }
            diag($"busState={state}; bytes={bytesReceived}; total={totalBytes}; message={message}");
            return Task.CompletedTask;
        }
        public IDisposable Subscribe(Func<ProgressSnapshot, Task> handler) => new NopDisp();
        public ProgressSnapshot? GetLatest(DownloadTaskId taskId) => null;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        private sealed class NopDisp : IDisposable { public void Dispose() { } }
    }
}

internal sealed class OnlinePaths(string root) : IPathService
{
    public string Root => root;
    public PathMode Mode => PathMode.Portable;
    public string SteamCmdDirectory => Path.Combine(root, "steamcmd");
    public string WorkshopContent(AppId app) => Path.Combine(root, "content", app.ToString());
    public string DownloadStaging(DownloadTaskId taskId) => Path.Combine(root, "staging", taskId.ToString());
    public string LogDirectory => Path.Combine(root, "logs");
    public string ConfigFile => Path.Combine(root, "config.json");
    public string CredentialsFile => Path.Combine(root, "credentials.bin");
    public void EnsureDirectories() { }
}
