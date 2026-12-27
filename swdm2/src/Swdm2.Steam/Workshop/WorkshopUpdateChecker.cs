using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Community;
using Swdm2.Steam.Web;

namespace Swdm2.Steam.Workshop;

/// <summary>Dual-source metadata observations plus a time/content double gate. Unknown is explicit.</summary>
public sealed class WorkshopUpdateChecker : IWorkshopUpdateSource
{
    private readonly ISteamWebApiClient _api;
    private readonly int _batchSize;
    private readonly IWorkshopMetadataSource? _secondary;
    private readonly WorkshopUpdateMetadataCache? _cache;

    public WorkshopUpdateChecker(ISteamWebApiClient api, int batchSize = 50,
        IWorkshopMetadataSource? secondary = null, WorkshopUpdateMetadataCache? cache = null)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
        _batchSize = batchSize <= 0 ? int.MaxValue : batchSize;
        _secondary = secondary;
        _cache = cache;
    }

    public async Task<Result<IReadOnlyList<ModUpdateCandidate>, SteamError>> CheckUpdatesAsync(
        IReadOnlyList<InstalledModSnapshot> installed, CancellationToken ct = default)
    {
        var report = await CheckReportAsync(installed, ct: ct).ConfigureAwait(false);
        return report.IsOk ? Result<IReadOnlyList<ModUpdateCandidate>, SteamError>.Ok(report.Value!.Candidates)
            : Result<IReadOnlyList<ModUpdateCandidate>, SteamError>.Fail(report.Error ?? SteamError.Network);
    }

    public async Task<Result<WorkshopUpdateReport, SteamError>> CheckReportAsync(
        IReadOnlyList<InstalledModSnapshot> installed, bool forceRefresh = false, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(installed);
        var candidates = new List<ModUpdateCandidate>();
        var unknown = new Dictionary<PublishedFileId, string>();
        var observations = new Dictionary<PublishedFileId, WorkshopItem>();
        var missing = new List<InstalledModSnapshot>();
        foreach (var local in installed)
        {
            ct.ThrowIfCancellationRequested();
            var cached = !forceRefresh ? _cache?.Read(local.ItemId, local.GameId) : null;
            if (cached is null) missing.Add(local); else observations[local.ItemId] = cached;
        }
        SteamError? failure = null;
        var sourceFailures = new Dictionary<string, SteamError>();
        for (var skip = 0; skip < missing.Count; skip += _batchSize)
        {
            var chunk = missing.Skip(skip).Take(_batchSize).ToList();
            // Each source receives the whole chunk once, and starts before either is awaited.
            var ids = chunk.Select(item => item.ItemId).Distinct().ToArray();
            var primaryTask = FetchSafelyAsync(() => _api.GetPublishedFileDetailsBatchAsync(ids, ct), ct);
            var secondaryTask = FetchSafelyAsync(() => _secondary is null
                ? Task.FromResult(Result<IReadOnlyList<WorkshopItem>, SteamError>.Fail(SteamError.InvalidConfiguration))
                : _secondary.GetMetadataAsync(ids, ct), ct);
            var primary = await primaryTask.ConfigureAwait(false);
            var secondary = await secondaryTask.ConfigureAwait(false);
            if (!primary.IsOk) { failure = primary.Error ?? SteamError.Network; sourceFailures["REST"] = failure.Value; }
            if (_secondary is not null && !secondary.IsOk) { sourceFailures["CM"] = secondary.Error ?? SteamError.Network; failure ??= secondary.Error ?? SteamError.Network; }
            foreach (var local in chunk)
            {
                var second = secondary.IsOk ? secondary.Value!.FirstOrDefault(item => item.Id == local.ItemId) : null;
                ct.ThrowIfCancellationRequested();
                var first = primary.IsOk ? primary.Value!.FirstOrDefault(i => i.Id == local.ItemId) : null;
                if (first is null && second is null)
                {
                    unknown[local.ItemId] = "待核验：远端未提供该条目的元数据。";
                    continue;
                }
                if (first is not null && second is not null && Conflicts(first, second)
                    || local.GameId is not null && (first?.AppId ?? second!.AppId) != local.GameId)
                {
                    unknown[local.ItemId] = "待核验：两来源的身份或版本字段不一致。";
                    continue;
                }
                var item = first is null ? second! : first with
                {
                    LastUpdatedUtc = first.LastUpdatedUtc ?? second?.LastUpdatedUtc,
                    ContentHandle = first.ContentHandle ?? second?.ContentHandle,
                    FileSize = first.FileSize ?? second?.FileSize
                };
                observations[local.ItemId] = item;
                // Cache failures do not turn valid remote data into fake network failures.
                try { _cache?.Write(item, ct); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
        ct.ThrowIfCancellationRequested();
        if (installed.Count > 0 && observations.Count == 0 && failure is not null)
            return Result<WorkshopUpdateReport, SteamError>.Fail(failure.Value);
        foreach (var local in installed)
        {
            if (!observations.TryGetValue(local.ItemId, out var remote)) continue;
            var reason = Assess(local, remote, out var changed);
            if (reason is not null) unknown[local.ItemId] = reason;
            else if (changed) candidates.Add(new ModUpdateCandidate(remote.Id, remote,
                remote.LastUpdatedUtc!.Value, local.LocalLastUpdatedUtc));
        }
        return Result<WorkshopUpdateReport, SteamError>.Ok(new WorkshopUpdateReport(candidates, unknown, sourceFailures));
    }

    private static async Task<Result<IReadOnlyList<WorkshopItem>, SteamError>> FetchSafelyAsync(
        Func<Task<Result<IReadOnlyList<WorkshopItem>, SteamError>>> fetch, CancellationToken ct)
    {
        try { return await fetch().WaitAsync(ct).ConfigureAwait(false); }
        catch (OperationCanceledException) { throw; }
        catch (TimeoutException) { return Result<IReadOnlyList<WorkshopItem>, SteamError>.Fail(SteamError.Timeout); }
        catch (Exception error) when (error is IOException or System.Net.Sockets.SocketException)
        { return Result<IReadOnlyList<WorkshopItem>, SteamError>.Fail(SteamError.Network); }
    }
    private static bool Conflicts(WorkshopItem a, WorkshopItem b) => a.Id != b.Id || a.AppId != b.AppId
        || a.ContentHandle.HasValue && b.ContentHandle.HasValue && a.ContentHandle != b.ContentHandle
        || a.LastUpdatedUtc.HasValue && b.LastUpdatedUtc.HasValue && a.LastUpdatedUtc != b.LastUpdatedUtc
        || a.FileSize.HasValue && b.FileSize.HasValue && a.FileSize != b.FileSize;

    private static string? Assess(InstalledModSnapshot local, WorkshopItem remote, out bool changed)
    {
        changed = false;
        if (!local.BaselineVerified || local.LocalLastUpdatedUtc is null)
            return "待核验：缺少可信的已安装远端版本基线；目录时间不能代表版本。";
        if (remote.LastUpdatedUtc is null) return "待核验：远端更新时间未知。";
        bool? sameHandle = local.ContentHandle is > 0 && remote.ContentHandle is > 0
            ? local.ContentHandle == remote.ContentHandle : null;
        var differentSize = local.RemoteSize.HasValue && remote.FileSize.HasValue && local.RemoteSize != remote.FileSize;
        if (sameHandle == true && differentSize) return "待核验：内容版本相同但远端大小不一致。";
        if (sameHandle == true) return null; // Same opaque version, not a same-size inference.
        if (sameHandle is null && !differentSize) return "待核验：缺少可比较内容版本；相同大小不能证明内容相同。";
        if (remote.LastUpdatedUtc <= local.LocalLastUpdatedUtc)
            return "待核验：内容变化与版本时间顺序不一致。";
        changed = true;
        return null;
    }
}
