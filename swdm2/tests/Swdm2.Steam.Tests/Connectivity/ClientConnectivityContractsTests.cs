using System.Net;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Community;
using Swdm2.Steam.Connectivity;
using Swdm2.Steam.News;
using Swdm2.Steam.Resilience;
using Swdm2.Steam.Web;
using Swdm2.Steam.Workshop;
using Xunit;

namespace Swdm2.Steam.Tests.Connectivity;

public sealed class ClientConnectivityContractsTests
{
    [Theory]
    [InlineData(Reachability.Unknown)]
    [InlineData(Reachability.Unreachable)]
    [InlineData(Reachability.Blocked)]
    public async Task Unverified_Endpoints_Block_All_Clients_Before_Http_Throttle_And_Breaker(Reachability reach)
    {
        var state = new State(Enum.GetValues<EndpointKind>().Select(endpoint => new EndpointStatus(endpoint, reach, -1)));
        await AssertAllBlocked(state);
    }

    [Fact]
    public async Task Missing_Endpoint_Status_Blocks_All_Clients()
        => await AssertAllBlocked(new State(Array.Empty<EndpointStatus>()));

    private static async Task AssertAllBlocked(IConnectivityState state)
    {
        var factory = new ThrowingFactory();
        var throttle = new RecordingThrottler();
        var breaker = new RecordingBreaker();
        var gate = new SteamWebApiClient.StateConnectivityGate(state);
        var api = new SteamWebApiClient(factory, gate, throttle, breaker);
        var store = new StoreSearchClient(factory, gate, throttle, breaker);
        var community = new CommunityPageSource(factory, state, throttler: throttle, breaker: breaker);
        var browse = new CommunityWorkshopBrowseSource(factory, throttler: throttle, breaker: breaker, connectivity: state);
        var news = new NewsClient(factory, throttler: throttle, newsBreaker: breaker,
            rssBreaker: breaker, connectivity: state);

        Assert.Equal(SteamError.Network, (await api.GetPublishedFileDetailsAsync(new PublishedFileId(123))).Error);
        Assert.Equal(SteamError.Network, (await api.GetCollectionDetailsAsync(new PublishedFileId(123))).Error);
        Assert.Equal(SteamError.Network, (await store.SearchGamesAsync("game")).Error);
        Assert.Equal(SteamError.Network, (await community.BrowseAsync(new AppId(4000))).Error);
        Assert.Equal(SteamError.Network, (await community.EnrichDetailAsync(new PublishedFileId(123))).Error);
        Assert.Equal(SteamError.Network, (await browse.FetchAsync(new WorkshopBrowseQuery(SearchText: "4000"))).Error);
        // News aggregates primary API failure and unavailable RSS into a two-source error.
        // ThrowingFactory plus the assertions below still require both endpoint gates
        // to stop before HTTP, throttling, or breaker access.
        var newsResult = await news.FetchAsync(new NewsQuery { AppId = new AppId(4000) });
        Assert.False(newsResult.IsOk);
        Assert.Equal(NewsError.BothSourcesFailed, newsResult.Error);
        Assert.Empty(throttle.Buckets);
        Assert.Empty(breaker.Operations);
    }

    [Theory]
    [InlineData(Reachability.Direct)]
    [InlineData(Reachability.ViaProxy)]
    public async Task Store_Uses_Store_Status_When_Api_Is_Offline_And_Can_Retry_After_Recovery(Reachability reachable)
    {
        var state = new ConnectivityState();
        var factory = new CountingFactory(_ => new HttpResponseMessage(HttpStatusCode.OK)
        { Content = new StringContent("{\"items\":[]}") });
        var gate = new SteamWebApiClient.StateConnectivityGate(state);
        var store = new StoreSearchClient(factory, gate);
        Assert.Equal(SteamError.Network, (await store.SearchGamesAsync("game")).Error);
        Assert.Empty(factory.Requests);
        state.Apply(new Dictionary<EndpointKind, EndpointStatus>
        { [EndpointKind.Store] = new(EndpointKind.Store, reachable, 1) });
        Assert.True((await store.SearchGamesAsync("game")).IsOk);
        Assert.Single(factory.Requests);
        Assert.True(gate.IsApiUnreachable);
        Assert.False(gate.IsStoreUnreachable);
    }

    [Fact]
    public async Task Api_Reachable_Does_Not_Bypass_Offline_Store_Status()
    {
        var state = new State(new[] { new EndpointStatus(EndpointKind.Api, Reachability.Direct, 1),
            new EndpointStatus(EndpointKind.Store, Reachability.Blocked, -1) });
        var gate = new SteamWebApiClient.StateConnectivityGate(state);
        Assert.False(gate.IsApiUnreachable);
        Assert.True(gate.IsStoreUnreachable);
        Assert.Equal(SteamError.Network,
            (await new StoreSearchClient(new ThrowingFactory(), gate).SearchGamesAsync("game")).Error);
    }

    [Theory]
    [InlineData(Reachability.Direct)]
    [InlineData(Reachability.ViaProxy)]
    public async Task News_Offline_Api_Still_Uses_Reachable_Store_Rss(Reachability storeReach)
    {
        var state = new State(new[] { new EndpointStatus(EndpointKind.Api, Reachability.Unreachable, -1),
            new EndpointStatus(EndpointKind.Store, storeReach, 1) });
        var throttle = new RecordingThrottler();
        var primaryBreaker = new RecordingBreaker();
        var rssBreaker = new RecordingBreaker();
        var factory = RssFactory();
        var news = new NewsClient(factory, throttler: throttle, newsBreaker: primaryBreaker,
            rssBreaker: rssBreaker, connectivity: state);
        var result = await news.FetchAsync(new NewsQuery { AppId = new AppId(4000) });
        Assert.True(result.IsOk);
        Assert.Equal(NewsSource.StoreRss, Assert.Single(result.Value!).Source);
        Assert.Contains("store.steampowered.com", Assert.Single(factory.Requests));
        Assert.Equal(new[] { ThrottleBuckets.Store }, throttle.Buckets);
        Assert.Empty(primaryBreaker.Operations);
        Assert.Contains("success:" + ThrottleBuckets.Store, rssBreaker.Operations);
    }

    [Fact]
    public async Task News_Api_Failure_Does_Not_Request_Offline_Store_Or_Count_Its_Breaker()
    {
        var state = new State(new[] { new EndpointStatus(EndpointKind.Api, Reachability.Direct, 1),
            new EndpointStatus(EndpointKind.Store, Reachability.Unknown, -1) });
        var factory = new CountingFactory(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var primaryBreaker = new RecordingBreaker();
        var rssBreaker = new RecordingBreaker();
        var news = new NewsClient(factory, newsBreaker: primaryBreaker, rssBreaker: rssBreaker, connectivity: state);
        // API's HTTP 503 maps to Network; the unavailable store gate prevents
        // an RSS attempt. The public NewsError reports their aggregate failure.
        var result = await news.FetchAsync(new NewsQuery { AppId = new AppId(4000) });
        Assert.False(result.IsOk);
        Assert.Equal(NewsError.BothSourcesFailed, result.Error);
        Assert.Contains("api.steampowered.com", Assert.Single(factory.Requests));
        Assert.Contains("failure:" + ThrottleBuckets.News, primaryBreaker.Operations);
        Assert.Empty(rssBreaker.Operations);
    }

    [Fact]
    public async Task News_Open_Primary_Breaker_Does_Not_Block_Independent_Rss_Breaker()
    {
        var state = new State(new[] { new EndpointStatus(EndpointKind.Api, Reachability.Direct, 1),
            new EndpointStatus(EndpointKind.Store, Reachability.Direct, 1) });
        var primary = new RecordingBreaker { Open = true };
        var rss = new RecordingBreaker();
        var factory = RssFactory();
        var result = await new NewsClient(factory, newsBreaker: primary, rssBreaker: rss, connectivity: state)
            .FetchAsync(new NewsQuery { AppId = new AppId(4000) });
        Assert.True(result.IsOk);
        Assert.Contains("store.steampowered.com", Assert.Single(factory.Requests));
        Assert.DoesNotContain("failure:" + ThrottleBuckets.News, primary.Operations);
        Assert.Contains("success:" + ThrottleBuckets.Store, rss.Operations);
    }

    private static CountingFactory RssFactory() => new(_ => new HttpResponseMessage(HttpStatusCode.OK)
    { Content = new StringContent("<rss version='2.0'><channel><title>News</title><item><title>Article</title><guid>1</guid><description>Body</description></item></channel></rss>") });

    private sealed class State(IEnumerable<EndpointStatus> statuses) : IConnectivityState
    {
        public IReadOnlyDictionary<EndpointKind, EndpointStatus> Current { get; } = statuses.ToDictionary(s => s.Kind);
#pragma warning disable CS0067
        public event EventHandler<IReadOnlyDictionary<EndpointKind, EndpointStatus>>? Changed;
#pragma warning restore CS0067
    }
    private sealed class ThrowingFactory : Swdm2.Steam.Web.IHttpClientFactory
    {
        public Result<HttpClient, SteamError> CreateClient() => throw new InvalidOperationException("Offline endpoint created HTTP client.");
    }
    private sealed class CountingFactory(Func<HttpRequestMessage, HttpResponseMessage> response) : Swdm2.Steam.Web.IHttpClientFactory
    {
        public List<string> Requests { get; } = new();
        private HttpResponseMessage Respond(HttpRequestMessage request) => response(request);
        public Result<HttpClient, SteamError> CreateClient() => Result<HttpClient, SteamError>.Ok(new HttpClient(new Handler(this)));
        private sealed class Handler(CountingFactory owner) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                owner.Requests.Add(request.RequestUri!.AbsoluteUri);
                return Task.FromResult(owner.Respond(request));
            }
        }
    }
    private sealed class RecordingThrottler : IThrottler
    {
        public List<string> Buckets { get; } = new();
        public Task AcquireAsync(string bucket, CancellationToken ct = default) { Buckets.Add(bucket); return Task.CompletedTask; }
    }
    private sealed class RecordingBreaker : ICircuitBreaker
    {
        public bool Open;
        public List<string> Operations { get; } = new();
        public bool IsOpen(string bucket) { Operations.Add("check:" + bucket); return Open; }
        public void RecordSuccess(string bucket) => Operations.Add("success:" + bucket);
        public void RecordFailure(string bucket) => Operations.Add("failure:" + bucket);
    }
}
