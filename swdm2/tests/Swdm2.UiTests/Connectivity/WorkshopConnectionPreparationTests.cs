using System.Net;
using System.Net.Http;
using Swdm2.App.Connectivity;
using Swdm2.Core.Options;
using Swdm2.Core.Results;
using Swdm2.Steam.Connectivity;
using Swdm2.Steam.Workshop;
using Xunit;

namespace Swdm2.UiTests.Connectivity;

public sealed class WorkshopConnectionPreparationTests
{
    private static readonly IReadOnlyDictionary<EndpointKind, string> Endpoints =
        new Dictionary<EndpointKind, string> { [EndpointKind.Community] = "https://connection.test/" };

    [WpfFact]
    public async Task Early_Browse_Waits_For_Startup_Probe_Without_Duplicate_Request()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new ProbeHandler(async ct =>
        {
            entered.TrySetResult();
            await release.Task.WaitAsync(ct);
            return new(HttpStatusCode.OK);
        });
        using var service = Service(handler);
        var startup = service.RefreshAsync();
        await entered.Task;
        var inner = new GatedSource(service);
        var browse = new ConnectivityAwareWorkshopBrowseSource(inner, service).FetchAsync(new("4000"));
        Assert.False(browse.IsCompleted);
        Assert.Equal(0, inner.Calls);
        release.SetResult();
        await startup;
        Assert.True((await browse).IsOk);
        Assert.Equal(1, handler.Calls);
        Assert.Equal(1, inner.Calls);
    }

    [WpfFact]
    public async Task Explicit_Browse_Rechecks_A_Failed_Snapshot_Then_Retains_The_Client_Gate()
    {
        var available = false;
        using var handler = new ProbeHandler(_ => available
            ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK))
            : Task.FromException<HttpResponseMessage>(new HttpRequestException("offline fixture")));
        using var service = Service(handler);
        await service.RefreshAsync();
        Assert.Equal(Reachability.Unreachable, service.Current[EndpointKind.Community].Reach);
        var inner = new GatedSource(service);
        var source = new ConnectivityAwareWorkshopBrowseSource(inner, service);
        Assert.False((await source.FetchAsync(new("4000"))).IsOk);
        Assert.Equal(0, inner.NetworkRequests);
        available = true;
        Assert.True((await source.FetchAsync(new("4000"))).IsOk);
        Assert.Equal(1, inner.NetworkRequests);
        Assert.Equal(3, handler.Calls);
        // A resolved healthy snapshot does not add a probe to every query.
        Assert.True((await source.FetchAsync(new("4000"))).IsOk);
        Assert.Equal(3, handler.Calls);
    }

    [WpfFact]
    public async Task Leaving_During_Preparation_Cancels_Without_Invoking_The_Source()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new ProbeHandler(async ct =>
        {
            entered.TrySetResult();
            await Task.Delay(Timeout.Infinite, ct);
            return new(HttpStatusCode.OK);
        });
        using var service = Service(handler);
        var inner = new GatedSource(service);
        using var cancellation = new CancellationTokenSource();
        var browse = new ConnectivityAwareWorkshopBrowseSource(inner, service)
            .FetchAsync(new("4000"), cancellation.Token);
        await entered.Task;
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => browse);
        Assert.Equal(0, inner.Calls);
    }

    private static ConnectivityStateService Service(ProbeHandler handler)
        => new(new SteamOptions { Proxy = ProxyMode.Direct }, new Factory(handler), endpointOverrides: Endpoints);

    private sealed class Factory(HttpMessageHandler handler) : Swdm2.Steam.Web.IHttpClientFactory
    {
        public Result<HttpClient, SteamError> CreateClient()
            => Result<HttpClient, SteamError>.Ok(new HttpClient(handler, disposeHandler: false));
    }

    private sealed class ProbeHandler(Func<CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return send(cancellationToken);
        }
    }

    private sealed class GatedSource(IConnectivityState state) : IWorkshopBrowseSource
    {
        public int Calls { get; private set; }
        public int NetworkRequests { get; private set; }
        public Task<Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError>> FetchAsync(
            WorkshopBrowseQuery query, CancellationToken ct = default)
        {
            Calls++;
            if (state.Current[EndpointKind.Community].Reach is not (Reachability.Direct or Reachability.ViaProxy))
                return Task.FromResult(Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError>.Fail(SteamError.Network));
            NetworkRequests++;
            return Task.FromResult(Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError>.Ok([]));
        }
    }
}
