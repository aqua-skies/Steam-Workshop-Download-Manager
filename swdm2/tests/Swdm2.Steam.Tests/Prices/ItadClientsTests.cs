// SN-9 ITAD 通道测试：ItadHttp 状态映射 + LookupClient（uuid 解析/R-A 异常信道/缓存）
// + PriceClient（overview 解析/R-C 货币回退/请求对齐/history 两形态）。
// 桩：StubHttpMessageHandler（计数+canned body）；FakeTimeProvider。
using System.Text;
using Swdm2.Core.Caching;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Prices;
using Swdm2.Steam.Resilience;
using Swdm2.Steam.Tests.Resilience;
using Xunit;

namespace Swdm2.Steam.Tests.Prices;

public class ItadClientsTests
{
    [Theory]
    [InlineData("H")]
    [InlineData("N")]
    [InlineData("S")]
    [InlineData("future")]
    public async Task Overview_Preserves_Explicit_Regular_And_Raw_Flag(string flag)
    {
        var body = OverviewBody.Replace("\"cut\":50", "\"regular\":{\"amount\":\"75.25\",\"currency\":\"USD\"},\"flag\":\"" + flag + "\",\"cut\":50");
        var handler = new StubHttpMessageHandler(); handler.EnqueueOk(body);
        using var http = new HttpClient(handler);
        var client = new ItadPriceClient(http, BaseUrl, null, UnlimitedGate(), null, new FakeTimeProvider());
        var pack = Assert.Single((await client.GetOverviewAsync(new[] { "uuid-1" })).Value!);
        Assert.Equal(new Money(75.25m, "USD"), pack.Context.RegularPrice);
        Assert.Equal(flag, pack.Context.DealFlag);
        Assert.Equal(new Money(36m, "CNY"), pack.Snapshot.Current);
    }

    [Fact]
    public async Task Overview_Missing_Regular_And_Flag_Are_Unknown_Despite_Cut()
    {
        var handler = new StubHttpMessageHandler(); handler.EnqueueOk(OverviewBody);
        using var http = new HttpClient(handler);
        var client = new ItadPriceClient(http, BaseUrl, null, UnlimitedGate(), null, new FakeTimeProvider());
        var pack = Assert.Single((await client.GetOverviewAsync(new[] { "uuid-1" })).Value!);
        Assert.Equal(50, pack.Context.CutPercent);
        Assert.Null(pack.Context.RegularPrice); Assert.Null(pack.Context.DealFlag);
    }

    [Fact]
    public async Task Selected_Country_Is_Sent_To_Overview_And_History_Without_Currency_Conversion_Or_Region_Fallback()
    {
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk(OverviewUsdBody);
        handler.EnqueueOk("[]");
        using var http = new HttpClient(handler);
        var client = new ItadPriceClient(http, BaseUrl, null, UnlimitedGate(), null, new FakeTimeProvider(),
            country: " jp ", preferredCurrency: "JPY");
        var overview = await client.GetOverviewAsync(new[] { "uuid-1" });
        Assert.True(overview.IsOk);
        var pack = Assert.Single(overview.Value!);
        Assert.Equal("JP", pack.Context.RequestedCountry); Assert.Equal("JP", pack.Context.EffectiveCountry);
        Assert.Equal("JPY", pack.Context.PreferredCurrency); Assert.Equal("USD", pack.Context.EffectiveCurrency);
        Assert.False(pack.Context.CurrencyFallback);
        Assert.Equal("USD", pack.Snapshot.Current!.Currency); Assert.Equal(4.99m, pack.Snapshot.Current.Amount);
        Assert.Equal(1, handler.CallCount); // Mismatch never silently changes an explicit region.
        var history = await client.GetHistoryAsync("uuid-1", DateTimeOffset.UtcNow.AddDays(-1));
        Assert.True(history.IsOk); Assert.Equal(2, handler.CallCount);
        foreach (var request in handler.Requests)
        {
            Assert.Contains("country=JP", request.RequestUri!.Query);
            Assert.DoesNotContain("currency=", request.RequestUri.Query);
        }
    }
    [Fact]
    public async Task Default_Fallback_Keeps_Requested_Region_And_Preference_Separate_From_Actual()
    {
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk(OverviewUsdBody); handler.EnqueueOk(OverviewUsdBody);
        using var http = new HttpClient(handler);
        var client = new ItadPriceClient(http, BaseUrl, null, UnlimitedGate(), null, new FakeTimeProvider());
        var result = await client.GetOverviewAsync(new[] { "uuid-1" });
        var pack = Assert.Single(result.Value!);
        Assert.Equal("CN", pack.Context.RequestedCountry); Assert.Equal("CNY", pack.Context.PreferredCurrency);
        Assert.Equal("US", pack.Context.EffectiveCountry); Assert.Equal("USD", pack.Context.EffectiveCurrency);
        Assert.True(pack.Context.CurrencyFallback);
    }
    private const string BaseUrl = "https://api.isthereanydeal.com/";

    private static TokenBucketRateGate UnlimitedGate() =>
        new(new FakeTimeProvider(), capacity: 1000, refillInterval: TimeSpan.FromSeconds(1));

    private const string OverviewBody = @"{""prices"":[{""id"":""uuid-1"",""current"":{""shop"":{""id"":61,""name"":""Steam""},""price"":{""amount"":""36.00"",""amountInt"":3600,""currency"":""CNY""},""cut"":50,""url"":""https://store.steampowered.com/app/4000/"",""timestamp"":""2026-10-01T12:00:00+02:00""},""lowest"":{""price"":{""amount"":""18.00"",""amountInt"":1800,""currency"":""CNY""}}}]}";

    private const string OverviewUsdBody = @"{""prices"":[{""id"":""uuid-1"",""current"":{""shop"":{""id"":61,""name"":""Steam""},""price"":{""amount"":""4.99"",""amountInt"":499,""currency"":""USD""},""cut"":50,""url"":""https://store.steampowered.com/app/4000/"",""timestamp"":""2026-10-01T12:00:00+02:00""},""lowest"":{""price"":{""amount"":""2.49"",""amountInt"":249,""currency"":""USD""}}}]}";

    [Fact]
    public async Task ItadHttp_200读取响应体()
    {
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk("{\"ok\":true}");
        using var http = new HttpClient(handler);

        var result = await ItadHttp.SendAsync(http, BaseUrl, "/games/overview/v2", isPost: true, "[]", "country=CN", null, UnlimitedGate(), CancellationToken.None);
        Assert.True(result.IsOk);
        Assert.Equal("{\"ok\":true}", result.Value!.Body);
    }

    [Fact]
    public async Task ItadHttp_key以头发送且不落body()
    {
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk("[]");
        using var http = new HttpClient(handler);
        var keySource = new ItadKeyFileSource(Path.GetTempFileName());

        await ItadHttp.SendAsync(http, BaseUrl, "/lookup/id/shop/61/v1", isPost: true, "[\"app/4000\"]", null, keySource, UnlimitedGate(), CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://api.isthereanydeal.com/lookup/id/shop/61/v1", request.RequestUri!.ToString());
        Assert.DoesNotContain("ITAD", handler.RequestBodies[0]);
    }

    [Theory]
    [InlineData(403, PriceError.KeyNotConfigured)]
    [InlineData(404, PriceError.NotFound)]
    [InlineData(500, PriceError.Network)]
    [InlineData(503, PriceError.Network)]
    public async Task ItadHttp_错误状态码映射(int statusCode, PriceError expected)
    {
        var handler = new StubHttpMessageHandler();
        handler.Enqueue(statusCode, "{}");
        using var http = new HttpClient(handler);

        var result = await ItadHttp.SendAsync(http, BaseUrl, "/x", isPost: false, null, null, null, UnlimitedGate(), CancellationToken.None);
        Assert.False(result.IsOk);
        Assert.Equal(expected, result.Error);
    }

    [Fact]
    public async Task ItadHttp_429映射RateLimited并暂停限流门()
    {
        var handler = new StubHttpMessageHandler();
        handler.Enqueue(429, "{}");
        using var http = new HttpClient(handler);
        var gate = UnlimitedGate();

        var result = await ItadHttp.SendAsync(http, BaseUrl, "/x", isPost: false, null, null, null, gate, CancellationToken.None);
        Assert.Equal(PriceError.RateLimited, result.Error);

        // Retry-After（头缺失默认 5s）已通知 gate：后续请求被门挡住，不再发包。
        var blocked = await gate.AcquireAsync();
        Assert.False(blocked.IsOk);
    }

    [Fact]
    public async Task ItadHttp_限流门拒绝时不发包()
    {
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk("[]");
        using var http = new HttpClient(handler);
        var gate = UnlimitedGate();
        gate.NotifyRateLimited(retryAfterSeconds: 60);

        var result = await ItadHttp.SendAsync(http, BaseUrl, "/x", isPost: false, null, null, null, gate, CancellationToken.None);
        Assert.Equal(PriceError.RateLimited, result.Error);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task ItadHttp_取消返回Cancelled()
    {
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk("[]");
        using var http = new HttpClient(handler);

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var result = await ItadHttp.SendAsync(http, BaseUrl, "/x", isPost: false, null, null, null, UnlimitedGate(), cts.Token);
        Assert.Equal(PriceError.Cancelled, result.Error);
    }

    [Fact]
    public async Task Lookup_正常uuid解析()
    {
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk("{\"app/4000\":\"uuid-abc\"}");
        var lookup = new ItadLookupClient(new HttpClient(handler), BaseUrl, null, UnlimitedGate(), null, new AsyncCache<string, string>());

        var result = await lookup.ResolveUuidAsync(new AppId(4000));
        Assert.True(result.IsOk);
        Assert.Equal("uuid-abc", result.Value);

        Assert.Equal("[\"app/4000\"]", handler.RequestBodies[0]);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task Lookup_空位与缺失都映射NotFound()
    {
        var handler1 = new StubHttpMessageHandler();
        handler1.EnqueueOk("{\"app/4000\":null}");
        var lookup1 = new ItadLookupClient(new HttpClient(handler1), BaseUrl, null, UnlimitedGate(), null, new AsyncCache<string, string>());
        Assert.Equal(PriceError.NotFound, (await lookup1.ResolveUuidAsync(new AppId(4000))).Error);

        var handler2 = new StubHttpMessageHandler();
        handler2.EnqueueOk("{}");
        var lookup2 = new ItadLookupClient(new HttpClient(handler2), BaseUrl, null, UnlimitedGate(), null, new AsyncCache<string, string>());
        Assert.Equal(PriceError.NotFound, (await lookup2.ResolveUuidAsync(new AppId(4001))).Error);
    }

    [Fact]
    public async Task Lookup_失败不缓存_每次都打网络()
    {
        // R-A：core IAsyncCache 只缓存成功值；失败经 PriceCacheFactoryException 抛出传播，core 不缓存。
        var handler = new StubHttpMessageHandler();
        handler.Enqueue(500, "{}");
        handler.Enqueue(500, "{}");
        var lookup = new ItadLookupClient(new HttpClient(handler), BaseUrl, null, UnlimitedGate(), null, new AsyncCache<string, string>());

        var first = await lookup.ResolveUuidAsync(new AppId(4000));
        var second = await lookup.ResolveUuidAsync(new AppId(4000));
        Assert.Equal(PriceError.Network, first.Error);
        Assert.Equal(PriceError.Network, second.Error);
        Assert.Equal(2, handler.CallCount);
    }

    [Fact]
    public async Task Lookup_Uses_Requested_Shop_Id_Regardless_Of_Response_Order()
    {
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk("{\"app/550\":\"other-game\",\"app/4000\":\"requested-game\"}");
        var lookup = new ItadLookupClient(new HttpClient(handler), BaseUrl, null, UnlimitedGate(), null, new AsyncCache<string, string>());
        Assert.Equal("requested-game", (await lookup.ResolveUuidAsync(new AppId(4000))).Value);
        handler.EnqueueOk("{\"app/550\":\"other-game\"}");
        Assert.Equal(PriceError.NotFound, (await lookup.ResolveUuidAsync(new AppId(4001))).Error);
    }

    [Theory]
    [InlineData("[\"uuid\"]")]
    [InlineData("null")]
    [InlineData("{\"app/4000\":123}")]
    [InlineData("{\"app/4000\":{}}")]
    public async Task Lookup_Invalid_Response_Is_Not_Cached(string body)
    {
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk(body);
        handler.EnqueueOk("{\"app/4000\":\"recovered-game\"}");
        var lookup = new ItadLookupClient(new HttpClient(handler), BaseUrl, null, UnlimitedGate(), null, new AsyncCache<string, string>());
        Assert.Equal(PriceError.Deserialization, (await lookup.ResolveUuidAsync(new AppId(4000))).Error);
        Assert.Equal("recovered-game", (await lookup.ResolveUuidAsync(new AppId(4000))).Value);
        Assert.Equal(2, handler.CallCount);
    }

    [Fact]
    public async Task Lookup_成功uuid七日缓存命中()
    {
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk("{\"app/4000\":\"uuid-xyz\"}");
        var lookup = new ItadLookupClient(new HttpClient(handler), BaseUrl, null, UnlimitedGate(), null, new AsyncCache<string, string>());

        await lookup.ResolveUuidAsync(new AppId(4000));
        var second = await lookup.ResolveUuidAsync(new AppId(4000));

        Assert.True(second.IsOk);
        Assert.Equal("uuid-xyz", second.Value);
        Assert.Equal(1, handler.CallCount); // 第二次走 core 缓存
    }

    [Fact]
    public async Task Overview_当前价与史低映射()
    {
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk(OverviewBody);
        var client = new ItadPriceClient(new HttpClient(handler), BaseUrl, null, UnlimitedGate(), null, new FakeTimeProvider());

        var result = await client.GetOverviewAsync(new[] { "uuid-1" });
        Assert.True(result.IsOk);

        var pack = Assert.Single(result.Value!);
        Assert.Equal("uuid-1", pack.Id);
        Assert.Equal(36m, pack.Snapshot.Current!.Amount);
        Assert.Equal("CNY", pack.Snapshot.Current.Currency);
        Assert.Equal(18m, pack.Snapshot.HistoricalLow!.Amount);
        Assert.True(pack.Snapshot.IsAuthoritative);
        Assert.Equal(new DateTimeOffset(2026, 10, 1, 10, 0, 0, TimeSpan.Zero), pack.Snapshot.FetchedAt);

        Assert.Equal("Steam", pack.Context.ShopName);
        Assert.Equal(50, pack.Context.CutPercent);
        Assert.Equal(new Uri("https://store.steampowered.com/app/4000/"), pack.Context.Url);
        Assert.Equal("CNY", pack.Context.EffectiveCurrency);
        Assert.False(pack.Context.CurrencyFallback);
    }

    [Fact]
    public async Task Overview_无时间戳时用当前UTC()
    {
        var body = @"{""prices"":[{""id"":""u"",""current"":{""price"":{""amountInt"":100,""currency"":""CNY""}}}]}";
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk(body);
        var time = new FakeTimeProvider();
        var client = new ItadPriceClient(new HttpClient(handler), BaseUrl, null, UnlimitedGate(), null, time);

        var result = await client.GetOverviewAsync(new[] { "u" });
        var pack = Assert.Single(result.Value!);
        Assert.Equal(new DateTimeOffset(time.UtcNow, TimeSpan.Zero), pack.Snapshot.FetchedAt);
    }

    [Fact]
    public async Task Overview_币种不符回退US并消耗双请求()
    {
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk(OverviewUsdBody); // 首请求 country=CN 期 CNY，实得 USD
        handler.EnqueueOk(OverviewUsdBody); // 回退 country=US
        var client = new ItadPriceClient(new HttpClient(handler), BaseUrl, null, UnlimitedGate(), null, new FakeTimeProvider());

        var result = await client.GetOverviewAsync(new[] { "uuid-1" });
        Assert.True(result.IsOk);
        Assert.Equal(2, handler.CallCount); // R-C：回退消耗一个令牌（第二次请求）

        var pack = Assert.Single(result.Value!);
        Assert.True(pack.Context.CurrencyFallback);
        Assert.Equal("US", pack.Context.EffectiveCountry);
        Assert.Equal("USD", pack.Context.EffectiveCurrency);
        Assert.Equal("[\"uuid-1\"]", handler.RequestBodies[0]); // body 两次都是 uuid 裸数组
        Assert.Equal("[\"uuid-1\"]", handler.RequestBodies[1]);
        Assert.Contains("country=US", handler.Requests[1].RequestUri!.ToString());
        Assert.Contains("country=CN", handler.Requests[0].RequestUri!.ToString());
    }

    [Fact]
    public async Task Overview_回退失败降级首包不报错()
    {
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk(OverviewUsdBody);
        handler.Enqueue(502, "{}"); // 回退请求失败
        var client = new ItadPriceClient(new HttpClient(handler), BaseUrl, null, UnlimitedGate(), null, new FakeTimeProvider());

        var result = await client.GetOverviewAsync(new[] { "uuid-1" });
        Assert.True(result.IsOk);
        Assert.Equal(2, handler.CallCount);

        var pack = Assert.Single(result.Value!);
        Assert.False(pack.Context.CurrencyFallback); // 回退未生效，保持首包原样
        Assert.Equal("USD", pack.Context.EffectiveCurrency); // 实际到手段
    }

    [Fact]
    public async Task Overview_amountInt优先于amount字符串()
    {
        var body = @"{""prices"":[{""id"":""u"",""current"":{""price"":{""amount"":""99.99"",""amountInt"":3600,""currency"":""CNY""}},""lowest"":{""price"":{""amount"":""50.00"",""amountInt"":1800,""currency"":""CNY""}}}]}";
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk(body);
        var client = new ItadPriceClient(new HttpClient(handler), BaseUrl, null, UnlimitedGate(), null, new FakeTimeProvider());

        var result = await client.GetOverviewAsync(new[] { "u" });
        var pack = Assert.Single(result.Value!);
        Assert.Equal(36m, pack.Snapshot.Current!.Amount);
        Assert.Equal(18m, pack.Snapshot.HistoricalLow!.Amount);
    }

    [Fact]
    public async Task Overview_响应缺失条目产空pack按请求序对齐()
    {
        // 请求 [a, b]；响应只有 b → 第一位为 EmptyPack（Unknown/非权威），第二位为 b。
        var body = @"{""prices"":[{""id"":""b"",""current"":{""price"":{""amountInt"":100,""currency"":""CNY""}}}]}";
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk(body);
        var client = new ItadPriceClient(new HttpClient(handler), BaseUrl, null, UnlimitedGate(), null, new FakeTimeProvider());

        var result = await client.GetOverviewAsync(new[] { "a", "b" });
        Assert.True(result.IsOk);
        Assert.Equal(2, result.Value!.Count);

        Assert.Equal("a", result.Value[0].Id);
        Assert.Equal(PriceSource.Unknown, result.Value[0].Snapshot.Source);
        Assert.False(result.Value[0].Snapshot.IsAuthoritative);
        Assert.Null(result.Value[0].Snapshot.Current);

        Assert.Equal("b", result.Value[1].Id);
        Assert.Equal(1m, result.Value[1].Snapshot.Current!.Amount);
    }

    [Fact]
    public async Task Overview_非JSON响应映射Deserialization()
    {
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk("not-json");
        var client = new ItadPriceClient(new HttpClient(handler), BaseUrl, null, UnlimitedGate(), null, new FakeTimeProvider());

        var result = await client.GetOverviewAsync(new[] { "u" });
        Assert.Equal(PriceError.Deserialization, result.Error);
    }

    [Fact]
    public async Task History_顶层数组按时间倒序()
    {
        var body = @"[{""timestamp"":""2026-09-01T00:00:00Z"",""shop"":{""id"":61,""name"":""Steam""},""deal"":{""price"":{""amountInt"":3000,""currency"":""CNY""},""regular"":{""amountInt"":6000,""currency"":""CNY""},""cut"":50}},{""timestamp"":""2026-10-01T00:00:00Z"",""shop"":{""id"":61,""name"":""Steam""},""deal"":{""price"":{""amountInt"":3600,""currency"":""CNY""}}}]";
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk(body);
        var client = new ItadPriceClient(new HttpClient(handler), BaseUrl, null, UnlimitedGate(), null, new FakeTimeProvider());

        var result = await client.GetHistoryAsync("uuid-1", new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero));
        Assert.True(result.IsOk);
        Assert.Equal(2, result.Value!.Count);
        Assert.Equal(new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero), result.Value[0].TimestampUtc);
        Assert.Equal(new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero), result.Value[1].TimestampUtc);
        Assert.Equal(50, result.Value[1].CutPercent);
        Assert.Equal(60m, result.Value[1].Regular!.Amount);
    }

    [Fact]
    public async Task History_deals嵌套形态()
    {
        var body = @"[{""deals"":[{""timestamp"":""2026-10-01T00:00:00Z"",""deal"":{""price"":{""amountInt"":3600,""currency"":""CNY""}}},{""timestamp"":""2026-09-01T00:00:00Z"",""deal"":{""price"":{""amountInt"":1800,""currency"":""CNY""}}}]}]";
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk(body);
        var client = new ItadPriceClient(new HttpClient(handler), BaseUrl, null, UnlimitedGate(), null, new FakeTimeProvider());

        var result = await client.GetHistoryAsync("uuid-1", new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero));
        Assert.True(result.IsOk);
        Assert.Equal(2, result.Value!.Count);
        Assert.Equal(36m, result.Value[0].Deal.Amount);
        Assert.Equal(18m, result.Value[1].Deal.Amount);
    }

    [Fact]
    public async Task History_无价条目被跳过()
    {
        // 第二条无 deal 无 price → 跳过；第一条正常。
        var body = @"[{""timestamp"":""2026-10-01T00:00:00Z"",""deal"":{""price"":{""amountInt"":3600,""currency"":""CNY""}}},{""timestamp"":""2026-09-01T00:00:00Z"",""shop"":{""id"":61}}]";
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk(body);
        var client = new ItadPriceClient(new HttpClient(handler), BaseUrl, null, UnlimitedGate(), null, new FakeTimeProvider());

        var result = await client.GetHistoryAsync("uuid-1", new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero));
        Assert.True(result.IsOk);
        var entry = Assert.Single(result.Value!);
        Assert.Equal(36m, entry.Deal.Amount);
    }

}
