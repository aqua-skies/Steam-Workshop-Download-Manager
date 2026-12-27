using System.Net;
using System.Net.Http;
using Swdm2.App.Community;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Connectivity;
using Swdm2.Steam.Resilience;
using Xunit;

// 注意：IHttpClientFactory 一律全限定 Swdm2.Steam.Web.IHttpClientFactory
// （System.Net.Http.IHttpClientFactory 同名，using Swdm2.Steam.Web 会致 CS0104）

namespace Swdm2.UiTests.Tests.Community;

/// <summary>
/// S0.2 CommunityCommentSource 全路径守护测试（sysfeat 2.1；装配断链族 App 域侧客户端，
/// 现状零覆盖）：可达门（Unreachable/Unknown=0 请求直接 Fail）、熔断（开态=CircuitOpen
/// 不发请求）、节流（bucket=ThrottleBuckets.CommunityDetail 路由）。
/// 装配侧（AppHost 注入 connectivity/throttler/breaker）由构建+装配点注释覆盖；
/// 本测试断言客户端在依赖注入后的运行期行为（可达门恒 true 的静默失效已消除）。
/// </summary>
/// <remarks>A2(SN-13):错误映射/解析用例 ctor 的 throttler/breaker 显式 null=测试桩
/// 语义（聚焦映射/解析断言，不经节流/熔断管线；生产装配=AppHost.Shared*）。</remarks>
public sealed class CommunityCommentSourceTests
{
    private static readonly PublishedFileId ItemId = new(2551690809);

    /// <summary>Community 端点 Unreachable=0 请求直接 Network 失败（门不再恒通）。</summary>
    [WpfFact]
    public async Task Unreachable_Community_Endpoint_Fails_Without_Http()
    {
        var state = StubState(EndpointKind.Community, Reachability.Unreachable);
        var source = new CommunityCommentSource(new ThrowingFactory(), connectivity: state);

        var result = await source.GetCommentsAsync(ItemId);

        Assert.False(result.IsOk);
        Assert.Equal(SteamError.Network, result.Error);
    }

    /// <summary>未探测（Unknown）亦拦截——契约=仅 Direct/ViaProxy 放行。</summary>
    [WpfFact]
    public async Task Unknown_Community_Endpoint_Is_Blocked_Too()
    {
        var state = StubState(EndpointKind.Community, Reachability.Unknown);
        var source = new CommunityCommentSource(new ThrowingFactory(), connectivity: state);

        var result = await source.GetCommentsAsync(ItemId);

        Assert.False(result.IsOk);
        Assert.Equal(SteamError.Network, result.Error);
    }

    /// <summary>熔断开态=CircuitOpen 且不发请求、不节流（fail-fast 短路顺序成立）。</summary>
    [WpfFact]
    public async Task Open_Breaker_Short_Circuits_Without_Throttling()
    {
        var state = StubState(EndpointKind.Community, Reachability.Direct);
        var throttler = new RecordingThrottler();
        var source = new CommunityCommentSource(new ThrowingFactory(),
            connectivity: state, throttler: throttler, breaker: new AlwaysOpenBreaker());

        var result = await source.GetCommentsAsync(ItemId);

        Assert.False(result.IsOk);
        Assert.Equal(SteamError.CircuitOpen, result.Error);
        Assert.Empty(throttler.Buckets); // 熔断先于节流=未 acquire
    }

    /// <summary>可达时=经节流桶 ThrottleBuckets.CommunityDetail 路由（节流器注入生效）。</summary>
    [WpfFact]
    public async Task Reachable_Routes_Through_Community_Detail_Bucket()
    {
        var state = StubState(EndpointKind.Community, Reachability.ViaProxy);
        var throttler = new RecordingThrottler();
        var breaker = new RecordingBreaker();
        var source = new CommunityCommentSource(new FailFactory(),
            connectivity: state, throttler: throttler, breaker: breaker);

        var result = await source.GetCommentsAsync(ItemId);

        Assert.False(result.IsOk); // 工厂桩 Fail(InvalidConfiguration)=HTTP 层失败语义
        Assert.Contains(ThrottleBuckets.CommunityDetail, throttler.Buckets); // bucket 常量=共享单一来源
        Assert.Contains(ThrottleBuckets.CommunityDetail, breaker.Failures); // 失败计熔断（同 bucket）
    }

    private static IConnectivityState StubState(EndpointKind kind, Reachability reach)
        => new StubConnectivityState
        {
            Current = new Dictionary<EndpointKind, EndpointStatus>
            {
                [kind] = new EndpointStatus(kind, reach, -1),
            },
        };

    /// <summary>工厂桩：被调即抛=「不应发出 HTTP 请求」门被越过时测试显式失败。</summary>
    private sealed class ThrowingFactory : Swdm2.Steam.Web.IHttpClientFactory
    {
        public Result<HttpClient, SteamError> CreateClient()
            => throw new InvalidOperationException("门/熔断开态下不应创建 HttpClient（0 请求契约）");
    }

    /// <summary>工厂桩：返回失败 Result=模拟 HTTP 层失败（验证节流/熔断路由而非网络）。</summary>
    private sealed class FailFactory : Swdm2.Steam.Web.IHttpClientFactory
    {
        public Result<HttpClient, SteamError> CreateClient()
            => Result<HttpClient, SteamError>.Fail(SteamError.InvalidConfiguration);
    }

    private sealed class StubConnectivityState : IConnectivityState
    {
        public IReadOnlyDictionary<EndpointKind, EndpointStatus> Current { get; set; }
            = new Dictionary<EndpointKind, EndpointStatus>();
#pragma warning disable CS0067 // 接口契约事件（测试不触发）
        public event EventHandler<IReadOnlyDictionary<EndpointKind, EndpointStatus>>? Changed;
#pragma warning restore CS0067
    }

    private sealed class RecordingThrottler : IThrottler
    {
        public List<string> Buckets { get; } = new();
        public Task AcquireAsync(string bucket, CancellationToken ct = default)
        {
            Buckets.Add(bucket);
            return Task.CompletedTask;
        }
    }

    private sealed class AlwaysOpenBreaker : ICircuitBreaker
    {
        public bool IsOpen(string bucket) => true;
        public void RecordSuccess(string bucket) { }
        public void RecordFailure(string bucket) { }
    }

    private sealed class RecordingBreaker : ICircuitBreaker
    {
        public List<string> Failures { get; } = new();
        public bool IsOpen(string bucket) => false;
        public void RecordSuccess(string bucket) { }
        public void RecordFailure(string bucket) => Failures.Add(bucket);
    }

    // ---- S0.2 错误映射 + 解析成功路径（raw B §三·8 口径：429→RateLimited / 403→Blocked / 200→解析）----

    /// <summary>429=RateLimited（1.x 学费口径；经注入后的客户端错误映射生效）。</summary>
    [WpfFact]
    public async Task TooManyRequests_Maps_To_RateLimited()
    {
        var state = StubState(EndpointKind.Community, Reachability.Direct);
        // SN-13/A2:错误映射用例=测试桩语义（throttler/breaker 显式 null:本用例断言
        // HTTP 状态码映射，不经节流/熔断管线；生产装配=AppHost.Shared* 见 MainShellVM)
        var source = new CommunityCommentSource(new StubFactory(HttpStatusCode.TooManyRequests, ""),
            connectivity: state,
            throttler: null,
            breaker: null);

        var result = await source.GetCommentsAsync(ItemId);

        Assert.False(result.IsOk);
        Assert.Equal(SteamError.RateLimited, result.Error);
    }

    /// <summary>403=Blocked（区域封锁口径）。</summary>
    [WpfFact]
    public async Task Forbidden_Maps_To_Blocked()
    {
        var state = StubState(EndpointKind.Community, Reachability.Direct);
        // SN-13/A2:测试桩语义显式 null（同 TooManyRequests_Maps_To_RateLimited)
        var source = new CommunityCommentSource(new StubFactory(HttpStatusCode.Forbidden, ""),
            connectivity: state,
            throttler: null,
            breaker: null);

        var result = await source.GetCommentsAsync(ItemId);

        Assert.False(result.IsOk);
        Assert.Equal(SteamError.Blocked, result.Error);
    }

    /// <summary>200=解析评论区（成功路径全链路：门放行→HTTP→解析→WorkshopComment）。</summary>
    [WpfFact]
    public async Task Ok_Response_Parses_Comments()
    {
        var state = StubState(EndpointKind.Community, Reachability.Direct);
        var html = """
            <div class="commentthread_comment" id="comment_123">
                <a class="commentthread_author_link" href="x"><bdi>Alice</bdi></a>
                <div data-timestamp="1735689600">some date</div>
                <div class="commentthread_comment_text">Nice mod!<br/>Second line</div>
            </div>
            """;
        // SN-13/A2:测试桩语义显式 null（同 TooManyRequests_Maps_To_RateLimited)
        var source = new CommunityCommentSource(new StubFactory(HttpStatusCode.OK, html),
            connectivity: state,
            throttler: null,
            breaker: null);

        var result = await source.GetCommentsAsync(ItemId);

        Assert.True(result.IsOk);
        var comments = result.Value!;
        Assert.Single(comments);
        Assert.Equal(123UL, comments[0].Id);
        Assert.Equal("Alice", comments[0].Author);
        Assert.Contains("Nice mod!", comments[0].Content);
        Assert.Contains("Second line", comments[0].Content);
    }

    /// <summary>工厂桩：脚本化 HTTP 响应（状态+正文）=错误映射/解析链路的输入。</summary>
    private sealed class StubFactory : Swdm2.Steam.Web.IHttpClientFactory
    {
        private readonly HttpStatusCode _status;
        private readonly string _body;

        public StubFactory(HttpStatusCode status, string body)
        {
            _status = status;
            _body = body;
        }

        public Result<HttpClient, SteamError> CreateClient()
            => Result<HttpClient, SteamError>.Ok(new HttpClient(new StubHandler(_status, _body)));
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _body;

        public StubHandler(HttpStatusCode status, string body)
        {
            _status = status;
            _body = body;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(new HttpResponseMessage(_status) { Content = new StringContent(_body) });
    }
}
