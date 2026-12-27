using System.Collections.Concurrent;
using Swdm2.Core.Domain;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Queue;

namespace Swdm2.Downloads.Providers;

/// <summary>One cancellable provider lifetime per task, including preparation and retry delays.</summary>
internal sealed class ProviderRunRegistry(IDownloadEventBus bus, IDownloadQueue? queue)
{
    private readonly ConcurrentDictionary<DownloadTaskId, Run> _runs = new();

    public Run? Begin(DownloadTaskEntry entry, CancellationToken ct)
    {
        var run = new Run(entry, CancellationTokenSource.CreateLinkedTokenSource(ct));
        if (_runs.TryAdd(entry.Task.Id, run)) return run;
        run.Source.Dispose();
        return null;
    }

    public void End(Run run)
    {
        lock (run.Gate)
        {
            run.Finished = true;
            ((ICollection<KeyValuePair<DownloadTaskId, Run>>)_runs).Remove(new(run.Entry.Task.Id, run));
            run.Source.Dispose();
        }
    }

    public Task StopAsync(DownloadTaskId id, DownloadState target)
    {
        if (_runs.TryGetValue(id, out var run))
        {
            lock (run.Gate)
            {
                var entry = run.Entry;
                if (!entry.TryTransitionTo(entry.State, target)) return Task.CompletedTask;
                var publication = PublishStop(entry, target);
                if (!run.Finished) run.Source.Cancel();
                return publication;
            }
        }
        var queued = queue?.GetEntry(id);
        if (queued is null) return Task.CompletedTask;
        lock (queued.SyncRoot)
        {
            if (!queued.TryTransitionTo(queued.State, target)) return Task.CompletedTask;
            return PublishStop(queued, target);
        }
    }

    private Task PublishStop(DownloadTaskEntry entry, DownloadState state)
        => bus.ReportProgressAsync(entry.Task.Id, bus.GetLatest(entry.Task.Id)?.BytesReceived ?? 0,
            bus.GetLatest(entry.Task.Id)?.TotalBytes ?? entry.Task.TotalBytes, state, message: state == DownloadState.Paused ? "已暂停" : "已取消");

    internal sealed class Run(DownloadTaskEntry entry, CancellationTokenSource source)
    {
        public object Gate => Entry.SyncRoot;
        public DownloadTaskEntry Entry { get; } = entry;
        public CancellationTokenSource Source { get; } = source;
        public CancellationToken Token { get; } = source.Token;
        public bool Finished;
        public bool IsStopped => Token.IsCancellationRequested || Entry.State is DownloadState.Paused or DownloadState.Cancelled;
    }
}
