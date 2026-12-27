using Swdm2.Core.Domain;
using Swdm2.Downloads.Events;

namespace Swdm2.Downloads.Queue;

/// <summary>Owns queue state and execution slots. A resumed task starts only after its previous execution has drained.</summary>
public sealed class DownloadScheduler : IAsyncDisposable
{
    public const int DefaultMaxConcurrent = 2;
    private readonly IDownloadQueue _queue;
    private readonly SemaphoreSlim _slots;
    private readonly Func<DownloadTaskEntry, CancellationToken, Task<bool>> _executor;
    private readonly IDownloadEventBus? _bus;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _loop;
    private readonly object _runGate = new();
    private readonly Dictionary<DownloadTaskId, TaskCompletionSource> _runs = new();
    private readonly HashSet<DownloadTaskId> _retrying = new();
    private readonly HashSet<DownloadTaskId> _resuming = new();
    private int _activeCount;
    public int MaxConcurrent { get; }
    public int ActiveCount => Volatile.Read(ref _activeCount);

    public DownloadScheduler(IDownloadQueue queue,
        Func<DownloadTaskEntry, CancellationToken, Task<bool>> executor,
        int maxConcurrent = DefaultMaxConcurrent, IDownloadEventBus? bus = null)
    {
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(executor);
        if (maxConcurrent < 1) throw new ArgumentOutOfRangeException(nameof(maxConcurrent));
        _queue = queue;
        _executor = executor;
        _bus = bus;
        MaxConcurrent = maxConcurrent;
        _slots = new SemaphoreSlim(maxConcurrent, maxConcurrent);
        _loop = Task.Run(() => RunAsync(_cts.Token));
    }

    public bool CancelQueued(DownloadTaskId id)
    {
        var entry = _queue.GetEntry(id);
        if (entry is null || !Transition(entry, DownloadState.Queued, DownloadState.Cancelled, "已取消")) return false;
        return true;
    }

    public async ValueTask<bool> RetryAsync(DownloadTaskId id, CancellationToken ct = default)
    {
        var entry = _queue.GetEntry(id);
        if (entry is null || entry.State != DownloadState.Failed) return false;
        await DrainPreviousAsync(id, ct).ConfigureAwait(false);
        lock (_runGate)
        {
            if (entry.State != DownloadState.Failed || _cts.IsCancellationRequested || !_retrying.Add(id)) return false;
        }
        try
        {
            await _queue.RequeueAsync(entry, ct).ConfigureAwait(false);
            return true;
        }
        finally { lock (_runGate) _retrying.Remove(id); }
    }

    public async ValueTask<bool> ResumeAsync(DownloadTaskId id, CancellationToken ct = default)
    {
        var entry = _queue.GetEntry(id);
        if (entry is null) return false;
        lock (_runGate)
        {
            if (entry.State != DownloadState.Paused || _cts.IsCancellationRequested || !_resuming.Add(id)) return false;
        }
        try
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _cts.Token);
            // Do not hold a slot while waiting: the previous execution owns that slot until its finally finishes.
            await DrainPreviousAsync(id, linked.Token).ConfigureAwait(false);
            await _slots.WaitAsync(linked.Token).ConfigureAwait(false);
            lock (_runGate)
            {
                if (_cts.IsCancellationRequested || _runs.ContainsKey(id)
                    || !Transition(entry, DownloadState.Paused, DownloadState.Downloading))
                {
                    _slots.Release();
                    return false;
                }
                StartEntry(entry);
            }
            return true;
        }
        finally { lock (_runGate) _resuming.Remove(id); }
    }

    private Task DrainPreviousAsync(DownloadTaskId id, CancellationToken ct)
    {
        lock (_runGate)
            return _runs.TryGetValue(id, out var run) ? run.Task.WaitAsync(ct) : Task.CompletedTask;
    }

    public async Task RunAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var entry in _queue.ReadAllAsync(ct).ConfigureAwait(false))
            {
                if (entry.State != DownloadState.Queued) continue;
                lock (entry.SyncRoot)
                    if (entry.State == DownloadState.Queued) _ = ReportAsync(entry, DownloadState.Queued);
                await _slots.WaitAsync(ct).ConfigureAwait(false);
                lock (_runGate)
                {
                    if (_cts.IsCancellationRequested || _runs.ContainsKey(entry.Task.Id)
                        || !Transition(entry, DownloadState.Queued, DownloadState.Preparing))
                    {
                        _slots.Release();
                        continue;
                    }
                    StartEntry(entry);
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    // Called with _runGate held; register before invoking an executor that may complete synchronously.
    private void StartEntry(DownloadTaskEntry entry)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _runs.Add(entry.Task.Id, completion);
        _ = RunEntryAsync(entry, completion, _cts.Token);
    }

    private async Task RunEntryAsync(DownloadTaskEntry entry, TaskCompletionSource completion, CancellationToken ct)
    {
        Interlocked.Increment(ref _activeCount);
        try
        {
            Transition(entry, DownloadState.Preparing, DownloadState.Downloading);
            if (entry.State != DownloadState.Downloading) return;
            try
            {
                var success = await _executor(entry, ct).ConfigureAwait(false);
                var state = success ? DownloadState.Completed : DownloadState.Failed;
                Transition(entry, DownloadState.Downloading, state);
            }
            catch (OperationCanceledException)
            {
                Transition(entry, DownloadState.Downloading, DownloadState.Cancelled);
            }
            catch (Exception ex)
            {
                Transition(entry, DownloadState.Downloading, DownloadState.Failed,
                    $"下载失败：{ex.GetType().Name}：{ex.Message}");
            }
        }
        finally
        {
            Interlocked.Decrement(ref _activeCount);
            _slots.Release();
            lock (_runGate)
            {
                if (_runs.TryGetValue(entry.Task.Id, out var run) && ReferenceEquals(run, completion))
                    _runs.Remove(entry.Task.Id);
                completion.TrySetResult();
            }
        }
    }

    private bool Transition(DownloadTaskEntry entry, DownloadState expected, DownloadState state, string? message = null)
    {
        lock (entry.SyncRoot)
        {
            if (!entry.TryTransitionTo(expected, state)) return false;
            _ = ReportAsync(entry, state, message);
            return true;
        }
    }

    private Task ReportAsync(DownloadTaskEntry entry, DownloadState state, string? message = null)
    {
        var latest = _bus?.GetLatest(entry.Task.Id);
        return _bus?.ReportProgressAsync(entry.Task.Id, latest?.BytesReceived ?? 0,
            latest?.TotalBytes ?? entry.Task.TotalBytes, state, message: message ?? (state == DownloadState.Failed ? latest?.Message : null),
            bytesReceivedKnown: latest?.BytesReceivedKnown ?? true) ?? Task.CompletedTask;
    }

    private async Task DrainAllAsync()
    {
        while (true)
        {
            Task[] runs;
            lock (_runGate)
            {
                if (_runs.Count == 0 && _resuming.Count == 0 && _retrying.Count == 0) return;
                runs = _runs.Values.Select(r => r.Task).ToArray();
            }
            if (runs.Length > 0) await Task.WhenAll(runs).ConfigureAwait(false);
            else await Task.Delay(10).ConfigureAwait(false);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        await _loop.ConfigureAwait(false);
        var drain = DrainAllAsync();
        try { await drain.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false); }
        catch (TimeoutException)
        {
            // A noncooperative executor must not freeze application shutdown or release a disposed semaphore.
            _ = drain.ContinueWith(_ => { _slots.Dispose(); _cts.Dispose(); }, TaskScheduler.Default);
            return;
        }
        _slots.Dispose();
        _cts.Dispose();
    }
}
