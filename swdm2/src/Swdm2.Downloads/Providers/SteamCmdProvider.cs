using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Swdm2.Core.Logging;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Queue;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Connectivity;
using Swdm2.Steam.Resilience;
using Swdm2.Steam.SteamCmd;

namespace Swdm2.Downloads.Providers;

/// <summary>
/// SteamCmd 下载 provider(D3.5 接入链）:
/// - 队列驱动：<see cref="ExecuteAsync"/> 签名对齐 D3.1 scheduler 执行器（装配=DownloadScheduler(queue, provider.ExecuteAsync))；
/// - 部署保障：D3.3 <see cref="ISteamCmdDeployer.EnsureAsync"/>（幂等；非 ASCII 路径环境约束门控在探针级）；
/// - 进程级下载：D3.4 <see cref="ISteamCmdRunner.DownloadAsync"/>（成功三元+Sweep+失败清空=原子性保证）；
/// - 进度桥接：runner 的 SteamCmdProgress(stdout 磁盘增长估算）→ <see cref="IDownloadEventBus"/> 总线（EMA/ETA/节流）；
///   分段数恒 null=诚实 N/A(steamcmd 单流下载，D3.5b UI 契约）；
/// - 暂停/取消：<see cref="PauseAsync"/>/<see cref="CancelAsync"/> 杀 linked CTS → runner 杀全树+清半成品；
/// - 熔断器接入（S4 同源机制）:bucket <see cref="CircuitBucket"/>;
///   Open 态直接失败不启进程（D2.3 Fast-Fail 语义）；
/// - ⚠️[参数待重标定] 进度估算偏差阈值 15%(arch-20 细化：内报警统计、超阈降级 N/A 诚实路径——
///   超阈=最终快照标注"偏差 X%"且 ETA 保持 null)。
/// </summary>
public sealed class SteamCmdProvider : IDownloadProvider
{
    /// <summary>熔断 bucket(S4 同源：downloads 走 Steam 域熔断机制）。</summary>
    public const string CircuitBucket = "steamcmd-download";

    /// <summary>⚠️[参数待重标定] EstimatedBytes vs BytesDone 偏差报警阈值（±15%;实测后收紧/放宽）。</summary>
    public const double DeviationThreshold = 0.15;

    private readonly ISteamCmdDeployer _deployer;
    private readonly ISteamCmdRunner _runner;
    private readonly IDownloadEventBus _bus;
    private readonly ICircuitBreaker _breaker;
    private readonly IConnectivityState? _connectivity;
    private readonly ConcurrentDictionary<DownloadTaskId, ActiveRun> _active = new();
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> StagingLocks = new(StringComparer.OrdinalIgnoreCase);
    private readonly string? _accountName;
    private readonly IDownloadQueue? _queue;
    private static readonly Regex LoginArguments = new(@"\+login\b[^\r\n]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly RegexRedactionPolicy Redaction = new();

    public SteamCmdProvider(ISteamCmdDeployer deployer, ISteamCmdRunner runner,
        IDownloadEventBus bus, ICircuitBreaker breaker, IConnectivityState? connectivity = null, string? accountName = null, IDownloadQueue? queue = null)
    {
        _deployer = deployer ?? throw new ArgumentNullException(nameof(deployer));
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        _breaker = breaker ?? throw new ArgumentNullException(nameof(breaker));
        _connectivity = connectivity;
        _queue = queue;
        _accountName = string.IsNullOrWhiteSpace(accountName) ? null : accountName.Trim();
    }

    public async Task<bool> ExecuteAsync(DownloadTaskEntry entry, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var task = entry.Task;
        var taskId = task.Id;

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var active = new ActiveRun(linked, entry);
        if (!_active.TryAdd(taskId, active)) return false;
        ct = linked.Token;
        SemaphoreSlim? destinationLock = null;
        SemaphoreSlim? stagingLock = null;
        var lockAcquired = false;
        var stagingLockAcquired = false;
        Task FailAsync(string message, bool countFailure = false, DownloadState state = DownloadState.Failed)
        {
            lock (active.Gate)
            {
                if (active.Finished || active.Token.IsCancellationRequested
                    || entry.State is DownloadState.Paused or DownloadState.Cancelled) return Task.CompletedTask;
                if (!entry.TryTransitionTo(entry.State, state)) return Task.CompletedTask;
                active.Finished = true;
                if (countFailure) _breaker.RecordFailure(CircuitBucket);
                return _bus.ReportProgressAsync(taskId, _bus.GetLatest(taskId)?.BytesReceived ?? 0,
                    _bus.GetLatest(taskId)?.TotalBytes ?? task.TotalBytes, state, message: message,
                    bytesReceivedKnown: _bus.GetLatest(taskId)?.BytesReceivedKnown ?? true);
            }
        }
        try
        {
            ct.ThrowIfCancellationRequested();
            if (entry.State is DownloadState.Paused or DownloadState.Cancelled) return false;

            // 0) 路由门（D4.4 已落地 DownloadProviderRouter 主/回退链；非 SteamCmd 任务的直达门）
            if (task.Provider != DownloadProvider.SteamCmd)
            {
                await FailAsync($"provider={task.Provider} 未接入（多 provider 路由 D4.4）").ConfigureAwait(false);
                return false;
            }

            // 1) 可达门（D2.2 IConnectivityState:全端 Unreachable→不启进程快失败；
            //    Blocked/Unknown 放行——内容层与元数据层限流独立，Steam CDN 不受社区页 403/429 影响）
            if (_connectivity is not null && IsNetworkDown(_connectivity.Current))
            {
                await FailAsync("网络不可达：全部探测端点 Unreachable").ConfigureAwait(false);
                return false;
            }

            // 2) 熔断门（S4 同源；Open→不启进程直接失败）
            if (_breaker.IsOpen(CircuitBucket))
            {
                await FailAsync("熔断器开态：跳过本次下载（连续失败冷却中）", countFailure: true).ConfigureAwait(false);
                return false;
            }

            // 2) 部署保障（D3.3 幂等）；D10.1/t70：逃逸 IO/ACL 异常显式失败
            Result<SteamCmdDeployment, SteamError> deployment;
            try
            {
                deployment = await _deployer.EnsureAsync(ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // 文件系统 ACL/IO 等（非业务 Result）=上报原因不静默卡死
                await FailAsync($"steamcmd 部署异常：{ex.GetType().Name}：{SafeMessage(ex.Message)}", countFailure: true).ConfigureAwait(false);
                return false;
            }
            if (!deployment.IsOk)
            {
                await FailAsync(deployment.Error == SteamError.InvalidConfiguration
                        ? "SteamCMD 路径不可用，请在设置中填写英文且可写目录下已安装的 steamcmd.exe，并重启后重试。"
                        : "steamcmd 部署不可用：" + deployment.Error,
                    countFailure: deployment.Error is not (SteamError.InvalidConfiguration or SteamError.Cancelled),
                    state: deployment.Error == SteamError.Cancelled ? DownloadState.Cancelled : DownloadState.Failed).ConfigureAwait(false);
                return false;
            }

            // 3) 非 ASCII 安装目录门控（实测 2026-10-02:steamcmd.exe 从中文路径启动 Fatal exit=-2)
            if (!IsAscii(task.DestinationDirectory))
            {
                await FailAsync("安装目录含非英文字符（steamcmd 不支持）：" + task.DestinationDirectory).ConfigureAwait(false);
                return false; // 环境约束而非下载失败——不计熔断
            }

            // 4) 组装请求（TotalHint 供 runner 估算；FileSize 缺失=0→总线 ETA 诚实 null)
            var totalHint = task.Item.FileSize ?? 0UL;
            var installRoot = Path.Combine(Path.GetDirectoryName(deployment.Value!.ExePath)!, ".swdm-staging",
                task.AppId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                task.Item.Id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var stagedItem = Path.Combine(installRoot, "steamapps", "workshop", "content",
                task.AppId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                task.Item.Id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var request = new SteamCmdRunRequest(
                ItemId: task.Item.Id,
                App: task.AppId,
                ExePath: deployment.Value!.ExePath,
                InstallDir: installRoot,
                TotalHintBytes: (long)totalHint,
                Validate: false,
                Username: _accountName);

            // D3.6 进程级信号量接入点（qa-20 补 WaitAsync 超时语义 t27;null=默认放行不阻断）
            if (ProcessSlotAcquirer is not null)
                await ProcessSlotAcquirer(task, ct).ConfigureAwait(false);

            var progress = new InlineProgress(p =>
            {
                lock (active.Gate)
                {
                    if (active.Finished || active.Token.IsCancellationRequested
                        || entry.State is DownloadState.Paused or DownloadState.Cancelled) return;
                    // Publish synchronously into the bus so queued Progress<T> callbacks cannot overwrite a terminal snapshot.
                    _ = _bus.ReportProgressAsync(taskId, (ulong)Math.Max(0, p.BytesEstimated),
                        totalHint > 0 ? totalHint : null, DownloadState.Downloading,
                        segments: null, message: SafeMessage(p.Message), bytesReceivedKnown: p.BytesReceivedKnown);
                }
            });

            // Every caller uses staging -> destination order. Hold both through publication:
            // the runner's process slot alone ends before its caller moves staged content.
            stagingLock = StagingLocks.GetOrAdd(LockKey(installRoot), _ => new SemaphoreSlim(1, 1));
            await stagingLock.WaitAsync(linked.Token).ConfigureAwait(false);
            stagingLockAcquired = true;
            destinationLock = ContentPublicationLocks.ForDestination(task.DestinationDirectory);
            await destinationLock.WaitAsync(linked.Token).ConfigureAwait(false);
            lockAcquired = true;
            linked.Token.ThrowIfCancellationRequested();
            var result = await _runner.DownloadAsync(request, progress, linked.Token).ConfigureAwait(false);
            Task publication;
            bool succeeded;
            lock (active.Gate)
            {
                // User intent wins over every late result, including a noncooperative runner returning Success.
                if (active.Finished
                    || entry.State is DownloadState.Paused or DownloadState.Cancelled) return false;
                active.Finished = true;
                var run = result.IsOk ? result.Value : null;
                succeeded = !active.Token.IsCancellationRequested && run?.Outcome == SteamCmdOutcome.Success;
                string? publicationFailure = null;
                if (succeeded)
                {
                    try
                    {
                        var installedBaseline = NativeWorkshopManifestReader.Read(installRoot, stagedItem, task.Item);
                        if (installedBaseline is not null) InstalledModBaseline.Write(stagedItem, installedBaseline);
                        else InstalledModBaseline.WriteObservation(stagedItem, task.Item);
                        SteamCmdContentPublisher.Publish(stagedItem, task.DestinationDirectory);
                    }
                    catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                    {
                        succeeded = false;
                        publicationFailure = $"下载内容未能安全发布到库：{SafeMessage(ex.Message)}";
                    }
                }
                if (succeeded)
                {
                    entry.TryTransitionTo(DownloadState.Downloading, DownloadState.Completed);
                    _breaker.RecordSuccess(CircuitBucket);
                    var deviation = run!.BytesDone > 0 && run.EstimatedBytes > 0
                        ? Math.Abs(run.EstimatedBytes - run.BytesDone) / (double)run.BytesDone : 0.0;
                    publication = _bus.ReportProgressAsync(taskId, (ulong)Math.Max(0, run.BytesDone),
                        totalHint > 0 ? totalHint : null, DownloadState.Completed, segments: null,
                        message: deviation > DeviationThreshold
                            ? $"⚠进度估算偏差 {deviation:P0}（超 ±{DeviationThreshold:P0} 阈值，ETA 降级 N/A）" : null);
                }
                else
                {
                    var cancelled = active.Token.IsCancellationRequested
                        || run?.Outcome == SteamCmdOutcome.Cancelled || result.Error == SteamError.Cancelled;
                    if (!cancelled) _breaker.RecordFailure(CircuitBucket);
                    // A runner may return a cancellation outcome without throwing. Preserve cancellation
                    // in the scheduler's entry as well as on the bus instead of letting false become Failed.
                    entry.TryTransitionTo(DownloadState.Downloading, cancelled ? DownloadState.Cancelled : DownloadState.Failed);
                    publication = _bus.ReportProgressAsync(taskId, _bus.GetLatest(taskId)?.BytesReceived ?? 0,
                        _bus.GetLatest(taskId)?.TotalBytes ?? task.TotalBytes,
                        cancelled ? DownloadState.Cancelled : Fail(entry),
                        message: publicationFailure ?? (run is not null
                            ? $"{(cancelled ? "下载已取消" : "下载失败")}（{run.Outcome}）：{SafeMessage(run.Message)}"
                            : $"{(cancelled ? "下载已取消" : "下载失败")}：{result.Error}"),
                        bytesReceivedKnown: _bus.GetLatest(taskId)?.BytesReceivedKnown ?? true);
                }
            }
            await publication.ConfigureAwait(false);
            return succeeded;
        }
        catch (OperationCanceledException)
        {
            Task publication = Task.CompletedTask;
            lock (active.Gate)
            {
                if (!active.Finished && entry.State is not (DownloadState.Paused or DownloadState.Cancelled))
                {
                    active.Finished = true;
                    entry.TryTransitionTo(DownloadState.Downloading, DownloadState.Cancelled);
                    publication = _bus.ReportProgressAsync(taskId, _bus.GetLatest(taskId)?.BytesReceived ?? 0,
                        _bus.GetLatest(taskId)?.TotalBytes ?? task.TotalBytes, DownloadState.Cancelled, message: "下载已取消",
                        bytesReceivedKnown: _bus.GetLatest(taskId)?.BytesReceivedKnown ?? true);
                }
            }
            await publication.ConfigureAwait(false);
            return false;
        }
        catch (Exception ex)
        {
            Task publication = Task.CompletedTask;
            lock (active.Gate)
            {
                if (!active.Finished && entry.State is not (DownloadState.Paused or DownloadState.Cancelled))
                {
                    active.Finished = true;
                    _breaker.RecordFailure(CircuitBucket);
                    publication = _bus.ReportProgressAsync(taskId, _bus.GetLatest(taskId)?.BytesReceived ?? 0,
                        _bus.GetLatest(taskId)?.TotalBytes ?? task.TotalBytes, Fail(entry),
                        message: $"SteamCMD 下载失败：{ex.GetType().Name}：{SafeMessage(ex.Message)}",
                        bytesReceivedKnown: _bus.GetLatest(taskId)?.BytesReceivedKnown ?? true);
                }
            }
            await publication.ConfigureAwait(false);
            return false;
        }
        finally
        {
            if (lockAcquired) destinationLock!.Release();
            if (stagingLockAcquired) stagingLock!.Release();
            lock (active.Gate)
            {
                active.Finished = true;
                active.Ended = true;
                ((ICollection<KeyValuePair<DownloadTaskId, ActiveRun>>)_active).Remove(new(taskId, active));
            }
        }
    }

    public Task PauseAsync(DownloadTaskId taskId)
        => KillAsync(taskId, DownloadState.Paused);

    public Task CancelAsync(DownloadTaskId taskId)
        => KillAsync(taskId, DownloadState.Cancelled);

    private async Task KillAsync(DownloadTaskId taskId, DownloadState target)
    {
        Task publication;
        if (_active.TryGetValue(taskId, out var active))
        {
            lock (active.Gate)
            {
                if (active.Finished && active.Entry.State != DownloadState.Paused) return;
                var state = active.Entry.State;
                if (!active.Entry.TryTransitionTo(state, target)) return;
                active.Finished = true;
                if (!active.Ended) active.Source.Cancel();
                publication = _bus.ReportProgressAsync(taskId, _bus.GetLatest(taskId)?.BytesReceived ?? 0,
                    _bus.GetLatest(taskId)?.TotalBytes ?? active.Entry.Task.TotalBytes, target,
                    message: target == DownloadState.Paused ? "已暂停" : "已取消",
                    bytesReceivedKnown: _bus.GetLatest(taskId)?.BytesReceivedKnown ?? true);
            }
        }
        else
        {
            var entry = _queue?.GetEntry(taskId);
            if (entry is null) return;
            lock (entry.SyncRoot)
            {
                if (!entry.TryTransitionTo(entry.State, target)) return;
                publication = _bus.ReportProgressAsync(taskId, _bus.GetLatest(taskId)?.BytesReceived ?? 0,
                    _bus.GetLatest(taskId)?.TotalBytes ?? entry.Task.TotalBytes, target,
                    message: target == DownloadState.Paused ? "已暂停" : "已取消",
                    bytesReceivedKnown: _bus.GetLatest(taskId)?.BytesReceivedKnown ?? true);
            }
        }
        await publication.ConfigureAwait(false);
    }

    private static DownloadState Fail(DownloadTaskEntry entry)
    {
        entry.TryTransitionTo(DownloadState.Downloading, DownloadState.Failed);
        return entry.State;
    }

    private static string SafeMessage(string? message) => Redaction.Redact(
        LoginArguments.Replace(message ?? string.Empty, "+login [已隐藏参数]"));

    private static string LockKey(string path)
        => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    private sealed class InlineProgress(Action<SteamCmdProgress> report) : IProgress<SteamCmdProgress>
    {
        public void Report(SteamCmdProgress value) => report(value);
    }
    private sealed class ActiveRun(CancellationTokenSource source, DownloadTaskEntry entry)
    {
        public DownloadTaskEntry Entry { get; } = entry;
        public object Gate => Entry.SyncRoot;
        public CancellationTokenSource Source { get; } = source;
        public CancellationToken Token { get; } = source.Token;
        public bool Finished;
        public bool Ended;
    }

    /// <summary>非 ASCII 门控（实测 steamcmd Fatal exit=-2 前置检查）。</summary>
    internal static bool IsAscii(string path)
        => !string.IsNullOrEmpty(path) && path.All(c => c < 128);

    /// <summary>
    /// 可达门判定：全部已探测端点 Unreachable=true;未探测（Unknown/空）放行（不因未探测阻塞下载）。
    /// 设计对照（1.x 学费）：Blocked/Unknown 不判网络死亡——内容层（Steam CDN/steamcmd)
    /// 与元数据层（社区页 403/429)限流相互独立。
    /// </summary>
    internal static bool IsNetworkDown(IReadOnlyDictionary<EndpointKind, EndpointStatus> current)
    {
        if (current is null || current.Count == 0) return false;
        var probed = current.Values.Where(s => s.Reach != Reachability.Unknown).ToList();
        return probed.Count > 0 && probed.All(s => s.Reach == Reachability.Unreachable);
    }

    /// <summary>D3.6 进程级信号量接入点（t27 补 WaitAsync 超时语义；null=默认放行不阻断）。</summary>
    public Func<DownloadTask, CancellationToken, Task>? ProcessSlotAcquirer { get; set; }
}



