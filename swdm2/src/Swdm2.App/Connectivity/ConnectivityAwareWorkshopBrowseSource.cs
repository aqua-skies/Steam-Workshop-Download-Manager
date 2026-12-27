using Swdm2.Core.Results;
using Swdm2.Steam.Connectivity;
using Swdm2.Steam.Workshop;

namespace Swdm2.App.Connectivity;

/// <summary>Prepare the shared connection snapshot before invoking the gated browse client.</summary>
internal sealed class ConnectivityAwareWorkshopBrowseSource(
    IWorkshopBrowseSource inner, ConnectivityStateService connectivity) : IWorkshopBrowseSource
{
    public async Task<Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError>> FetchAsync(
        WorkshopBrowseQuery query, CancellationToken ct = default)
    {
        await connectivity.EnsureEndpointAsync(EndpointKind.Community, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return await inner.FetchAsync(query, ct).ConfigureAwait(false);
    }
}
