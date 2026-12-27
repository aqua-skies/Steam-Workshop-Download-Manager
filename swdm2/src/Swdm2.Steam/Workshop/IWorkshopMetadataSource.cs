using Swdm2.Core.Domain;
using Swdm2.Core.Results;

namespace Swdm2.Steam.Workshop;

/// <summary>A batch of version metadata only. This contract never downloads manifests or content.</summary>
public interface IWorkshopMetadataSource
{
    Task<Result<IReadOnlyList<WorkshopItem>, SteamError>> GetMetadataAsync(
        IReadOnlyList<PublishedFileId> ids, CancellationToken ct = default);
}
