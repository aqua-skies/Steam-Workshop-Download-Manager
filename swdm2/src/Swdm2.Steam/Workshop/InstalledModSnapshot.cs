using Swdm2.Core.Domain;
using Swdm2.Core.Results;

namespace Swdm2.Steam.Workshop;

/// <summary>Installed remote baseline. Local directory timestamps and local SHA are not substitutes.</summary>
public sealed record InstalledModSnapshot(PublishedFileId ItemId, DateTime? LocalLastUpdatedUtc = null,
    ulong? ContentHandle = null, ulong? RemoteSize = null, bool BaselineVerified = false, AppId? GameId = null);

public sealed record WorkshopUpdateReport(IReadOnlyList<ModUpdateCandidate> Candidates,
    IReadOnlyDictionary<PublishedFileId, string> Unknown,
    IReadOnlyDictionary<string, SteamError>? SourceFailures = null);
