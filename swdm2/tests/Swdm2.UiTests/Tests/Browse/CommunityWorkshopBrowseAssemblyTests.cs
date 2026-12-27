using System.Collections.Generic;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Swdm2.App.Games;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Resilience;
using Swdm2.Steam.Web;
using Swdm2.Steam.Workshop;
using Xunit;

// 注意：IHttpClientFactory 一律全限定 Swdm2.Steam.Web.IHttpClientFactory
// （System.Net.Http.IHttpClientFactory 同名，using Swdm2.Steam.Web 会致 CS0104）

namespace Swdm2.UiTests.Tests.Browse;

/// <summary>
/// A2 sysfeat browse 装配守护+哨兵契约测（sysfeat 2.1；改动面①+④①）。
/// 被测=MainShellViewModel.CreateCommunityBrowseSource / ResolveBrowseAppId
/// （LoadBrowseRealAsync 的 source/app 来源，唯一生产装配点）。
///
/// 旧装配（只传 factory）的静默失效及其消除证据：
/// - breaker null=ResiliencePipeline 永不熔断（Throttler.cs:222-228「breaker is not null」
///   短路=熔断恒通根因）、throttler null=AcquireAsync 永不调用（无节流）；
/// - 装配守护=反射读 CommunityWorkshopBrowseSource 私有字段 _throttler/_breaker
///   非空且=传入实例（运行期实例级断言，非仅编译期类型非 null);
/// - 真实场景（captain 附加条款①):开态熔断器下 FetchAsync 直 CircuitOpen
///   **且 0 HTTP**（ThrowingFactory 被调即抛=测试显式失败）；
/// - 节流/熔断按类契约生效=失败路由经 ThrottleBuckets.CommunityBrowse 桶
///   （RecordingThrottler/RecordingBreaker 记录到同一桶）。
///
/// SN-W1①哨兵（ResolveBrowseAppId,LoadBrowseRealAsync 兜底提取=可测契约）：
/// Current=null（未配置）或 AppId&lt;=0（ReadConfigured 不出 Current 的边界形态，
/// 经反射注入）两形态均落 AppId(550) 不抛；绑定 4000 用绑定值。
///
/// 说明：CommunityWorkshopBrowseSource 无 connectivity 门参数（蒸汽域契约，S0.2
/// 可达门=CommunityPageSource/CommunityCommentSource 三个客户端，已有 Unreachable
/// 场景断言=CommunityCommentSourceTests L26-50);browse 侧的「断链不再恒通」=
/// 熔断器开态拦截（本测试 Open_Breaker_Blocks_Fetch_Without_Http）。
/// </summary>
public sealed class CommunityWorkshopBrowseAssemblyTests
{
    private static readonly AppId SentinelAppId = new(550);

    // ---- 装配守护（改动面①:注入实例级断言）----

    /// <summary>
    /// CreateCommunityBrowseSource 装配=throttler/breaker 私有字段=传入实例
    /// （_cache 保持 null=S1.3 分区缓存批次统一接的故意决策，见 helper 注释）。
    /// </summary>
    [WpfFact]
    public void Assembly_Wires_Throttler_And_Breaker_Instances()
    {
        var throttler = new RecordingThrottler();
        var breaker = new RecordingBreaker();

        var source = MainShellViewModel.CreateCommunityBrowseSource(
            new ThrowingFactory(), throttler, breaker);

        Assert.Same(throttler, Field(source, "_throttler"));
        Assert.Same(breaker, Field(source, "_breaker"));
        // S1.3:cache 故意 null（core C6/S1.3 分区缓存批次统一接，本批不引）
        Assert.Null(Field(source, "_cache"));
    }

    /// <summary>旧装配 breaker=null=永不熔断；装配后开态=CircuitOpen 且 0 HTTP。</summary>
    [WpfFact]
    public async Task Open_Breaker_Blocks_Fetch_Without_Http()
    {
        var source = MainShellViewModel.CreateCommunityBrowseSource(
            new ThrowingFactory(), new RecordingThrottler(), new AlwaysOpenBreaker());

        // ThrowingFactory.CreateClient() 被调即抛：若 0 请求契约被越过，测试显式失败
        var result = await source.FetchAsync(new WorkshopBrowseQuery(SearchText: "550"));

        Assert.False(result.IsOk);
        Assert.Equal(SteamError.CircuitOpen, result.Error);
    }

    /// <summary>失败经 ThrottleBuckets.CommunityBrowse 桶路由（节流/熔断按类契约生效）。</summary>
    [WpfFact]
    public async Task Failure_Routes_Through_Community_Browse_Bucket()
    {
        var throttler = new RecordingThrottler();
        var breaker = new RecordingBreaker();
        var source = MainShellViewModel.CreateCommunityBrowseSource(
            new FailFactory(), throttler, breaker);

        // FailFactory=HTTP 层失败 Result（InvalidConfiguration），验证路由而非常规成功
        var result = await source.FetchAsync(new WorkshopBrowseQuery(SearchText: "550"));

        Assert.False(result.IsOk);
        Assert.Contains(ThrottleBuckets.CommunityBrowse, throttler.Buckets);
        Assert.Contains(ThrottleBuckets.CommunityBrowse, breaker.Failures);
    }

    // ---- SN-W1① 哨兵契约（改动面④①:Current=null/AppId=0 两形态落哨兵不抛）----

    /// <summary>Current=null（未配置/启动未 Load）=哨兵 AppId(550)。</summary>
    [WpfFact]
    public void ResolveBrowseAppId_Unconfigured_Falls_To_Sentinel()
    {
        var app = MainShellViewModel.ResolveBrowseAppId(new DefaultGameService());

        Assert.Equal(SentinelAppId, app);
    }

    /// <summary>Current.AppId=0（ReadConfigured 不出 Current 的边界形态，反射注入）=哨兵。</summary>
    [WpfFact]
    public void ResolveBrowseAppId_AppId_Zero_Falls_To_Sentinel()
    {
        var svc = new DefaultGameService();
        SetCurrent(svc, new BoundGame(0, "未绑定边界形态", null));

        var app = MainShellViewModel.ResolveBrowseAppId(svc);

        Assert.Equal(SentinelAppId, app);
    }

    /// <summary>Current=绑定 4000(Garry's Mod)=用绑定 appId（哨兵不越位）。</summary>
    [WpfFact]
    public void ResolveBrowseAppId_Bound_Game_Uses_Bound_AppId()
    {
        var svc = new DefaultGameService();
        SetCurrent(svc, new BoundGame(4000, "Garry's Mod", null));

        var app = MainShellViewModel.ResolveBrowseAppId(svc);

        Assert.Equal(new AppId(4000), app);
    }

    // ---- 工具 ----

    private static object? Field(object target, string name)
        => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
            ?.GetValue(target);

    private static void SetCurrent(DefaultGameService svc, BoundGame game)
        => typeof(DefaultGameService).GetProperty(nameof(DefaultGameService.Current))!
            .SetMethod!.Invoke(svc, new object?[] { game });

    // ---- 桩（口径=CommunityCommentSourceTests 同名桩：被调即抛/失败 Result/记录桶）----

    /// <summary>工厂桩：被调即抛=「不应发出 HTTP 请求」门被越过时测试显式失败。</summary>
    private sealed class ThrowingFactory : Swdm2.Steam.Web.IHttpClientFactory
    {
        public Result<HttpClient, SteamError> CreateClient()
            => throw new InvalidOperationException("熔断开态下不应创建 HttpClient（0 请求契约）");
    }

    /// <summary>工厂桩：返回失败 Result=模拟 HTTP 层失败（验证节流/熔断路由而非网络）。</summary>
    private sealed class FailFactory : Swdm2.Steam.Web.IHttpClientFactory
    {
        public Result<HttpClient, SteamError> CreateClient()
            => Result<HttpClient, SteamError>.Fail(SteamError.InvalidConfiguration);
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
}
