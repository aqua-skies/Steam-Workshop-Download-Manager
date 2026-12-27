using System.IO;
using Swdm2.App.Library;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Core.Paths;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Providers;
using Swdm2.Downloads.Queue;
using Swdm2.Steam.Workshop;

namespace Swdm2.UiTests.Tests.Library;

public sealed class QueueVisibilityTests
{
    [WpfFact]
    public async Task Registration_Catches_Up_Fast_Completion_And_Is_Idempotent()
    {
        await using var bus = new Bus();
        await using var queue = new Queue();
        await using var scheduler = new DownloadScheduler(queue, (_, _) => Task.FromResult(true));
        using var downloads = new DownloadsPageViewModel(bus);
        var task = NewTask(1);
        await bus.ReportProgressAsync(task.Id, 100, 100, DownloadState.Completed, message: "finished early");
        var row = new DownloadTaskRowViewModel(task, new Provider(), scheduler);

        downloads.RegisterRow(row);
        downloads.RegisterRow(new DownloadTaskRowViewModel(task, new Provider(), scheduler));

        Assert.Same(row, Assert.Single(downloads.Rows));
        Assert.Single(downloads.FilteredRows);
        Assert.StartsWith("完成", row.StateText);
        Assert.Contains("finished early", row.StateText);
        Assert.False(row.CanCancel);
    }

    [WpfFact]
    public async Task Coordinator_Registers_Before_Enqueue_And_Reports_Enqueue_Failure()
    {
        await using var bus = new Bus();
        await using var queue = new Queue();
        await using var scheduler = new DownloadScheduler(queue, (_, _) => Task.FromResult(true));
        using var downloads = new DownloadsPageViewModel(bus);
        var task = NewTask(2);
        queue.OnEnqueue = actual =>
        {
            Assert.Equal(actual.Id, Assert.Single(downloads.Rows).Id);
            throw new InvalidOperationException("queue unavailable");
        };
        var coordinator = new DownloadEnqueueCoordinator(downloads, queue, new Provider(), scheduler, bus);

        await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.EnqueueAsync(task));

        Assert.StartsWith("失败", Assert.Single(downloads.Rows).StateText);
        Assert.Equal(DownloadState.Failed, bus.GetLatest(task.Id)!.State);
    }

    [WpfFact]
    public async Task Library_Batch_Uses_Visible_Enqueue_And_Navigates_Once()
    {
        await using var bus = new Bus();
        await using var queue = new Queue();
        await using var scheduler = new DownloadScheduler(queue, (_, _) => Task.FromResult(true));
        using var downloads = new DownloadsPageViewModel(bus);
        var coordinator = new DownloadEnqueueCoordinator(downloads, queue, new Provider(), scheduler, bus);
        var navigations = 0;
        var vm = NewLibrary(coordinator.EnqueueAsync, () => navigations++);
        vm.UpdateCandidates.Add(Candidate(1));
        vm.UpdateCandidates.Add(Candidate(2));

        await vm.EnqueueAllUpdatesAsync();

        Assert.Equal(2, downloads.Rows.Count);
        Assert.Equal(2, queue.Enqueued.Count);
        Assert.Equal(1, navigations);
        Assert.Empty(vm.UpdateCandidates);
        Assert.Equal(0, vm.UpdateCount);
    }

    [WpfFact]
    public async Task Library_Partial_Enqueue_Failure_Preserves_Remaining_Candidates()
    {
        var calls = 0;
        var navigations = 0;
        var vm = NewLibrary(_ => ++calls == 2
            ? Task.FromException(new InvalidOperationException("queue unavailable"))
            : Task.CompletedTask, () => navigations++);
        vm.UpdateCandidates.Add(Candidate(1));
        vm.UpdateCandidates.Add(Candidate(2));
        vm.UpdateCandidates.Add(Candidate(3));

        await vm.EnqueueAllUpdatesAsync();

        Assert.Equal(2, calls);
        Assert.Equal(new ulong[] { 2, 3 }, vm.UpdateCandidates.Select(c => c.ItemId.Value));
        Assert.Equal(2, vm.UpdateCount);
        Assert.Contains("已加入 1", vm.UpdateHint);
        Assert.Contains("queue unavailable", vm.UpdateHint);
        Assert.Equal(1, navigations);
        Assert.True(vm.EnqueueAllUpdatesCommand.CanExecute(null));
    }

    private static LibraryPageViewModel NewLibrary(Func<DownloadTask, Task> enqueue, Action navigate)
        => new(new Scanner(), new PathService(PathMode.Portable, AppContext.BaseDirectory),
            enqueueDownload: enqueue, onUpdatesEnqueued: navigate, confirmUpdates: _ => Task.FromResult(true));

    private static DownloadTask NewTask(ulong id)
    {
        var item = new WorkshopItem(new PublishedFileId(id), new AppId(4000), "Mod " + id);
        return new DownloadTask(DownloadTaskId.New(), item, item.AppId!, Path.Combine(AppContext.BaseDirectory, "library", id.ToString()));
    }

    private static ModUpdateCandidate Candidate(ulong id)
    {
        var task = NewTask(id);
        return new ModUpdateCandidate(task.Item.Id, task.Item, DateTime.UtcNow, null);
    }

    private sealed class Scanner : ILibraryScanner
    {
        public Task<IReadOnlyList<ModLibraryEntry>> ScanAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ModLibraryEntry>>(Array.Empty<ModLibraryEntry>());
    }

    private sealed class Provider : IDownloadProvider
    {
        public Task<bool> ExecuteAsync(DownloadTaskEntry entry, CancellationToken ct) => Task.FromResult(true);
        public Task PauseAsync(DownloadTaskId taskId) => Task.CompletedTask;
        public Task CancelAsync(DownloadTaskId taskId) => Task.CompletedTask;
    }

    private sealed class Queue : IDownloadQueue
    {
        public Action<DownloadTask>? OnEnqueue;
        public List<DownloadTask> Enqueued { get; } = new();
        public int PendingCount => Enqueued.Count;
        public ValueTask<DownloadTaskEntry> EnqueueAsync(DownloadTask task, CancellationToken ct = default)
        {
            OnEnqueue?.Invoke(task);
            Enqueued.Add(task);
            return ValueTask.FromResult(new DownloadTaskEntry(task));
        }
        public ValueTask RequeueAsync(DownloadTaskEntry entry, CancellationToken ct = default) => ValueTask.CompletedTask;
        public bool TryDequeue(out DownloadTaskEntry? entry) { entry = null; return false; }
        public DownloadTaskEntry? GetEntry(DownloadTaskId id) => null;
        public IAsyncEnumerable<DownloadTaskEntry> ReadAllAsync(CancellationToken ct = default) => Empty();
        private static async IAsyncEnumerable<DownloadTaskEntry> Empty()
        {
            await Task.CompletedTask;
            yield break;
        }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class Bus : IDownloadEventBus
    {
        private readonly Dictionary<DownloadTaskId, ProgressSnapshot> _latest = new();
        private readonly List<Func<ProgressSnapshot, Task>> _handlers = new();
        public async Task ReportProgressAsync(DownloadTaskId taskId, ulong bytesReceived, ulong? totalBytes,
            DownloadState? state = null, IReadOnlyList<int>? segments = null, string? message = null, CancellationToken ct = default, bool bytesReceivedKnown = true)
        {
            var snapshot = new ProgressSnapshot(taskId, state, bytesReceived, totalBytes, 0, null, segments, message)
                { BytesReceivedKnown = bytesReceivedKnown };
            _latest[taskId] = snapshot;
            foreach (var handler in _handlers.ToArray()) await handler(snapshot);
        }
        public ProgressSnapshot? GetLatest(DownloadTaskId taskId) => _latest.GetValueOrDefault(taskId);
        public IDisposable Subscribe(Func<ProgressSnapshot, Task> handler)
        {
            _handlers.Add(handler);
            return new Subscription(() => _handlers.Remove(handler));
        }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        private sealed class Subscription(Action unsubscribe) : IDisposable
        {
            public void Dispose() => unsubscribe();
        }
    }
}

