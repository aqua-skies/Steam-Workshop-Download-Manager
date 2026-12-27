using System.Net.Http;
using System.Reflection;
using Swdm2.App.ViewModels;
using Swdm2.Core.Results;
using Swdm2.Steam.Connectivity;
using Swdm2.Steam.Resilience;
using Swdm2.Steam.Workshop;
using Xunit;

namespace Swdm2.UiTests.Tests.Browse;

public sealed class CommunityBrowseConnectivityTests
{
    [WpfFact]
    public async Task Production_Browse_Factory_Wires_Community_Status_And_Blocks_Unknown_Without_Http()
    {
        var state = new ConnectivityState();
        var source = MainShellViewModel.CreateCommunityBrowseSource(new ThrowingFactory(), new ThrowingThrottler(),
            new ThrowingBreaker(), state);
        Assert.Same(state, source.GetType().GetField("_connectivity", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(source));
        var result = await source.FetchAsync(new WorkshopBrowseQuery(SearchText: "4000"));
        Assert.Equal(SteamError.Network, result.Error);
    }

    private sealed class ThrowingFactory : Swdm2.Steam.Web.IHttpClientFactory
    {
        public Result<HttpClient, SteamError> CreateClient() => throw new InvalidOperationException("Unknown endpoint must not create HTTP.");
    }
    private sealed class ThrowingThrottler : IThrottler
    {
        public Task AcquireAsync(string bucket, CancellationToken ct = default) => throw new InvalidOperationException("Offline must not acquire throttle.");
    }
    private sealed class ThrowingBreaker : ICircuitBreaker
    {
        public bool IsOpen(string bucket) => throw new InvalidOperationException("Offline must not consult breaker.");
        public void RecordSuccess(string bucket) => throw new InvalidOperationException();
        public void RecordFailure(string bucket) => throw new InvalidOperationException();
    }
}
