using System.Threading.Channels;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Providers;
using Swdm2.Downloads.Queue;
using Swdm2.Steam.Cdn;
using Swdm2.Steam.Resilience;
using Swdm2.Steam.SteamCmd;
using Xunit;

namespace Swdm2.Downloads.Tests.Queue;

/// <summary>Real queue/scheduler/provider/bus lifetimes; only external deployment/process/network boundaries are controlled.</summary>
public sealed class DownloadLifecycleRegressionTests : IDisposable
{
    private static readonly string TestParent = Path.GetFullPath(Environment.GetEnvironmentVariable("SWDM2_ASCII_TEST_ROOT")
        ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
    private readonly string _root = Path.Combine(TestParent, "swdm2-tests", "lifecycle-" + Guid.NewGuid().ToString("N"));
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private DownloadTask TaskFor(ulong id = 123, DownloadProvider provider = DownloadProvider.SteamCmd)
    {
        var item = new WorkshopItem(new PublishedFileId(id), new AppId(4000), "Lifecycle") { FileSize = 100 };
        return new DownloadTask(new DownloadTaskId(Guid.NewGuid()), item, item.AppId!, Path.Combine(_root, "library", id.ToString()))
        { Provider = provider, TotalBytes = 100 };
    }

    [Fact]
    public async Task SteamCmd_Pause_Updates_Real_Entry_And_Resume_Drains_Old_Run_Then_Executes_Exactly_Once()
    {
        await using var queue = new DownloadQueue();
        await using var bus = new DownloadEventBus(1);
        var runner = new ControlledRunner();
        var provider = new SteamCmdProvider(new Deployer(_root), runner, bus, new Breaker(), queue: queue);
        await using var scheduler = new DownloadScheduler(queue, provider.ExecuteAsync, 1, bus);
        var entry = await queue.EnqueueAsync(TaskFor());
        var first = await runner.NextAsync();
        Assert.Equal(DownloadState.Downloading, entry.State);
        Assert.Equal(DownloadState.Downloading, bus.GetLatest(entry.Task.Id)!.State); // before any byte report
        first.Progress!.Report(new SteamCmdProgress(20, 20, "received"));
        await provider.PauseAsync(entry.Task.Id);
        var paused = bus.GetLatest(entry.Task.Id)!;
        Assert.Equal(DownloadState.Paused, queue.GetEntry(entry.Task.Id)!.State);
        Assert.Equal(DownloadState.Paused, paused.State);
        Assert.Equal(20UL, paused.BytesReceived);
        Assert.Equal(100UL, paused.TotalBytes);
        Assert.Equal(0, paused.SpeedBytesPerSec);
        Assert.Null(paused.Eta);
        Assert.True(first.Token.IsCancellationRequested);

        var resume = scheduler.ResumeAsync(entry.Task.Id).AsTask();
        var duplicateResume = scheduler.ResumeAsync(entry.Task.Id).AsTask();
        Assert.False(resume.IsCompleted); // old native invocation still owns its slot
        Assert.Equal(1, runner.Calls);
        first.Progress.Report(new SteamCmdProgress(99, 99, "late progress"));
        Assert.Same(paused, bus.GetLatest(entry.Task.Id));
        first.Complete(SteamCmdOutcome.Success); // noncooperative late success must not publish files or complete the new run
        var resumed = await System.Threading.Tasks.Task.WhenAll(resume, duplicateResume).WaitAsync(Timeout);
        Assert.Single(resumed.Where(value => value));
        var second = await runner.NextAsync();
        Assert.Equal(2, runner.Calls);
        Assert.Equal(1, runner.Peak);
        Assert.False(second.Token.IsCancellationRequested);
        Assert.Equal(DownloadState.Downloading, entry.State);
        Assert.Equal(DownloadState.Downloading, bus.GetLatest(entry.Task.Id)!.State);
        Assert.False(Directory.Exists(entry.Task.DestinationDirectory));
        first.Progress.Report(new SteamCmdProgress(100, 100, "old callback after new registration"));
        Assert.Equal(DownloadState.Downloading, bus.GetLatest(entry.Task.Id)!.State);
        second.Complete(SteamCmdOutcome.Success);
        await UntilAsync(() => entry.State == DownloadState.Completed && scheduler.ActiveCount == 0);
        Assert.Equal(DownloadState.Completed, bus.GetLatest(entry.Task.Id)!.State);
        Assert.Equal(new byte[] { 7, 8, 9 }, await File.ReadAllBytesAsync(Path.Combine(entry.Task.DestinationDirectory, "payload.bin")));
    }

    [Fact]
    public async Task Old_Run_Finally_And_Late_Callback_Cannot_Remove_The_New_Runs_Cancellation_Handle()
    {
        await using var queue = new DownloadQueue();
        await using var bus = new DownloadEventBus(1);
        var runner = new ControlledRunner();
        var provider = new SteamCmdProvider(new Deployer(_root), runner, bus, new Breaker(), queue: queue);
        await using var scheduler = new DownloadScheduler(queue, provider.ExecuteAsync, 1, bus);
        var entry = await queue.EnqueueAsync(TaskFor());
        var first = await runner.NextAsync();
        await provider.PauseAsync(entry.Task.Id);
        var resuming = scheduler.ResumeAsync(entry.Task.Id).AsTask();
        first.Complete(SteamCmdOutcome.Cancelled);
        Assert.True(await resuming.WaitAsync(Timeout));
        var second = await runner.NextAsync();
        first.Progress!.Report(new SteamCmdProgress(99, 99, "old callback"));
        await provider.CancelAsync(entry.Task.Id);
        Assert.True(second.Token.IsCancellationRequested);
        Assert.Equal(DownloadState.Cancelled, entry.State);
        var stopped = bus.GetLatest(entry.Task.Id);
        second.Complete(SteamCmdOutcome.Success);
        await UntilAsync(() => scheduler.ActiveCount == 0);
        Assert.Equal(DownloadState.Cancelled, entry.State);
        Assert.Same(stopped, bus.GetLatest(entry.Task.Id));
        Assert.False(Directory.Exists(entry.Task.DestinationDirectory));
        Assert.Equal(2, runner.Calls);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Stop_During_Deployment_Cancels_Deployment_And_Rejects_Its_Late_Result(bool cancel, bool lateFailure)
    {
        await using var queue = new DownloadQueue();
        await using var bus = new DownloadEventBus(1);
        var deployer = new ControlledDeployer(_root);
        var runner = new ControlledRunner();
        var breaker = new Breaker();
        var provider = new SteamCmdProvider(deployer, runner, bus, breaker, queue: queue);
        await using var scheduler = new DownloadScheduler(queue, provider.ExecuteAsync, 1, bus);
        var entry = await queue.EnqueueAsync(TaskFor());
        await deployer.Started.Task.WaitAsync(Timeout);
        if (cancel) await provider.CancelAsync(entry.Task.Id);
        else await provider.PauseAsync(entry.Task.Id);
        var expected = cancel ? DownloadState.Cancelled : DownloadState.Paused;
        Assert.Equal(expected, entry.State);
        Assert.True(deployer.Token.IsCancellationRequested);
        var stopped = bus.GetLatest(entry.Task.Id);
        if (lateFailure) deployer.Pending.SetException(new IOException("late deployment error"));
        else deployer.Pending.SetResult(Result<SteamCmdDeployment, SteamError>.Ok(deployer.Current!));
        await UntilAsync(() => scheduler.ActiveCount == 0);
        Assert.Equal(expected, entry.State);
        Assert.Same(stopped, bus.GetLatest(entry.Task.Id));
        Assert.Equal(0, runner.Calls);
        Assert.Equal(0, breaker.Failures);
    }

    [Fact]
    public async Task Preparing_Pause_Before_Provider_Registration_Is_Real_And_Resumable()
    {
        await using var queue = new DownloadQueue();
        await using var bus = new DownloadEventBus(1);
        var runner = new ControlledRunner();
        var provider = new SteamCmdProvider(new Deployer(_root), runner, bus, new Breaker(), queue: queue);
        using var subscription = bus.Subscribe(snapshot => snapshot.State == DownloadState.Preparing
            ? provider.PauseAsync(snapshot.TaskId) : System.Threading.Tasks.Task.CompletedTask);
        await using var scheduler = new DownloadScheduler(queue, provider.ExecuteAsync, 1, bus);
        var entry = await queue.EnqueueAsync(TaskFor());
        await UntilAsync(() => entry.State == DownloadState.Paused && scheduler.ActiveCount == 0);
        Assert.Equal(DownloadState.Paused, bus.GetLatest(entry.Task.Id)!.State);
        Assert.Equal(0, runner.Calls);
        Assert.True(await scheduler.ResumeAsync(entry.Task.Id));
        var running = await runner.NextAsync();
        running.Complete(SteamCmdOutcome.Success);
        await UntilAsync(() => entry.State == DownloadState.Completed);
        Assert.Equal(1, runner.Calls);
    }

    [Fact]
    public async Task Router_Cancel_Queued_Uses_Real_Queue_And_Does_Not_Cancel_The_Running_Task()
    {
        await using var queue = new DownloadQueue();
        await using var bus = new DownloadEventBus(1);
        var runner = new ControlledRunner();
        var primary = new SteamCmdProvider(new Deployer(_root), runner, bus, new Breaker(), queue: queue);
        var fallback = new CountingProvider();
        var router = new DownloadProviderRouter(primary, fallback, bus, DownloadRetryPolicy.NoRetry, queue);
        await using var scheduler = new DownloadScheduler(queue, router.ExecuteAsync, 1, bus);
        var running = await queue.EnqueueAsync(TaskFor());
        var first = await runner.NextAsync();
        var queued = await queue.EnqueueAsync(TaskFor(456));
        await router.CancelAsync(queued.Task.Id);
        Assert.Equal(DownloadState.Cancelled, queued.State);
        Assert.Equal(DownloadState.Cancelled, bus.GetLatest(queued.Task.Id)!.State);
        Assert.False(scheduler.CancelQueued(running.Task.Id));
        Assert.False(first.Token.IsCancellationRequested);
        first.Complete(SteamCmdOutcome.Success);
        await UntilAsync(() => running.State == DownloadState.Completed && scheduler.ActiveCount == 0);
        Assert.Equal(1, runner.Calls);
        Assert.Equal(0, fallback.Calls);
        Assert.False(Directory.Exists(queued.Task.DestinationDirectory));
    }

    [Fact]
    public async Task Router_Pause_Cancels_Retry_Backoff_And_Resume_Starts_A_Fresh_Execution()
    {
        await using var queue = new DownloadQueue();
        await using var bus = new DownloadEventBus(1);
        var primary = new CountingProvider(SteamError.Network);
        var fallback = new CountingProvider();
        var router = new DownloadProviderRouter(primary, fallback, bus,
            new DownloadRetryPolicy { MaxAttempts = 3, BackoffInitialMs = 60000, BackoffMaxMs = 60000 }, queue);
        await using var scheduler = new DownloadScheduler(queue, router.ExecuteAsync, 1, bus);
        var entry = await queue.EnqueueAsync(TaskFor(provider: DownloadProvider.SteamKitCdn));
        await UntilAsync(() => router.RetryStatusFor(entry.Task.Id) is not null);
        await router.PauseAsync(entry.Task.Id);
        await UntilAsync(() => scheduler.ActiveCount == 0);
        Assert.Equal(DownloadState.Paused, entry.State);
        Assert.Equal(1, primary.Calls);
        Assert.Equal(0, fallback.Calls);
        primary.Error = null;
        Assert.True(await scheduler.ResumeAsync(entry.Task.Id));
        await UntilAsync(() => entry.State == DownloadState.Completed);
        Assert.Equal(2, primary.Calls);
        Assert.Equal(0, fallback.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SteamKit_Stop_Cancels_Real_Login_Lifetime_And_Prevents_Late_Auth_Fallback(bool cancel)
    {
        await using var queue = new DownloadQueue();
        await using var bus = new DownloadEventBus(1);
        var session = new ControlledSession();
        var primary = new SteamKitCdnProvider(session, new NeverCdn(), bus, queue: queue);
        var fallback = new CountingProvider();
        var router = new DownloadProviderRouter(primary, fallback, bus, DownloadRetryPolicy.NoRetry, queue);
        await using var scheduler = new DownloadScheduler(queue, router.ExecuteAsync, 1, bus);
        var entry = await queue.EnqueueAsync(TaskFor(provider: DownloadProvider.SteamKitCdn));
        await session.Started.Task.WaitAsync(Timeout);
        // Exercise SteamKit's own public stop, which used to be an empty Task.
        if (cancel) await primary.CancelAsync(entry.Task.Id);
        else await primary.PauseAsync(entry.Task.Id);
        Assert.True(session.Token.IsCancellationRequested);
        var stopped = bus.GetLatest(entry.Task.Id);
        session.Pending.SetResult(Result<SteamSession, SteamError>.Fail(SteamError.AuthRequired));
        await UntilAsync(() => scheduler.ActiveCount == 0);
        Assert.Equal(cancel ? DownloadState.Cancelled : DownloadState.Paused, entry.State);
        Assert.Same(stopped, bus.GetLatest(entry.Task.Id));
        Assert.Equal(0, fallback.Calls);
        Assert.Null(primary.LastError);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SteamKit_Stop_During_Process_Slot_Wait_Prevents_Login_After_Noncooperative_Hook_Returns(bool cancel)
    {
        await using var queue = new DownloadQueue();
        await using var bus = new DownloadEventBus(1);
        var session = new ControlledSession();
        var slotEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSlot = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken slotToken = default;
        var provider = new SteamKitCdnProvider(session, new NeverCdn(), bus, queue: queue)
        {
            ProcessSlotAcquirer = (_, token) =>
            {
                slotToken = token;
                slotEntered.TrySetResult();
                return releaseSlot.Task; // deliberately ignores cancellation until released
            },
        };
        await using var scheduler = new DownloadScheduler(queue, provider.ExecuteAsync, 1, bus);
        var entry = await queue.EnqueueAsync(TaskFor(provider: DownloadProvider.SteamKitCdn));
        await slotEntered.Task.WaitAsync(Timeout);
        if (cancel) await provider.CancelAsync(entry.Task.Id);
        else await provider.PauseAsync(entry.Task.Id);
        Assert.True(slotToken.IsCancellationRequested);
        var stopped = bus.GetLatest(entry.Task.Id);
        releaseSlot.SetResult();
        await UntilAsync(() => scheduler.ActiveCount == 0);
        Assert.False(session.Started.Task.IsCompleted);
        Assert.Equal(cancel ? DownloadState.Cancelled : DownloadState.Paused, entry.State);
        Assert.Same(stopped, bus.GetLatest(entry.Task.Id));
        Assert.Null(provider.LastError);
    }

    [Fact]
    public void Stopped_Progress_Resets_Speed_And_Resume_Does_Not_Reinclude_Pause_Time()
    {
        var tracker = new ProgressTracker(new DownloadTaskId(Guid.NewGuid()));
        var start = DateTime.UtcNow;
        tracker.Sample(0, 100, DownloadState.Downloading, sampleUtc: start);
        Assert.True(tracker.Sample(20, 100, DownloadState.Downloading, sampleUtc: start.AddSeconds(1)).SpeedBytesPerSec > 0);
        var stopped = tracker.Sample(20, 100, DownloadState.Paused, sampleUtc: start.AddSeconds(2));
        Assert.Equal(20UL, stopped.BytesReceived);
        Assert.Equal(0, stopped.SpeedBytesPerSec);
        Assert.Null(stopped.Eta);
        var resumed = tracker.Sample(20, 100, DownloadState.Downloading, sampleUtc: start.AddSeconds(100));
        Assert.Equal(0, resumed.SpeedBytesPerSec);
        Assert.Equal(10, tracker.Sample(30, 100, DownloadState.Downloading, sampleUtc: start.AddSeconds(101)).SpeedBytesPerSec);
    }

    private static async System.Threading.Tasks.Task UntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        while (!condition()) await System.Threading.Tasks.Task.Delay(10, timeout.Token);
    }

    public void Dispose()
    {
        var full = Path.GetFullPath(_root);
        if (!string.Equals(Path.GetDirectoryName(full), Path.Combine(TestParent, "swdm2-tests"), StringComparison.OrdinalIgnoreCase)
            || !Path.GetFileName(full).StartsWith("lifecycle-", StringComparison.Ordinal))
            throw new InvalidOperationException("Unexpected cleanup path");
        if (Directory.Exists(full)) Directory.Delete(full, true);
    }

    private class Deployer(string root) : ISteamCmdDeployer
    {
        public SteamCmdDeployment? Current { get; } = new(Path.Combine(root, "engine", "steamcmd.exe"), "v", "hash", 1, DateTimeOffset.UtcNow);
        public virtual Task<Result<SteamCmdDeployment, SteamError>> EnsureAsync(CancellationToken ct = default)
            => System.Threading.Tasks.Task.FromResult(Result<SteamCmdDeployment, SteamError>.Ok(Current!));
    }

    private sealed class ControlledDeployer(string root) : Deployer(root)
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<Result<SteamCmdDeployment, SteamError>> Pending { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CancellationToken Token;
        public override Task<Result<SteamCmdDeployment, SteamError>> EnsureAsync(CancellationToken ct = default)
        { Token = ct; Started.TrySetResult(); return Pending.Task; }
    }

    private sealed class ControlledRunner : ISteamCmdRunner
    {
        private readonly Channel<Call> _started = Channel.CreateUnbounded<Call>();
        private int _active;
        public int Calls;
        public int Peak;
        public async Task<Call> NextAsync() => await _started.Reader.ReadAsync().AsTask().WaitAsync(Timeout);
        public async Task<Result<SteamCmdRunResult, SteamError>> DownloadAsync(SteamCmdRunRequest request,
            IProgress<SteamCmdProgress>? progress = null, CancellationToken ct = default, ISteamCmdLineObserver? observer = null)
        {
            Interlocked.Increment(ref Calls);
            var active = Interlocked.Increment(ref _active);
            Peak = Math.Max(Peak, active);
            var call = new Call(progress, ct);
            _started.Writer.TryWrite(call);
            try
            {
                var outcome = await call.Pending.Task.ConfigureAwait(false); // intentionally ignores cancellation to expose stale-result races
                var staged = Path.Combine(request.InstallDir, "steamapps", "workshop", "content", request.App.Value.ToString(), request.ItemId.Value.ToString());
                if (outcome == SteamCmdOutcome.Success && !ct.IsCancellationRequested)
                {
                    Directory.CreateDirectory(staged);
                    await File.WriteAllBytesAsync(Path.Combine(staged, "payload.bin"), new byte[] { 7, 8, 9 }, ct);
                }
                return Result<SteamCmdRunResult, SteamError>.Ok(new SteamCmdRunResult(outcome, staged, 3, 3, "controlled result", 1));
            }
            finally { Interlocked.Decrement(ref _active); }
        }
    }

    private sealed class Call(IProgress<SteamCmdProgress>? progress, CancellationToken token)
    {
        public IProgress<SteamCmdProgress>? Progress { get; } = progress;
        public CancellationToken Token { get; } = token;
        public TaskCompletionSource<SteamCmdOutcome> Pending { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void Complete(SteamCmdOutcome outcome) => Pending.TrySetResult(outcome);
    }

    private sealed class Breaker : ICircuitBreaker
    {
        public int Failures;
        public bool IsOpen(string bucket) => false;
        public void RecordSuccess(string bucket) { }
        public void RecordFailure(string bucket) => Interlocked.Increment(ref Failures);
    }

    private sealed class CountingProvider(SteamError? error = null) : IDownloadProvider, IReportLastError
    {
        public int Calls;
        public SteamError? Error = error;
        public Exception? LastError { get; private set; }
        public Task<bool> ExecuteAsync(DownloadTaskEntry entry, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            LastError = Error is { } reason ? new DownloadProviderException(reason, "controlled error") : null;
            return System.Threading.Tasks.Task.FromResult(Error is null);
        }
        public System.Threading.Tasks.Task PauseAsync(DownloadTaskId id) => System.Threading.Tasks.Task.CompletedTask;
        public System.Threading.Tasks.Task CancelAsync(DownloadTaskId id) => System.Threading.Tasks.Task.CompletedTask;
    }

    private sealed class ControlledSession : ISteamSessionManager
    {
        public SteamSession? Current => null;
        public CancellationToken Token;
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<Result<SteamSession, SteamError>> Pending { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<Result<SteamSession, SteamError>> LoginAsync(SteamSessionLogin login, CancellationToken ct = default)
        { Token = ct; Started.TrySetResult(); return Pending.Task; }
    }

    private sealed class NeverCdn : ISteamCdnClient
    {
        public Task<Result<ManifestHandle, SteamError>> ResolveUgcManifestAsync(AppId app, PublishedFileId id, CancellationToken ct = default)
            => throw new InvalidOperationException("Stopped login must never resolve a manifest");
        public Task<Result<ManifestHandle, SteamError>> ResolvePubFileManifestAsync(AppId app, UgcId id, CancellationToken ct = default)
            => throw new InvalidOperationException("Stopped login must never resolve a manifest");
        public IAsyncEnumerable<Result<ChunkResult, SteamError>> DownloadChunksAsync(ManifestHandle manifest, CancellationToken ct = default)
            => throw new InvalidOperationException("Stopped login must never download chunks");
    }
}
