using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
using System.Text;
using Swdm2.Core.Caching;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.News;
using Swdm2.Steam.Resilience;
using Swdm2.Steam.Web;
using Xunit;

namespace Swdm2.Steam.Tests.News;

/// <summary>
/// SN-7 NewsClient 离线测试（ScriptedStub 同构十族）。
/// 全 [Theory]+InlineData（禁 MemberData/ClassData）；stub=自写回环变体（不动 Workshop 测试文件），
/// 支持「头即写/正文延迟」变体（body-read 超时专用，§8 学费：单发 body 挂起 85 分钟）。
/// 契约=<see cref="NewsError"/>（非 SteamError——core C1 真源）。
/// </summary>
[Trait("Category", "News")]
public class NewsClientTests
{
    // 载荷常量（主源 ISteamNews / store RSS 2.0；字段对齐 §5.1 诚实过滤规则）

    private const string PrimaryPayloadFull =
        @"{""appnews"":{""appid"":440,""newsitems"":["
        + @"{""gid"":""1234567890123456"",""title"":"" TF2 Update "",""url"":""https://www.teamfortress.com/updates/"",""author"":"" Valve "",""contents"":""<p>Update&nbsp;notes:</p>\n<p>Hello <b>world</b>&amp;goodbye</p>"",""date"":1759862400,""feedlabel"":"" Product Updates ""},"
        + @"{""gid"":""9876543210"",""title"":""Scream Fortress"",""url"":""https://www.teamfortress.com/scream/"",""author"":""Valve"",""contents"":""<p>Event live</p>"",""date"":1759948800,""feedlabel"":""Events""}]}}";

    private const string PrimaryPayloadMinimal =
        @"{""appnews"":{""appid"":440,""newsitems"":[{""gid"":""111"",""title"":""Minimal"",""date"":1759862400}]}}";

    private const string PrimaryPayloadEmpty =
        @"{""appnews"":{""appid"":440,""newsitems"":[]}}";

    /// <summary>1 坏 gid 条目 + 1 好条目 → 1。</summary>
    private const string PrimaryPayloadBadGid =
        @"{""appnews"":{""appid"":440,""newsitems"":[{""gid"":""   "",""title"":""NoGid"",""date"":1759862400},"
        + @"{""gid"":""777"",""title"":""Good"",""date"":1759862400}]}}";

    /// <summary>空标题条目 + 1 好条目 → 1。</summary>
    private const string PrimaryPayloadBadTitle =
        @"{""appnews"":{""appid"":440,""newsitems"":[{""gid"":""1"",""title"":""   "",""date"":1759862400},"
        + @"{""gid"":""777"",""title"":""Good"",""date"":1759862400}]}}";

    /// <summary>坏 unix 时间（0）条目 + 1 好条目 → 1。</summary>
    private const string PrimaryPayloadBadDate =
        @"{""appnews"":{""appid"":440,""newsitems"":[{""gid"":""1"",""title"":""NoDate"",""date"":0},"
        + @"{""gid"":""777"",""title"":""Good"",""date"":1759862400}]}}";

    /// <summary>全坏（gid/标题/时间各一）→ 0（Ok(空)，R-E/R-I）。</summary>
    private const string PrimaryPayloadAllBad =
        @"{""appnews"":{""appid"":440,""newsitems"":["
        + @"{""gid"":"""",""title""  :""A"",""date"":1759862400},"
        + @"{""gid"":""2"",""title"":""   "",""date"":1759862400},"
        + @"{""gid"":""3"",""title"":""C"",""date"":-5}]}}";

    /// <summary>store RSS 2.0 全字段载荷（2 条目：实体编码描述 + CDATA 描述）。</summary>
    private const string RssFullPayload = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<rss version=""2.0""><channel><title>Team Fortress 2 News</title><link>https://store.steampowered.com/news/app/440/</link><description>Official TF2 news</description>
<item><title>Patch Notes</title><link>https://steamcommunity.com/games/440/announcements/detail/123</link><guid>guid-123</guid><pubDate>Tue, 07 Oct 2025 12:00:00 GMT</pubDate><description>&lt;p&gt;Fixed &amp; improved&lt;/p&gt;&lt;br/&gt;More details</description></item>
<item><title>Maintenance</title><link>https://steamcommunity.com/games/440/announcements/detail/456</link><guid>guid-456</guid><pubDate>Wed, 08 Oct 2025 09:15:00 +0200</pubDate><description><![CDATA[<b>Scheduled</b> downtime]]></description></item>
</channel></rss>";

    private const string RssNoItems = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<rss version=""2.0""><channel><title>TF2 News</title><link>https://store.steampowered.com/news/app/440/</link><description>none</description></channel></rss>";

    private const string RssHtmlErrorPage = @"<html><body>Maintenance page</body></html>";

    private const string RssNotRssRoot = @"<feed><channel><item><title>X</title></item></channel></feed>";

    private const string RssMalformed = @"<rss version=""2.0""><channel><item><title>Unclosed";

    /// <summary>guid 缺失→link fallback；无 guid/link→丢弃；空标题→丢弃 → 仅 1 条。</summary>
    private const string RssFallbackGuidPayload = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<rss version=""2.0""><channel><title>Ch</title>
<item><title>NoGuid</title><link>https://steamcommunity.com/games/440/announcements/detail/789</link><pubDate>Thu, 09 Oct 2025 00:00:00 GMT</pubDate><description>desc</description></item>
<item><title>NoLinkNoGuid</title><pubDate>Thu, 09 Oct 2025 00:00:00 GMT</pubDate></item>
<item><title></title><link>https://x.example/y</link></item>
</channel></rss>";

    private const string PrimaryAsHtmlText = @"<html><body>not json</body></html>";

    // === 族 1：主源载荷映射（§5.1） ===

    [Theory]
    [InlineData(PrimaryPayloadFull)]
    public async Task PrimaryPayload_MapsAllFields(string payload)
    {
        using var stub = new ScriptedStub(req =>
            new StubResponse(HttpStatusCode.OK, payload));
        var client = BuildClient(stub);
        var result = await client.FetchAsync(BuildQuery(), CancellationToken.None);
        Assert.True(result.IsOk);
        var items = result.Value!;
        Assert.Equal(2, items.Count);
        var first = items[0];
        Assert.Equal("1234567890123456", first.Id.Value);
        Assert.Equal(440, first.AppId.Value);
        Assert.Equal("TF2 Update", first.Title);
        // 标签→空格 + 实体反转义 + 空白折叠（§5.4）
        Assert.Equal("Update notes: Hello world &goodbye", first.Summary);
        Assert.Equal("https://www.teamfortress.com/updates/", first.Url);
        Assert.Equal("Valve", first.Author);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1759862400).UtcDateTime, first.PublishedUtc);
        Assert.Equal("Product Updates", first.FeedLabel);
        Assert.Equal(NewsSource.SteamNews, first.Source);
        Assert.NotNull(first.Tags);
        Assert.Empty(first.Tags);
        Assert.Equal("Scream Fortress", items[1].Title);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1759948800).UtcDateTime, items[1].PublishedUtc);
    }

    [Theory]
    [InlineData(PrimaryPayloadMinimal)]
    public async Task PrimaryPayload_OptionalFieldsNullSafe(string payload)
    {
        using var stub = new ScriptedStub(req =>
            new StubResponse(HttpStatusCode.OK, payload));
        var client = BuildClient(stub);
        var result = await client.FetchAsync(BuildQuery(), CancellationToken.None);
        Assert.True(result.IsOk);
        var item = Assert.Single(result.Value!);
        Assert.Equal("111", item.Id.Value);
        Assert.Equal("Minimal", item.Title);
        Assert.Null(item.Url);
        Assert.Null(item.Author);
        Assert.Null(item.Summary);
        Assert.Null(item.FeedLabel);
        Assert.NotNull(item.PublishedUtc);
        Assert.Equal(NewsSource.SteamNews, item.Source);
    }

    // === 族 2：RSS 载荷映射（§5.2，经降级路径核实 store 语义） ===

    [Theory]
    [InlineData(RssFullPayload)]
    public async Task RssFallback_MapsItems_WithStoreSemantics(string payload)
    {
        using var stub = new ScriptedStub(req => req.IsRss
            ? new StubResponse(HttpStatusCode.OK, payload)
            : new StubResponse(HttpStatusCode.TooManyRequests, "{}"));
        var client = BuildClient(stub);
        var result = await client.FetchAsync(BuildQuery(), CancellationToken.None);
        Assert.True(result.IsOk);
        Assert.Equal(2, stub.RequestCount);
        var items = result.Value!;
        Assert.All(items, i => Assert.Equal(NewsSource.StoreRss, i.Source));
        Assert.All(items, i => Assert.Equal("Steam 商店", i.FeedLabel));
        Assert.All(items, i => Assert.Null(i.Author));
        Assert.Equal("Patch Notes", items[0].Title);
        Assert.Equal("guid-123", items[0].Id.Value);
        Assert.Equal("https://steamcommunity.com/games/440/announcements/detail/123", items[0].Url);
        Assert.Equal(new DateTime(2025, 10, 7, 12, 0, 0, DateTimeKind.Utc), items[0].PublishedUtc);
        Assert.Equal("Fixed & improved More details", items[0].Summary);
        Assert.Equal(new DateTime(2025, 10, 8, 7, 15, 0, DateTimeKind.Utc), items[1].PublishedUtc);
        Assert.Equal("Scheduled downtime", items[1].Summary);
    }

    [Theory]
    [InlineData(RssFullPayload)]
    public async Task RssPayload_Alone_ParsesItems(string payload)
    {
        using var stub = new ScriptedStub(req =>
            new StubResponse(HttpStatusCode.OK, payload));
        var client = BuildClient(stub);
        var result = await client.FetchAsync(BuildQuery(), CancellationToken.None);
        Assert.True(result.IsOk);
        Assert.Equal(2, result.Value!.Count);
    }

    // === 族 3：诚实过滤（gid 缺陷/空标题/坏 unix → 丢弃；全坏 → Ok(空)） ===

    [Theory]
    [InlineData(PrimaryPayloadBadGid, 1)]
    [InlineData(PrimaryPayloadBadTitle, 1)]
    [InlineData(PrimaryPayloadBadDate, 1)]
    [InlineData(PrimaryPayloadAllBad, 0)]
    [InlineData(PrimaryPayloadEmpty, 0)]
    public async Task PrimaryPayload_HonestFilter_DropsDefectiveItems(string payload, int expectedCount)
    {
        using var stub = new ScriptedStub(req =>
            new StubResponse(HttpStatusCode.OK, payload));
        var client = BuildClient(stub);
        var result = await client.FetchAsync(BuildQuery(), CancellationToken.None);
        Assert.True(result.IsOk);
        Assert.Equal(expectedCount, result.Value!.Count);
        Assert.Equal(1, stub.RequestCount); // 空不降级（R-E/R-I：确定性答案）
    }

    // === Query contract: maxlength=0 preserves source links; local parsing enforces size limits. ===

    [Theory]
    [InlineData(null, null, "appid=440&count=5&maxlength=0")]
    [InlineData("zh", null, "appid=440&count=5&maxlength=0&l=zh")]
    [InlineData("en", "tf2_blog", "appid=440&count=5&maxlength=0&l=en&feeds=tf2_blog")]
    [InlineData("  ", "  ", "appid=440&count=5&maxlength=0")] // 空白=省略
    public async Task QueryParameters_BuiltExplicitly(string? language, string? feeds, string expectedQuery)
    {
        using var stub = new ScriptedStub(req =>
            new StubResponse(HttpStatusCode.OK, PrimaryPayloadEmpty));
        var client = BuildClient(stub);
        await client.FetchAsync(BuildQuery(language: language, feeds: feeds), CancellationToken.None);
        Assert.Equal(1, stub.RequestCount);
        var pathAndQuery = stub.RequestLines[0].Split(' ')[1];
        Assert.EndsWith("/ISteamNews/GetNewsForApp/v2/", pathAndQuery.Substring(0, pathAndQuery.IndexOf('?')));
        Assert.Equal(expectedQuery, pathAndQuery.Substring(pathAndQuery.IndexOf('?') + 1));
    }

    [Fact]
    public async Task Full_Contents_Query_Preserves_Observed_Official_Workshop_Link_And_Paragraphs()
    {
        // Exact contiguous BBCode excerpt observed in the official CS2 2024-06-25
        // article (gid 5842939267303687589) during the 2026-11-24 investigation.
        // This is an offline response envelope around that recorded excerpt,
        // not a fresh online acceptance result or an archived full HTTP response.
        const string excerpt = "[*] Added community map [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3263935964]Pool Day[/url] to the Arms Race map pool[/list][i]Nuke[/i]\n[list][*] Fixed c4 stuck spots, holes in the world, and non-";
        string Payload(string contents) => System.Text.Json.JsonSerializer.Serialize(new
        {
            appnews = new { appid = 730, newsitems = new[] { new
            {
                gid = "5842939267303687589", title = "Release Notes for 6/25/2024", date = 1719355126,
                contents, feedname = "steam_community_announcements"
            } } }
        });
        using var stub = new ScriptedStub(request => new StubResponse(HttpStatusCode.OK,
            Payload(request.PathAndQuery.Contains("maxlength=0&", StringComparison.Ordinal)
                ? excerpt : "Added community map Pool Day to the Arms Race map pool Nuke")));
        var client = BuildClient(stub);
        var result = await client.FetchAsync(new NewsQuery
        {
            AppId = new AppId(730), Count = 1, EndDateUnixSeconds = 1719355127,
            Feeds = "steam_community_announcements"
        });
        Assert.True(result.IsOk);
        var item = Assert.Single(result.Value!);
        Assert.Equal("5842939267303687589", item.Id.Value);
        Assert.Equal(new AppId(730), item.AppId);
        Assert.Contains(new PublishedFileId(3263935964), item.RelatedModIds);
        Assert.Contains("Pool Day", item.Body!);
        Assert.Contains("\n\n", item.Body!);
        Assert.Contains("Nuke", item.Body!);
        Assert.DoesNotContain("[url", item.Body!);
        Assert.DoesNotContain("[url", item.Summary!);
        Assert.True(item.Summary!.Length <= 201);
        Assert.Equal(1, stub.RequestCount);
        Assert.Contains("maxlength=0&enddate=1719355127", stub.RequestLines[0]);
    }

    // === 族 5：query 校验（Count 越界 → InvalidConfiguration + 0 请求，不占节流/熔断） ===

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(51)]
    [InlineData(500)]
    public async Task QueryValidation_RejectsOutOfRangeCount(int count)
    {
        using var stub = new ScriptedStub(req =>
            new StubResponse(HttpStatusCode.OK, PrimaryPayloadFull));
        var client = BuildClient(stub);
        var result = await client.FetchAsync(BuildQuery(count: count), CancellationToken.None);
        Assert.False(result.IsOk);
        Assert.Equal(NewsError.InvalidConfiguration, result.Error);
        Assert.Equal(0, stub.RequestCount);
    }

    // === 族 6：降级矩阵（§5.1，12 行：真错误→RSS；确定/配置类→不降级） ===

    [Theory]
    [InlineData(429)]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(500)]
    [InlineData(502)]
    [InlineData(503)]
    public async Task FallbackMatrix_PrimaryError_FallsBackToRss(int status)
    {
        using var stub = new ScriptedStub(req => req.IsRss
            ? new StubResponse(HttpStatusCode.OK, RssFullPayload)
            : new StubResponse((HttpStatusCode)status, "{}"));
        var client = BuildClient(stub);
        var result = await client.FetchAsync(BuildQuery(), CancellationToken.None);
        Assert.True(result.IsOk);
        Assert.Equal(2, stub.RequestCount);
        Assert.All(result.Value!, i => Assert.Equal(NewsSource.StoreRss, i.Source));
    }

    [Theory]
    [InlineData(PrimaryAsHtmlText)]
    public async Task FallbackMatrix_NonJsonBody_FallsBackToRss(string primaryBody)
    {
        using var stub = new ScriptedStub(req => req.IsRss
            ? new StubResponse(HttpStatusCode.OK, RssFullPayload)
            : new StubResponse(HttpStatusCode.OK, primaryBody));
        var client = BuildClient(stub);
        var result = await client.FetchAsync(BuildQuery(), CancellationToken.None);
        Assert.True(result.IsOk);
        Assert.Equal(2, stub.RequestCount);
        Assert.All(result.Value!, i => Assert.Equal(NewsSource.StoreRss, i.Source));
    }

    [Theory]
    [InlineData(true)]
    public async Task FallbackMatrix_DroppedConnection_FallsBackToRss(bool _)
    {
        using var stub = new ScriptedStub(req => req.IsRss
            ? new StubResponse(HttpStatusCode.OK, RssFullPayload)
            : new StubResponse(HttpStatusCode.OK, "{}", DropConnection: true));
        var client = BuildClient(stub);
        var result = await client.FetchAsync(BuildQuery(), CancellationToken.None);
        Assert.True(result.IsOk);
        // 登线计数≠业务调用计数：SocketsHttpHandler 对被断开的幂等 GET 会自动重试
        // （DIAG14 裸 HttpClient 实测=1 次应用调用→4 次登线），ResiliencePipeline 每个
        // 源只执行一次动作（Throttler.cs:214-236 无重试），故应用层=主源1次+RSS1次。
        // 这里断言业务语义：恰好一次 RSS 请求 + 结果来自 RSS。
        var rssLines = stub.RequestLines.Where(l => l.Contains("/feeds/")).ToArray();
        Assert.Single(rssLines);
        Assert.All(result.Value!, i => Assert.Equal(NewsSource.StoreRss, i.Source));
    }

    [Theory]
    [InlineData(503, NewsError.BothSourcesFailed)]
    [InlineData(429, NewsError.BothSourcesFailed)]
    [InlineData(403, NewsError.BothSourcesFailed)]
    [InlineData(404, NewsError.BothSourcesFailed)]
    public async Task FallbackMatrix_SecondaryFailure_ReportsBothSourcesFailed(int rssStatus, NewsError expected)
    {
        using var stub = new ScriptedStub(req => req.IsRss
            ? new StubResponse((HttpStatusCode)rssStatus, "{}")
            : new StubResponse(HttpStatusCode.TooManyRequests, "{}"));
        var client = BuildClient(stub);
        var result = await client.FetchAsync(BuildQuery(), CancellationToken.None);
        Assert.False(result.IsOk);
        Assert.Equal(expected, result.Error);
        Assert.Equal(2, stub.RequestCount); // Both attempted sources failed; do not hide the primary outage.
    }

    [Theory]
    [InlineData(PrimaryPayloadEmpty)]
    public async Task FallbackMatrix_OkEmpty_DoesNotFallBack(string payload)
    {
        using var stub = new ScriptedStub(req => req.IsRss
            ? new StubResponse(HttpStatusCode.OK, RssFullPayload)
            : new StubResponse(HttpStatusCode.OK, payload));
        var client = BuildClient(stub);
        var result = await client.FetchAsync(BuildQuery(), CancellationToken.None);
        Assert.True(result.IsOk);
        Assert.Empty(result.Value!);
        Assert.Equal(1, stub.RequestCount); // 空是确定性答案，不降级
    }

    [Theory]
    [InlineData(true)]
    public async Task FallbackMatrix_Cancelled_DoesNotFallBack(bool _)
    {
        using var stub = new ScriptedStub(req => req.IsRss
            ? new StubResponse(HttpStatusCode.OK, RssFullPayload)
            : new StubResponse(HttpStatusCode.OK, PrimaryPayloadFull));
        var client = BuildClient(stub);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var result = await client.FetchAsync(BuildQuery(), cts.Token);
        Assert.False(result.IsOk);
        Assert.Equal(NewsError.Cancelled, result.Error);
        Assert.True(stub.RequestCount <= 1); // 用户意图不降级
    }

    [Theory]
    [InlineData(true)]
    public async Task FallbackMatrix_InvalidConfiguration_DoesNotFallBack(bool _)
    {
        using var stub = new ScriptedStub(req => req.IsRss
            ? new StubResponse(HttpStatusCode.OK, RssFullPayload)
            : new StubResponse(HttpStatusCode.OK, PrimaryPayloadFull));
        var newsBreaker = new FakeBreaker();
        var client = new NewsClient(new FailingFactory(), newsBreaker: newsBreaker,
            primaryEndpointOverride: _ => stub.Url + "ISteamNews/GetNewsForApp/v2/",
            rssEndpointBuilder: app => stub.Url + "feeds/news/app/" + app.Value.ToString(CultureInfo.InvariantCulture) + "/");
        var result = await client.FetchAsync(BuildQuery(), CancellationToken.None);
        Assert.False(result.IsOk);
        Assert.Equal(NewsError.InvalidConfiguration, result.Error);
        Assert.Equal(0, stub.RequestCount);
        // 对比 R-E：真错误经 pipeline 记录失败是设计语义（Empty 不是）
        Assert.Equal(1, newsBreaker.Failures.GetValueOrDefault(ThrottleBuckets.News));
    }

    [Fact]
    public async Task Cursor_Is_Sent_To_Primary_And_Cannot_Fall_Back_To_Latest_Rss()
    {
        using var stub = new ScriptedStub(_ => new StubResponse(HttpStatusCode.ServiceUnavailable, "{}"));
        var result = await BuildClient(stub).FetchAsync(BuildQuery() with { EndDateUnixSeconds = 1700000001 });
        Assert.False(result.IsOk);
        Assert.Equal(NewsError.Network, result.Error);
        Assert.Equal(1, stub.RequestCount);
        Assert.Contains("enddate=1700000001", stub.RequestLines[0]);
    }

    [Fact]
    public void Cache_Key_Includes_All_Query_Dimensions()
    {
        var query = BuildQuery();
        var keys = new[] { query, query with { Count = 50 }, query with { EndDateUnixSeconds = 123 },
            query with { Language = "schinese" }, query with { Feeds = "steam_community_announcements" } }
            .Select(q => q.CacheKey).ToArray();
        Assert.Equal(keys.Length, keys.Distinct().Count());
    }

    // === 族 7：桶名 + 双熔断独立（R-F/R-G：news 50ms 桶 + store 桶各自实例） ===

    [Theory]
    [InlineData(RssFullPayload)]
    public async Task BucketsAndBreakers_RecordIndependently(string rssPayload)
    {
        var throttler = new RecordingThrottler();
        var newsBreaker = new FakeBreaker();
        var rssBreaker = new FakeBreaker();
        using var stub = new ScriptedStub(req => req.IsRss
            ? new StubResponse(HttpStatusCode.OK, rssPayload)
            : new StubResponse(HttpStatusCode.TooManyRequests, "{}"));
        var client = BuildClient(stub, throttler: throttler,
            newsBreaker: newsBreaker, rssBreaker: rssBreaker);
        var result = await client.FetchAsync(BuildQuery(), CancellationToken.None);
        Assert.True(result.IsOk);
        Assert.Equal(new[] { ThrottleBuckets.News, ThrottleBuckets.Store }, throttler.Buckets);
        Assert.Equal(1, newsBreaker.Failures.GetValueOrDefault(ThrottleBuckets.News));
        Assert.Equal(0, newsBreaker.Failures.GetValueOrDefault(ThrottleBuckets.Store));
        Assert.Equal(0, newsBreaker.Successes.GetValueOrDefault(ThrottleBuckets.News));
        Assert.Equal(1, rssBreaker.Successes.GetValueOrDefault(ThrottleBuckets.Store));
        Assert.Equal(0, rssBreaker.Failures.GetValueOrDefault(ThrottleBuckets.News));
        // RSS 请求路径（§5.2 端点模板核实）
        Assert.Contains("/feeds/news/app/440/", stub.RequestLines[1].Split(' ')[1]);
    }

    [Theory]
    [InlineData(PrimaryPayloadEmpty)]
    public async Task EmptyPayload_DoesNotTripBreaker_RawCounts(string payload)
    {
        // R-E 守护：连续 Empty 不开 breaker（非错误语义 Fail 不得经 pipeline 传播污染计数）
        var newsBreaker = new FakeBreaker();
        using var stub = new ScriptedStub(req =>
            new StubResponse(HttpStatusCode.OK, payload));
        var client = BuildClient(stub, newsBreaker: newsBreaker);
        for (var i = 0; i < 3; i++)
        {
            var result = await client.FetchAsync(BuildQuery(), CancellationToken.None);
            Assert.True(result.IsOk);
            Assert.Empty(result.Value!);
        }
        Assert.Equal(3, stub.RequestCount);
        Assert.Equal(0, newsBreaker.Failures.GetValueOrDefault(ThrottleBuckets.News));
        Assert.Equal(3, newsBreaker.Successes.GetValueOrDefault(ThrottleBuckets.News));
        Assert.False(newsBreaker.IsOpen(ThrottleBuckets.News));
    }

    [Theory]
    [InlineData(PrimaryPayloadEmpty)]
    public async Task EmptyPayload_DoesNotTripRealBreaker_ThresholdOne(string payload)
    {
        // 真实 breaker 阈值 1：若 Empty 被记作失败，第 2 次将被 CircuitOpen 短路
        var newsBreaker = new CircuitBreaker(SystemTimeProvider.Instance, threshold: 1, cooldownMs: 30_000);
        using var stub = new ScriptedStub(req =>
            new StubResponse(HttpStatusCode.OK, payload));
        var client = BuildClient(stub, newsBreaker: newsBreaker);
        var first = await client.FetchAsync(BuildQuery(), CancellationToken.None);
        var second = await client.FetchAsync(BuildQuery(), CancellationToken.None);
        Assert.True(first.IsOk);
        Assert.True(second.IsOk); // 未被熔断短路
        Assert.Empty(second.Value!);
        Assert.Equal(2, stub.RequestCount);
    }

    // === 族 8：body-read 超时（§8 学费：单发 body 挂起 85 分钟；必须 <5s 完成） ===

    [Theory]
    [InlineData(PrimaryPayloadFull)]
    public async Task SlowBody_BodyReadTimeout_ElapsesUnderFiveSeconds(string payload)
    {
        using var stub = new ScriptedStub(req => req.IsRss
            ? new StubResponse(HttpStatusCode.OK, RssFullPayload)
            : new StubResponse(HttpStatusCode.OK, payload, BodyDelay: TimeSpan.FromMilliseconds(800)));
        var client = BuildClient(stub, bodyReadTimeout: TimeSpan.FromMilliseconds(300));
        var sw = Stopwatch.StartNew();
        var result = await client.FetchAsync(BuildQuery(), CancellationToken.None);
        sw.Stop();
        Assert.True(result.IsOk); // Timeout→降级 RSS 救回（§5.1：Timeout 是降级真错误）
        Assert.All(result.Value!, i => Assert.Equal(NewsSource.StoreRss, i.Source));
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(5), $"elapsed={sw.Elapsed}");
        Assert.Equal(2, stub.RequestCount);
    }

    // === 族 9：缓存（TTL=10min；失败不缓存；空=负缓存；键隔离） ===

    [Theory]
    [InlineData(PrimaryPayloadFull)]
    public async Task Cache_SameQuery_SecondCallHitsCache(string payload)
    {
        using var stub = new ScriptedStub(req =>
            new StubResponse(HttpStatusCode.OK, payload));
        var cache = new AsyncCache<string, NewsPage>();
        var client = BuildClient(stub, cache: cache);
        var query = BuildQuery();
        var first = await client.FetchAsync(query, CancellationToken.None);
        var second = await client.FetchAsync(query, CancellationToken.None);
        Assert.True(first.IsOk && second.IsOk);
        Assert.Equal(1, stub.RequestCount);
        Assert.Equal(first.Value!.Count, second.Value!.Count);
        // 出口深拷贝（C5）：两次结果结构性相等但不同引用
        Assert.NotSame(first.Value, second.Value);
    }

    [Theory]
    [InlineData(PrimaryPayloadFull)]
    public async Task Cache_DifferentAppId_IsolatedKeys(string payload)
    {
        using var stub = new ScriptedStub(req =>
            new StubResponse(HttpStatusCode.OK, payload));
        var cache = new AsyncCache<string, NewsPage>();
        var client = BuildClient(stub, cache: cache);
        await client.FetchAsync(BuildQuery(appId: 440), CancellationToken.None);
        await client.FetchAsync(BuildQuery(appId: 730), CancellationToken.None);
        Assert.Equal(2, stub.RequestCount);
    }

    [Theory]
    [InlineData(PrimaryPayloadFull)]
    public async Task Cache_FailureNotCached(string payload)
    {
        using var stub = new ScriptedStub(req => req.IsRss
            ? new StubResponse(HttpStatusCode.InternalServerError, "{}")
            : new StubResponse(HttpStatusCode.InternalServerError, payload));
        var cache = new AsyncCache<string, NewsPage>();
        var client = BuildClient(stub, cache: cache);
        for (var i = 0; i < 2; i++)
        {
            var result = await client.FetchAsync(BuildQuery(), CancellationToken.None);
            Assert.False(result.IsOk); // 缓存路径也走 Fail 契约（不抛异常）
            Assert.Equal(NewsError.BothSourcesFailed, result.Error);
        }
        Assert.Equal(4, stub.RequestCount); // 失败每次都击穿后端
    }

    [Theory]
    [InlineData(PrimaryPayloadEmpty)]
    public async Task Cache_EmptyList_CachedNegatively(string payload)
    {
        using var stub = new ScriptedStub(req =>
            new StubResponse(HttpStatusCode.OK, payload));
        var cache = new AsyncCache<string, NewsPage>();
        var client = BuildClient(stub, cache: cache);
        for (var i = 0; i < 2; i++)
        {
            var result = await client.FetchAsync(BuildQuery(), CancellationToken.None);
            Assert.True(result.IsOk);
            Assert.Empty(result.Value!);
        }
        Assert.Equal(1, stub.RequestCount); // 负缓存：空 10min 内不重复占配额
    }

    // === 族 10：边界纯函数表（R-H seam：MapError 全表 + ShouldFallBack 全表） ===

    [Theory]
    [InlineData(SteamError.None, NewsError.None)]
    [InlineData(SteamError.RateLimited, NewsError.RateLimited)]
    [InlineData(SteamError.Blocked, NewsError.Blocked)]
    [InlineData(SteamError.NotFound, NewsError.NotFound)]
    [InlineData(SteamError.AuthRequired, NewsError.Network)]
    [InlineData(SteamError.Network, NewsError.Network)]
    [InlineData(SteamError.Timeout, NewsError.Timeout)]
    [InlineData(SteamError.CircuitOpen, NewsError.RateLimited)] // R-H 临时映射 A（core 补 CircuitOpen 后改回）
    [InlineData(SteamError.Cancelled, NewsError.Cancelled)]
    [InlineData(SteamError.Deserialization, NewsError.Deserialization)]
    [InlineData(SteamError.InvalidConfiguration, NewsError.InvalidConfiguration)]
    [InlineData(SteamError.CorruptAsset, NewsError.Network)]
    [InlineData(SteamError.VersionCheck, NewsError.Network)]
    [InlineData(SteamError.InvalidChecksum, NewsError.Network)]
    public void MapError_Table(SteamError source, NewsError expected)
        => Assert.Equal(expected, NewsClient.MapError(source));

    [Theory]
    [InlineData(NewsError.RateLimited, true)]
    [InlineData(NewsError.Blocked, true)]
    [InlineData(NewsError.Timeout, true)]
    [InlineData(NewsError.Network, true)]
    [InlineData(NewsError.Deserialization, true)]
    [InlineData(NewsError.NotFound, true)]
    [InlineData(NewsError.Cancelled, false)]
    [InlineData(NewsError.InvalidConfiguration, false)]
    [InlineData(NewsError.Empty, false)]
    [InlineData(NewsError.None, false)]
    public void ShouldFallBack_Table(NewsError error, bool expected)
        => Assert.Equal(expected, NewsClient.ShouldFallBack(error));

    // === 构造助手 ===

    private static NewsQuery BuildQuery(int count = 5, int appId = 440, string? language = null, string? feeds = null)
        => new() { AppId = new AppId(appId), Count = count, Language = language, Feeds = feeds };

    private static NewsClient BuildClient(ScriptedStub stub,
        IAsyncCache<string, NewsPage>? cache = null,
        IThrottler? throttler = null,
        ICircuitBreaker? newsBreaker = null, ICircuitBreaker? rssBreaker = null,
        TimeSpan? bodyReadTimeout = null, TimeSpan? cacheTtl = null)
        => new(new StubFactory(stub), cache, throttler, newsBreaker, rssBreaker,
            timeout: TimeSpan.FromSeconds(5),
            bodyReadTimeout: bodyReadTimeout,
            cacheTtl: cacheTtl,
            primaryEndpointOverride: _ => stub.Url + "ISteamNews/GetNewsForApp/v2/",
            rssEndpointBuilder: app => stub.Url + "feeds/news/app/"
                + app.Value.ToString(CultureInfo.InvariantCulture) + "/");

    // === 自写 ScriptedStub（回环 TCP + per-request 脚本；支持头即写/正文延迟与断连） ===

    private sealed class StubFactory : Swdm2.Steam.Web.IHttpClientFactory
    {
        private readonly ScriptedStub _stub;

        public StubFactory(ScriptedStub stub) => _stub = stub;

        public Result<HttpClient, SteamError> CreateClient()
            => Result<HttpClient, SteamError>.Ok(
                new HttpClient(new HttpClientHandler { UseProxy = false }, disposeHandler: true));
    }

    private sealed class FailingFactory : Swdm2.Steam.Web.IHttpClientFactory
    {
        public Result<HttpClient, SteamError> CreateClient()
            => Result<HttpClient, SteamError>.Fail(SteamError.InvalidConfiguration);
    }

    private sealed class RecordingThrottler : IThrottler
    {
        public List<string> Buckets { get; } = new();

        public Task AcquireAsync(string bucket, CancellationToken ct = default)
        {
            lock (Buckets) Buckets.Add(bucket);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeBreaker : ICircuitBreaker
    {
        public Dictionary<string, int> Successes { get; } = new();
        public Dictionary<string, int> Failures { get; } = new();
        public bool ForceOpen { get; set; }

        public bool IsOpen(string bucket) => ForceOpen;

        public void RecordSuccess(string bucket)
            => Successes[bucket] = Successes.GetValueOrDefault(bucket) + 1;

        public void RecordFailure(string bucket)
            => Failures[bucket] = Failures.GetValueOrDefault(bucket) + 1;
    }

    private sealed record StubResponse(HttpStatusCode Status, string Body,
        bool DropConnection = false, TimeSpan? BodyDelay = null);

    private sealed class StubRequest
    {
        public string Raw { get; }
        public string Method { get; }
        public string PathAndQuery { get; }
        public bool IsRss => PathAndQuery.Contains("/feeds/", StringComparison.OrdinalIgnoreCase);

        private StubRequest(string raw, string method, string pathAndQuery)
        {
            Raw = raw;
            Method = method;
            PathAndQuery = pathAndQuery;
        }

        public static StubRequest Parse(string? requestLine)
        {
            var raw = requestLine ?? string.Empty;
            var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var method = parts.Length > 0 ? parts[0] : "GET";
            var path = parts.Length > 1 ? parts[1] : "/";
            return new StubRequest(raw, method, path);
        }
    }

    /// <summary>
    /// 回环 HTTP/1.1 脚本 stub：头即写（可选正文延迟=body-read 超时专用，§8 学费）；
    /// DropConnection=模拟连接中断（HttpRequestException→Network）。
    /// </summary>
    private sealed class ScriptedStub : IDisposable
    {
        private readonly Func<StubRequest, StubResponse> _script;
        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _loop;
        private readonly ConcurrentQueue<string> _requestLines = new();
        private int _requestCount;

        public ScriptedStub(Func<StubRequest, StubResponse> script)
        {
            _script = script;
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            var endpoint = (IPEndPoint)_listener.LocalEndpoint;
            Url = $"http://{endpoint.Address}:{endpoint.Port}/";
            _loop = Task.Run(AcceptLoopAsync);
        }

        public string Url { get; }

        public int RequestCount => Volatile.Read(ref _requestCount);

        public string[] RequestLines => _requestLines.ToArray();

        private async Task AcceptLoopAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync(_cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) { return; }
                catch (SocketException) { return; }
                _ = HandleAsync(client);
            }
        }

        private async Task HandleAsync(TcpClient client)
        {
            try
            {
                using (client)
                using (var stream = client.GetStream())
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    var requestLine = await reader.ReadLineAsync(_cts.Token).ConfigureAwait(false);
                    Interlocked.Increment(ref _requestCount);
                    _requestLines.Enqueue(requestLine ?? string.Empty);
                    var contentLength = 0;
                    string? headerLine;
                    while (!string.IsNullOrEmpty(
                        headerLine = await reader.ReadLineAsync(_cts.Token).ConfigureAwait(false)))
                    {
                        if (headerLine.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                            contentLength = int.Parse(headerLine.Substring(15).Trim(), CultureInfo.InvariantCulture);
                    }
                    if (contentLength > 0)
                    {
                        var body = new byte[contentLength];
                        var read = 0;
                        while (read < contentLength)
                        {
                            var n = await stream.ReadAsync(body.AsMemory(read), _cts.Token).ConfigureAwait(false);
                            if (n == 0) break;
                            read += n;
                        }
                    }

                    var response = _script(StubRequest.Parse(requestLine));
                    if (response.DropConnection)
                        return; // 中断：不写任何响应 → 客户端 HttpRequestException
                    var request = StubRequest.Parse(requestLine);
                    var bodyBytes = Encoding.UTF8.GetBytes(response.Body);
                    var headerText = "HTTP/1.1 " + (int)response.Status + " " + response.Status + "\r\n" +
                        "Content-Type: " + (request.IsRss ? "application/rss+xml" : "application/json") + "\r\n" +
                        "Content-Length: " + bodyBytes.Length.ToString(CultureInfo.InvariantCulture) + "\r\n" +
                        "Connection: close\r\n\r\n";
                    await stream.WriteAsync(Encoding.UTF8.GetBytes(headerText), _cts.Token).ConfigureAwait(false);
                    await stream.FlushAsync(_cts.Token).ConfigureAwait(false);
                    if (response.BodyDelay is { } delay)
                        await Task.Delay(delay, _cts.Token).ConfigureAwait(false); // 头已写、正文慢（§8 学费情景）
                    await stream.WriteAsync(bodyBytes, _cts.Token).ConfigureAwait(false);
                    await stream.FlushAsync(_cts.Token).ConfigureAwait(false);
                    await Task.Delay(30).ConfigureAwait(false); // 给客户端读取留窗，降 RST 风险
                }
            }
            catch (OperationCanceledException) { }
            catch (IOException) { }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
        }

        public void Dispose()
        {
            _cts.Cancel();
            _listener.Stop();
            try { _loop.Wait(2000); } catch (AggregateException) { }
            _cts.Dispose();
        }
    }
}
