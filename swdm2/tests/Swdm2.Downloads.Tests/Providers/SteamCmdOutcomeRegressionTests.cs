using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Providers;
using Swdm2.Downloads.Queue;
using Swdm2.Steam.Resilience;
using Swdm2.Steam.SteamCmd;
using Xunit;

namespace Swdm2.Downloads.Tests.Providers;

public sealed class SteamCmdOutcomeRegressionTests : IDisposable
{
    private readonly string _root = CreateRoot();

    private static string CreateRoot()
    {
        var parent = Path.GetFullPath(Environment.GetEnvironmentVariable("SWDM2_ASCII_TEST_ROOT")
            ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        var root = Path.Combine(parent, "swdm2-tests", "outcomes-" + Guid.NewGuid().ToString("N"));
        if (root.Any(c => c >= 128))
            throw new InvalidOperationException("Set SWDM2_ASCII_TEST_ROOT to an ASCII test directory.");
        Directory.CreateDirectory(root);
        return root;
    }

    public void Dispose()
    {
        var full = Path.GetFullPath(_root);
        if (!string.Equals(full, _root, StringComparison.OrdinalIgnoreCase)
            || !Path.GetFileName(full).StartsWith("outcomes-", StringComparison.Ordinal)
            || !string.Equals(Path.GetFileName(Path.GetDirectoryName(full)), "swdm2-tests", StringComparison.Ordinal))
            throw new InvalidOperationException("Refusing to clean an unexpected test directory.");
        if (Directory.Exists(full)) Directory.Delete(full, recursive: true);
    }
    [Fact]
    public async Task Cdn_Publication_Waits_For_Native_Run_At_Same_Canonical_Destination()
    {
        var nativeEntry = Entry();
        var runner = new Runner();
        await using var bus = new DownloadEventBus(1);
        var native = new SteamCmdProvider(new Deployer(_root), runner, bus, new Breaker());
        var nativeExecution = native.ExecuteAsync(nativeEntry, CancellationToken.None);
        await runner.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using var cancellation = new CancellationTokenSource();
        var client = new CdnPublicationTests.Client("success", cancellation);
        var cdn = new SteamKitCdnProvider(new CdnPublicationTests.Session(), client, bus);
        var cdnEntry = new DownloadTaskEntry(nativeEntry.Task with
        {
            Id = DownloadTaskId.New(), Provider = DownloadProvider.SteamKitCdn,
            DestinationDirectory = nativeEntry.Task.DestinationDirectory + Path.DirectorySeparatorChar
        });
        var cdnExecution = cdn.ExecuteAsync(cdnEntry, CancellationToken.None);
        Assert.False(client.ChunksStarted);
        Assert.False(cdnExecution.IsCompleted);
        runner.Pending.SetResult(Run(SteamCmdOutcome.Success, "native"));
        Assert.True(await nativeExecution.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.True(await cdnExecution.WaitAsync(TimeSpan.FromSeconds(5)), cdn.LastError?.ToString());
        Assert.Equal(new byte[] { 1, 2 }, File.ReadAllBytes(Path.Combine(nativeEntry.Task.DestinationDirectory, "nested", "payload.bin")));
    }

    [Fact]
    public async Task Failed_Native_Run_Preserves_Last_Observed_Progress()
    {
        var entry=Entry();
        var runner=new Runner();
        await using var bus=new DownloadEventBus(1);
        var provider=new SteamCmdProvider(new Deployer(_root),runner,bus,new Breaker());
        var execution=provider.ExecuteAsync(entry,CancellationToken.None);
        await runner.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await bus.ReportProgressAsync(entry.Task.Id,42,100,DownloadState.Downloading);
        runner.Pending.SetResult(Run(SteamCmdOutcome.Failed,"failure"));
        Assert.False(await execution.WaitAsync(TimeSpan.FromSeconds(5)));
        var snapshot=bus.GetLatest(entry.Task.Id)!;
        Assert.Equal(DownloadState.Failed,snapshot.State);
        Assert.Equal(42UL,snapshot.BytesReceived);
        Assert.Equal(100UL,snapshot.TotalBytes);
    }

    [Theory]
    [InlineData(SteamCmdOutcome.Success)]
    [InlineData(SteamCmdOutcome.LoginFailure)]
    [InlineData(SteamCmdOutcome.ItemNotFound)]
    [InlineData(SteamCmdOutcome.Failed)]
    [InlineData(SteamCmdOutcome.Cancelled)]
    [InlineData(SteamCmdOutcome.StallKilled)]
    public async Task Ok_Result_Completes_Only_For_Success_And_Preserves_Redacted_Failure_Detail(SteamCmdOutcome outcome)
    {
        var entry = Entry();
        var breaker = new Breaker();
        var runner = new Runner { Immediate = Run(outcome, "Readable diagnostic password=secret token=hidden +login user pass guard") };
        await using var bus = new DownloadEventBus(1);
        var provider = new SteamCmdProvider(new Deployer(_root), runner, bus, breaker);
        var success = await provider.ExecuteAsync(entry, CancellationToken.None);
        var snapshot = bus.GetLatest(entry.Task.Id)!;
        Assert.Equal(outcome == SteamCmdOutcome.Success, success);
        Assert.Equal(outcome == SteamCmdOutcome.Success ? DownloadState.Completed
            : outcome == SteamCmdOutcome.Cancelled ? DownloadState.Cancelled : DownloadState.Failed, snapshot.State);
        Assert.Equal(outcome == SteamCmdOutcome.Success ? 1 : 0, breaker.Successes);
        Assert.Equal(outcome is SteamCmdOutcome.Success or SteamCmdOutcome.Cancelled ? 0 : 1, breaker.Failures);
        if (outcome != SteamCmdOutcome.Success)
        {
            Assert.Contains("Readable diagnostic", snapshot.Message!);
            Assert.Contains(outcome.ToString(), snapshot.Message!);
            Assert.DoesNotContain("secret", snapshot.Message!);
            Assert.DoesNotContain("hidden", snapshot.Message!);
            Assert.DoesNotContain("user pass guard", snapshot.Message!);
        }
        if (outcome == SteamCmdOutcome.Cancelled) Assert.Equal(DownloadState.Cancelled, entry.State);
        if (outcome == SteamCmdOutcome.Success)
            Assert.Equal(100, new FileInfo(Path.Combine(entry.Task.DestinationDirectory, "content.bin")).Length);
        else Assert.False(Directory.Exists(entry.Task.DestinationDirectory));
    }

    [Theory]
    [InlineData(false, SteamCmdOutcome.Success)]
    [InlineData(false, SteamCmdOutcome.LoginFailure)]
    [InlineData(false, SteamCmdOutcome.ItemNotFound)]
    [InlineData(false, SteamCmdOutcome.Failed)]
    [InlineData(false, SteamCmdOutcome.Cancelled)]
    [InlineData(false, SteamCmdOutcome.StallKilled)]
    [InlineData(true, SteamCmdOutcome.Success)]
    [InlineData(true, SteamCmdOutcome.LoginFailure)]
    [InlineData(true, SteamCmdOutcome.ItemNotFound)]
    [InlineData(true, SteamCmdOutcome.Failed)]
    [InlineData(true, SteamCmdOutcome.Cancelled)]
    [InlineData(true, SteamCmdOutcome.StallKilled)]
    public async Task Pause_And_Cancel_Win_Over_Every_Late_Outcome_And_Progress(bool cancel, SteamCmdOutcome lateOutcome)
    {
        var entry = Entry();
        var breaker = new Breaker();
        var runner = new Runner();
        await using var bus = new DownloadEventBus(1);
        var provider = new SteamCmdProvider(new Deployer(_root), runner, bus, breaker);
        var execution = provider.ExecuteAsync(entry, CancellationToken.None);
        await runner.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        runner.Progress!.Report(new SteamCmdProgress(20, 20, "Before stop"));
        if (cancel) await provider.CancelAsync(entry.Task.Id);
        else await provider.PauseAsync(entry.Task.Id);
        Assert.True(runner.Token.IsCancellationRequested);
        var stopped = bus.GetLatest(entry.Task.Id)!;
        Assert.Equal(cancel ? DownloadState.Cancelled : DownloadState.Paused, stopped.State);
        runner.Progress.Report(new SteamCmdProgress(100, 100, "Late progress"));
        runner.Pending.SetResult(Run(lateOutcome, "Late terminal result"));
        Assert.False(await execution);
        Assert.Same(stopped, bus.GetLatest(entry.Task.Id));
        runner.Progress.Report(new SteamCmdProgress(100, 100, "Progress after finalization"));
        Assert.Same(stopped, bus.GetLatest(entry.Task.Id));
        Assert.Equal(0, breaker.Successes);
        Assert.Equal(0, breaker.Failures);
        Assert.False(Directory.Exists(entry.Task.DestinationDirectory));
    }

    [Fact]
    public async Task External_Cancellation_Rejects_Late_Success_Without_Recording_A_Failure()
    {
        var entry = Entry();
        var breaker = new Breaker();
        var runner = new Runner();
        await using var bus = new DownloadEventBus(1);
        var provider = new SteamCmdProvider(new Deployer(_root), runner, bus, breaker);
        using var ct = new CancellationTokenSource();
        var executing = provider.ExecuteAsync(entry, ct.Token);
        await runner.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        ct.Cancel();
        runner.Pending.SetResult(Run(SteamCmdOutcome.Success, "Late success"));
        Assert.False(await executing);
        Assert.Equal(DownloadState.Cancelled, entry.State);
        Assert.Equal(DownloadState.Cancelled, bus.GetLatest(entry.Task.Id)!.State);
        Assert.Equal(0, breaker.Successes);
        Assert.Equal(0, breaker.Failures);
    }

    [Fact]
    public async Task Empty_Staged_Success_Reports_Failed_And_Preserves_Installed_Content()
    {
        var entry = Entry();
        Directory.CreateDirectory(entry.Task.DestinationDirectory);
        await File.WriteAllTextAsync(Path.Combine(entry.Task.DestinationDirectory, "old.bin"), "installed");
        var breaker = new Breaker();
        var runner = new Runner { Immediate = Run(SteamCmdOutcome.Success, "reported success"), PayloadBytes = 0 };
        await using var bus = new DownloadEventBus(1);
        var provider = new SteamCmdProvider(new Deployer(_root), runner, bus, breaker);

        Assert.False(await provider.ExecuteAsync(entry, CancellationToken.None));
        var snapshot = bus.GetLatest(entry.Task.Id)!;
        Assert.Equal(DownloadState.Failed, snapshot.State);
        Assert.Contains("未能安全发布", snapshot.Message!);
        Assert.Equal(0, breaker.Successes);
        Assert.Equal(1, breaker.Failures);
        Assert.Equal("installed", await File.ReadAllTextAsync(Path.Combine(entry.Task.DestinationDirectory, "old.bin")));
    }

    [Fact]
    public async Task Shared_Staging_Is_Serialized_Through_Publication_Across_Providers()
    {
        var first = Entry();
        var second = Entry(Path.Combine(_root, "other-library", "4000", "123"));
        var firstRunner = new Runner();
        var secondRunner = new Runner { Immediate = Run(SteamCmdOutcome.Success, "second") };
        await using var bus = new DownloadEventBus(1);
        var firstProvider = new SteamCmdProvider(new Deployer(_root), firstRunner, bus, new Breaker());
        var secondProvider = new SteamCmdProvider(new Deployer(_root), secondRunner, bus, new Breaker());
        var firstExecution = firstProvider.ExecuteAsync(first, CancellationToken.None);
        await firstRunner.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var secondExecution = secondProvider.ExecuteAsync(second, CancellationToken.None);
        Assert.False(secondRunner.Started.Task.IsCompleted);

        firstRunner.Pending.SetResult(Run(SteamCmdOutcome.Success, "first"));
        Assert.True(await firstExecution.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.True(await secondExecution.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(100, new FileInfo(Path.Combine(first.Task.DestinationDirectory, "content.bin")).Length);
        Assert.Equal(100, new FileInfo(Path.Combine(second.Task.DestinationDirectory, "content.bin")).Length);
    }

    [Fact]
    public async Task Destination_Lock_Normalizes_Trailing_Separator_Across_Different_Staging_Roots()
    {
        var first = Entry();
        var second = Entry(first.Task.DestinationDirectory + Path.DirectorySeparatorChar);
        var firstRunner = new Runner();
        var secondRunner = new Runner { Immediate = Run(SteamCmdOutcome.Success, "second") };
        await using var bus = new DownloadEventBus(1);
        var firstProvider = new SteamCmdProvider(new Deployer(_root), firstRunner, bus, new Breaker());
        var secondProvider = new SteamCmdProvider(new Deployer(Path.Combine(_root, "other-engine")), secondRunner, bus, new Breaker());
        var firstExecution = firstProvider.ExecuteAsync(first, CancellationToken.None);
        await firstRunner.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var secondExecution = secondProvider.ExecuteAsync(second, CancellationToken.None);
        Assert.False(secondRunner.Started.Task.IsCompleted);

        firstRunner.Pending.SetResult(Run(SteamCmdOutcome.Success, "first"));
        Assert.True(await firstExecution.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.True(await secondExecution.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(DownloadState.Completed, bus.GetLatest(second.Task.Id)!.State);
    }

    [Fact]
    public async Task Error_Result_Does_Not_Record_Success_Before_Recording_Failure()
    {
        await using var bus = new DownloadEventBus(1);
        var breaker = new Breaker();
        var provider = new SteamCmdProvider(new Deployer(_root), new Runner
        { Immediate = Result<SteamCmdRunResult, SteamError>.Fail(SteamError.Network) }, bus, breaker);
        var entry = Entry();
        Assert.False(await provider.ExecuteAsync(entry, CancellationToken.None));
        Assert.Equal(0, breaker.Successes);
        Assert.Equal(1, breaker.Failures);
        Assert.Equal(DownloadState.Failed, bus.GetLatest(entry.Task.Id)!.State);
    }

    private static Result<SteamCmdRunResult, SteamError> Run(SteamCmdOutcome outcome, string message)
        => Result<SteamCmdRunResult, SteamError>.Ok(new SteamCmdRunResult(outcome, "C:\\fixture", 100, 100, message, 1));
    private DownloadTaskEntry Entry(string? destination = null)
    {
        var item = new WorkshopItem(new PublishedFileId(123), new AppId(4000), "Item");
        var task = new DownloadTask(new DownloadTaskId(Guid.NewGuid()), item, item.AppId!, destination ?? Path.Combine(_root, "installed", "4000", "123"))
        { Provider = DownloadProvider.SteamCmd };
        var entry = new DownloadTaskEntry(task);
        entry.TransitionTo(DownloadState.Queued);
        entry.TransitionTo(DownloadState.Preparing);
        entry.TransitionTo(DownloadState.Downloading);
        return entry;
    }
    private sealed class Deployer(string root) : ISteamCmdDeployer
    {
        public SteamCmdDeployment? Current { get; } = new(Path.Combine(root, "engine", "steamcmd.exe"), "v", "sha", 1, DateTimeOffset.UtcNow);
        public Task<Result<SteamCmdDeployment, SteamError>> EnsureAsync(CancellationToken ct = default)
            => Task.FromResult(Result<SteamCmdDeployment, SteamError>.Ok(Current!));
    }
    private sealed class Runner : ISteamCmdRunner
    {
        public Result<SteamCmdRunResult, SteamError>? Immediate;
        public int PayloadBytes = 100;
        public IProgress<SteamCmdProgress>? Progress;
        public CancellationToken Token;
        public TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<Result<SteamCmdRunResult, SteamError>> Pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<Result<SteamCmdRunResult, SteamError>> DownloadAsync(SteamCmdRunRequest request,
            IProgress<SteamCmdProgress>? progress = null, CancellationToken ct = default, ISteamCmdLineObserver? observer = null)
        {
            Progress = progress;
            Token = ct;
            Started.TrySetResult();
            var result = Immediate ?? await Pending.Task.ConfigureAwait(false);
            if (result.IsOk && result.Value!.Outcome == SteamCmdOutcome.Success && !ct.IsCancellationRequested)
            {
                var staged = Path.Combine(request.InstallDir, "steamapps", "workshop", "content",
                    request.App.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    request.ItemId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
                Directory.CreateDirectory(staged);
                await File.WriteAllBytesAsync(Path.Combine(staged, "content.bin"), Enumerable.Repeat((byte)7, PayloadBytes).ToArray(), ct);
                return Result<SteamCmdRunResult, SteamError>.Ok(result.Value with { ProductPath = staged });
            }
            return result;
        }
    }
    private sealed class Breaker : ICircuitBreaker
    {
        public int Successes;
        public int Failures;
        public bool IsOpen(string bucket) => false;
        public void RecordSuccess(string bucket) => Successes++;
        public void RecordFailure(string bucket) => Failures++;
    }
}
