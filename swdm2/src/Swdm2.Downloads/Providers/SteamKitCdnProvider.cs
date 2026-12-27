using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Queue;
using Swdm2.Downloads.Limiter;
using Swdm2.Steam.Cdn;

namespace Swdm2.Downloads.Providers;

/// <summary>
/// SteamKit CDN 主 provider(D4.4):
/// - ExecuteAsync=匿名会话→ResolveUgcManifestAsync→DownloadChunksAsync→逐 chunk 偏移直写
///   （隔离 staging 中按文件组装、完整性核验后写观测基线并原子发布）
/// - 进度上报=chunk 累计字节→总线（分段数 null=诚实 N/A;D4.5 分段并发后填充）
/// - 失败=<see cref="DownloadProviderException"/>(SteamError)→LastError 供 <see cref="DownloadProviderRouter"/> 路由
/// - ProcessSlotAcquirer hook(qa-20 t27 同模式：D4.4 多 provider 槽扩展接入点）
/// - 沙箱 CM 阻断→Network 错误→链回退 steamcmd（真路由）
/// </summary>
public sealed class SteamKitCdnProvider : IDownloadProvider, IReportLastError
{
    private readonly ISteamSessionManager _session;
    private readonly ISteamCdnClient _cdn;
    private readonly IDownloadEventBus _bus;
    private readonly int? _loginTimeoutSeconds;
    private readonly ProviderRunRegistry _runs;
    private readonly ISpeedLimiter? _limiter; // D4.7 chunk 调度点消费

    /// <summary>qa-20 t27 同模式：槽获取 hook（多 provider 槽扩展接入点）。</summary>
    public Func<DownloadTask, CancellationToken, Task>? ProcessSlotAcquirer { get; set; }

    public Exception? LastError { get; private set; }

    public SteamKitCdnProvider(ISteamSessionManager session, ISteamCdnClient cdn,
        IDownloadEventBus bus, int? loginTimeoutSeconds = null, ISpeedLimiter? limiter = null, IDownloadQueue? queue = null)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _cdn = cdn ?? throw new ArgumentNullException(nameof(cdn));
        _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        _loginTimeoutSeconds = loginTimeoutSeconds;
        _limiter = limiter;
        _runs = new ProviderRunRegistry(bus, queue);
    }

    public async Task<bool> ExecuteAsync(DownloadTaskEntry entry, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var run = _runs.Begin(entry, ct);
        if (run is null) return false;
        ct = run.Token;
        LastError = null;
        var task = entry.Task;
        var taskId = task.Id;
        SemaphoreSlim? publicationLock = null;
        var lockAcquired = false;

        try
        {
            ct.ThrowIfCancellationRequested();
            if (run.IsStopped) return false;
            if (ProcessSlotAcquirer is not null)
                await ProcessSlotAcquirer(task, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();

            // 1) 匿名会话（已登录则复用 Current)
            if (_session.Current is null)
            {
                var login = await _session.LoginAsync(
                    new SteamSessionLogin(null, null, null), ct).ConfigureAwait(false);
                if (!login.IsOk)
                    throw new DownloadProviderException(login.Error ?? SteamError.Network,
                        $"SteamKit 匿名会话失败={login.Error}");
            }

            ct.ThrowIfCancellationRequested();

            // 2) manifest 解析（-pubfile 路径）
            var resolve = await _cdn.ResolveUgcManifestAsync(task.AppId, task.Item.Id, ct)
                .ConfigureAwait(false);
            if (!resolve.IsOk)
                throw new DownloadProviderException(resolve.Error ?? SteamError.Network,
                    $"manifest 解析失败={resolve.Error}");
            ct.ThrowIfCancellationRequested();
            var manifest = resolve.Value!;

            // 3) 直链分支=HTTP provider 域（D4.x HTTP 分段 provider 处理；本 provider 明确不支持）
            if (manifest.IsDirectLink)
                throw new DownloadProviderException(SteamError.InvalidConfiguration,
                    "直链	file_url 路径待 HTTP provider 接入");

            publicationLock = ContentPublicationLocks.ForDestination(task.DestinationDirectory);
            await publicationLock.WaitAsync(ct).ConfigureAwait(false);
            lockAcquired = true;
            using var assembly = new CdnContentAssembly(task.DestinationDirectory, manifest);
            ulong received = 0;
            var total = (ulong?)manifest.TotalUncompressedSize;

            await foreach (var chunk in _cdn.DownloadChunksAsync(manifest, ct).ConfigureAwait(false))
            {
                ct.ThrowIfCancellationRequested();
                if (!chunk.IsOk)
                    throw new DownloadProviderException(chunk.Error ?? SteamError.InvalidChecksum,
                        $"chunk 失败={chunk.Error}");
                var data = chunk.Value!.Data;
                // D4.7 限速双点之一：chunk 调度点（令牌桶按 chunk 字节消费）
                if (_limiter is not null) await _limiter.WaitAsync(data.Length, ct).ConfigureAwait(false);
                await assembly.WriteAsync(chunk.Value!, ct).ConfigureAwait(false);
                received += (ulong)data.Length;
                Task publication;
                lock (run.Gate)
                {
                    if (run.IsStopped) return false;
                    publication = _bus.ReportProgressAsync(taskId, received, total, entry.State, ct: ct);
                }
                await publication.ConfigureAwait(false);
            }

            await assembly.VerifyAsync(ct).ConfigureAwait(false);
            lock (run.Gate)
            {
                ct.ThrowIfCancellationRequested();
                if (run.IsStopped) return false;
                var verified = manifest.ResolvedWorkshopItemId == task.Item.Id.Value
                    && manifest.ResolvedConsumerAppId == (uint)task.AppId.Value
                    && manifest.AppId == (uint)task.AppId.Value && task.Item.AppId == task.AppId
                    && manifest.ResolvedContentHandle is > 0
                    && manifest.TotalUncompressedSize > 0
                    && manifest.ResolvedRemoteSize == manifest.TotalUncompressedSize
                    && manifest.ResolvedRemoteUpdatedUtc is { Kind: DateTimeKind.Utc }
                    && (task.Item.ContentHandle is null || task.Item.ContentHandle == manifest.ResolvedContentHandle)
                    && (task.Item.FileSize is null || task.Item.FileSize == manifest.ResolvedRemoteSize)
                    && (task.Item.LastUpdatedUtc is null || task.Item.LastUpdatedUtc == manifest.ResolvedRemoteUpdatedUtc);
                if (verified)
                    InstalledModBaseline.Write(assembly.ItemDirectory, new InstalledModBaseline(1, task.AppId.Value,
                        task.Item.Id.Value, task.Item.Title, manifest.ResolvedRemoteUpdatedUtc, manifest.ResolvedRemoteSize,
                        manifest.ResolvedContentHandle, DateTimeOffset.UtcNow, VerifiedInstalledVersion: true));
                else InstalledModBaseline.WriteObservation(assembly.ItemDirectory, task.Item);
                SteamCmdContentPublisher.Publish(assembly.ItemDirectory, task.DestinationDirectory);
                return true;
            }
        }
        catch (OperationCanceledException)
        {
            if (entry.State is DownloadState.Paused or DownloadState.Cancelled) return false;
            throw; // 取消语义直达（router 不视为路由错误）
        }
        catch (DownloadProviderException ex)
        {
            if (run.IsStopped) return false;
            LastError = ex;
            return false; // 不报 Failed 状态：链路由（D4.4 router）决策终态；不可路由才由 scheduler 转 Failed
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or OverflowException)
        {
            if (run.IsStopped) return false;
            LastError = new DownloadProviderException(ex is InvalidDataException ? SteamError.CorruptAsset : SteamError.InvalidConfiguration,
                "CDN 内容校验或本地发布失败", ex);
            return false;
        }
        catch (Exception ex)
        {
            if (run.IsStopped) return false;
            LastError = new DownloadProviderException(SteamError.Network, "SteamKit provider 异常", ex);
            return false;
        }
        finally
        {
            if (lockAcquired) publicationLock!.Release();
            _runs.End(run);
        }
    }

    public Task PauseAsync(DownloadTaskId taskId)
        => _runs.StopAsync(taskId, DownloadState.Paused);

    public Task CancelAsync(DownloadTaskId taskId)
        => _runs.StopAsync(taskId, DownloadState.Cancelled);
}
