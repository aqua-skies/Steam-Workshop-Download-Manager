using System.Collections.Concurrent;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Queue;

namespace Swdm2.Downloads.Providers;

/// <summary>
/// provider 链路由器（D4.4,spec §3.2 D2 基线决策）:
/// - 主 provider(SteamKit CDN)失败→按错误类型路由：
///   回退类（Network/Timeout/Blocked/AuthRequired/CircuitOpen/InvalidChecksum/CorruptAsset/RateLimited)→自动回退 steamcmd；
///   不路由类（InvalidConfiguration/NotFound/Cancelled/Deserialization)→快速失败
///   （蒸汽原则：不把已知会失败的事再试一遍）
/// - DL-2 四层重试轮廓第①层：Network 类错误（Network/Timeout/RateLimited）先自动重试
///   （<see cref="DownloadRetryPolicy"/> 指数退避；重试状态+剩余次数经总线 message 可见 + <see cref="RetryStatusFor"/> 查询）；
///   耗尽后仍走下方既有回退链（第②层=RouteToFallback 一次性切源 + Steam 域 CircuitOpen 熔断），
///   再失败才 return false→调度器置 Failed（第④层：重试耗尽才置 Failed；第③层=steamcmd 单次回退 + DL-1 段级 3 次重试）。
/// - 切换=事件总线 message 注解（"provider 已切换：…")+ CurrentProvider 查询（UI 提示契约）
/// - Deliverable：注入故障 provider→自动回退 steamcmd 成功（见 Downloads.Tests）
/// </summary>
public sealed class DownloadProviderRouter : IDownloadProvider
{
    /// <summary>回退到 steamcmd 的错误类型表（spec D2：会话级失败→回退 steamcmd;Blocked/NeedAccount→直切账号路径）。</summary>
    private static readonly HashSet<SteamError> RouteToFallback = new()
    {
        SteamError.Network,
        SteamError.Timeout,
        SteamError.Blocked,
        SteamError.AuthRequired,
        SteamError.CircuitOpen,
        SteamError.InvalidChecksum,
        SteamError.CorruptAsset,
        // 实测增补：SteamKit CM 匿名登录可被节流（沙箱/共享出口观测到 RateLimited);
        // steamcmd 进程登录不经 CM=不同路径，spec D2「会话级失败→回退」语义。
        SteamError.RateLimited,
    };

    private readonly IDownloadProvider _primary;
    private readonly IDownloadProvider _fallback;
    private readonly IDownloadEventBus _bus;
    private readonly DownloadRetryPolicy _retryPolicy;
    private readonly ProviderRunRegistry _runs;
    private readonly ConcurrentDictionary<DownloadTaskId, string> _currentProvider = new();
    private readonly ConcurrentDictionary<DownloadTaskId, DownloadRetryStatus> _retryStatus = new();

    /// <summary>当前生效 provider 名（UI "provider 已切换"提示查询；初始=主 provider 名）。</summary>
    public string CurrentProviderFor(DownloadTaskId taskId)
        => _currentProvider.GetOrAdd(taskId, _primary.GetType().Name);

    /// <summary>最近一次自动重试状态（DL-2：重试进度=机器可读通道；总线 message 为行文本通道）。</summary>
    public DownloadRetryStatus? RetryStatusFor(DownloadTaskId taskId)
        => _retryStatus.TryGetValue(taskId, out var status) ? status : null;

    public DownloadProviderRouter(IDownloadProvider primary, IDownloadProvider fallback,
        IDownloadEventBus bus, DownloadRetryPolicy? retryPolicy = null, IDownloadQueue? queue = null)
    {
        _primary = primary ?? throw new ArgumentNullException(nameof(primary));
        _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
        _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        _retryPolicy = retryPolicy ?? DownloadRetryPolicy.Default;
        _runs = new ProviderRunRegistry(bus, queue);
    }

    /// <summary>槽 hook 转发（qa-20 t27 ProcessSlotAcquirer 同模式：多 provider 槽扩展）。</summary>
    public Func<DownloadTask, CancellationToken, Task>? ProcessSlotAcquirer
    {
        get => (_primary is SteamCmdProvider scp ? scp.ProcessSlotAcquirer : null)
              ?? (_primary is SteamKitCdnProvider skp ? skp.ProcessSlotAcquirer : null);
        set
        {
            if (_primary is SteamCmdProvider scp) scp.ProcessSlotAcquirer = value;
            if (_fallback is SteamCmdProvider fsc) fsc.ProcessSlotAcquirer = value;
            if (_primary is SteamKitCdnProvider skp) skp.ProcessSlotAcquirer = value;
            if (_fallback is SteamKitCdnProvider fsk) fsk.ProcessSlotAcquirer = value;
        }
    }

    public async Task<bool> ExecuteAsync(DownloadTaskEntry entry, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var run = _runs.Begin(entry, ct);
        if (run is null) return false;
        try
        {
            run.Token.ThrowIfCancellationRequested();
            if (run.IsStopped) return false;
            var result = await ExecuteCoreAsync(entry, run.Token).ConfigureAwait(false);
            return !run.IsStopped && result;
        }
        catch (OperationCanceledException) when (entry.State is DownloadState.Paused or DownloadState.Cancelled)
        {
            return false;
        }
        finally { _runs.End(run); }
    }

    private async Task<bool> ExecuteCoreAsync(DownloadTaskEntry entry, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var taskId = entry.Task.Id;
        _currentProvider[taskId] = _primary.GetType().Name;
        _retryStatus.TryRemove(taskId, out _);
        Task ReportAsync(string message, bool failed = false)
        {
            lock (entry.SyncRoot)
            {
                ct.ThrowIfCancellationRequested();
                if (entry.State is DownloadState.Paused or DownloadState.Cancelled) return Task.CompletedTask;
                if (failed) entry.TryTransitionTo(DownloadState.Downloading, DownloadState.Failed);
                var latest = _bus.GetLatest(taskId);
                return _bus.ReportProgressAsync(taskId, latest?.BytesReceived ?? 0,
                    latest?.TotalBytes ?? entry.Task.TotalBytes, entry.State, message: message, ct: ct,
                    bytesReceivedKnown: latest?.BytesReceivedKnown ?? true);
            }
        }

        var ok = false;
        try
        {
            ok = await _primary.ExecuteAsync(entry, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ct.ThrowIfCancellationRequested();
            if (entry.State is DownloadState.Paused or DownloadState.Cancelled) return false;
            // D10.1/t70：主 provider 逃逸异常=显式失败（不静默）
            await ReportAsync($"provider 执行异常：{ex.GetType().Name}：{ex.Message}", failed: true).ConfigureAwait(false);
            return false;
        }
        ct.ThrowIfCancellationRequested();
        if (entry.State is DownloadState.Paused or DownloadState.Cancelled) return false;
        if (ok) return true;

        // 错误类型路由
        var reason = (_primary as IReportLastError)?.LastError;
        var providerError = (reason as DownloadProviderException)?.Error;

        // DL-2 第①层：Network 类错误自动重试（指数退避；耗尽后fall-through到下方回退链）。
        // 判据：次数/退避可配置（DownloadRetryPolicy）+ 重试状态与剩余次数经事件总线可见。
        if (providerError is { } firstErr && _retryPolicy.MaxAttempts > 1 && _retryPolicy.IsRetryable(firstErr))
        {
            for (var attempt = 2; attempt <= _retryPolicy.MaxAttempts; attempt++)
            {
                var delay = _retryPolicy.GetBackoff(attempt);
                var remaining = _retryPolicy.MaxAttempts - attempt; // 本次重试之后剩余重试次数
                _retryStatus[taskId] = new DownloadRetryStatus(attempt, remaining);
                // 重试前广播：状态+剩余次数（与既有切换/失败消息同通道同款：bytes=0/total=null/state=null）
                await ReportAsync($"自动重试 {attempt - 1}/{_retryPolicy.MaxAttempts - 1}（剩余 {remaining} 次），{delay.TotalMilliseconds}ms 后重试：{providerError}").ConfigureAwait(false);
                await Task.Delay(delay, ct).ConfigureAwait(false);

                try
                {
                    ok = await _primary.ExecuteAsync(entry, ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    ct.ThrowIfCancellationRequested();
                    if (entry.State is DownloadState.Paused or DownloadState.Cancelled) return false;
                    // D10.1/t70 治理外延：重试中的逃逸异常=显式失败（与首次执行同治理，不静默）
                    await ReportAsync($"provider 执行异常（重试 {attempt - 1}）：{ex.GetType().Name}：{ex.Message}", failed: true).ConfigureAwait(false);
                    return false;
                }
                ct.ThrowIfCancellationRequested();
                if (entry.State is DownloadState.Paused or DownloadState.Cancelled) return false;
                if (ok)
                    return true; // 重试成功=仍是主 provider（_currentProvider 未变更）

                // 重试中错误类型可能漂移：转为非 Network 类（如 Blocked）=重试无意义→提前结束走回退链
                var retryReason = (_primary as IReportLastError)?.LastError;
                providerError = (retryReason as DownloadProviderException)?.Error;
                if (providerError is { } nextErr && !_retryPolicy.IsRetryable(nextErr))
                    break;
            }
        }

        var routeable = providerError is { } e && RouteToFallback.Contains(e);

        if (!routeable)
            return false; // 不路由类=快速失败（取消/配置错误/NotFound 等）

        ct.ThrowIfCancellationRequested();
        if (entry.State is DownloadState.Paused or DownloadState.Cancelled) return false;

        // 链回退：UI 提示 provider 已切换（总线 message 注解；D5 UI 消费契约）
        _currentProvider[taskId] = _fallback.GetType().Name;
        await ReportAsync($"provider 已切换：{_primary.GetType().Name}→{_fallback.GetType().Name}（原因：{providerError}）").ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (entry.State is DownloadState.Paused or DownloadState.Cancelled) return false;

        // D10.1/t70：回退 provider 内部任何逃逸异常（文件 ACL/IO 等）必须
        // 显式上报 Failed=行文本可见原因；禁止静默卡死（qa e2e 10min 冻结根因）
        try
        {
            return await _fallback.ExecuteAsync(entry, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ct.ThrowIfCancellationRequested();
            if (entry.State is DownloadState.Paused or DownloadState.Cancelled) return false;
            await ReportAsync($"provider 回退执行异常：{ex.GetType().Name}：{ex.Message}", failed: true).ConfigureAwait(false);
            return false;
        }
    }

    public Task PauseAsync(DownloadTaskId taskId)
        => _runs.StopAsync(taskId, DownloadState.Paused);

    public Task CancelAsync(DownloadTaskId taskId)
        => _runs.StopAsync(taskId, DownloadState.Cancelled);
}
