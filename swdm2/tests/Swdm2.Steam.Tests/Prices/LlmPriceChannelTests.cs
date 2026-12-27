// SN-9 Prices.Llm 子域测试：LlmPriceChannel 解析语义（ParseAndValidate 契约 + 错误码映射 + 离群区间）。
// 离群规则：baseline±50% 闭区间放行（0.5×/1.5× 放行，0.49×/1.51× 丢弃）。
using System.Net;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Prices;
using Swdm2.Steam.Tests.Resilience;
using Xunit;

namespace Swdm2.Steam.Tests.Prices;

public class LlmPriceChannelTests
{
    private static readonly DateTimeOffset NowUtc =
        new(2026, 10, 2, 12, 0, 0, TimeSpan.Zero);

    private const string FactJson =
        @"{""current"":{""amount"":36.0,""currency"":""CNY""},""historical_low"":""unknown""," +
        @"""confidence"":""high"",""sources"":[""store.steampowered.com""],""knowledge_cutoff"":""2026-09""}";

    private static LlmPriceChannel MakeChannel(StubHttpMessageHandler handler, LlmPriceOptions? options = null) =>
        new LlmPriceChannel(new HttpClient(handler), options ?? new LlmPriceOptions
        {
            BaseUrl = "https://llm.example.com/",
            ModelId = "m1",
            ApiKey = "k"
        }, new FakeTimeProvider());

    private static string ResponseWith(string factJson, string finishReason = "stop") =>
        @"{""choices"":[{""finish_reason"":""" + finishReason + @"""," +
        @"""message"":{""content"":""" + JsonEscape(factJson) + @"""}}]}";

    private static string JsonEscape(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");

    [Fact]
    public void ParseAndValidate_ValidFact_ReturnsCandidate()
    {
        var channel = MakeChannel(new StubHttpMessageHandler());

        var result = channel.ParseAndValidate(ResponseWith(FactJson), baselineCurrent: null);

        Assert.True(result.IsOk);
        var cand = result.Value!;
        Assert.Equal(LlmConfidence.High, cand.Confidence);
        Assert.Single(cand.Sources);
        Assert.Equal("2026-09", cand.KnowledgeCutoff);
        Assert.Equal(36m, cand.Snapshot.Current!.Amount);
        Assert.Equal("CNY", cand.Snapshot.Current.Currency);
        Assert.Null(cand.Snapshot.HistoricalLow); // "unknown" → null，不脑补
        Assert.Equal(PriceSource.LLM, cand.Snapshot.Source);
        Assert.False(cand.Snapshot.IsAuthoritative); // LLM 永不权威
        Assert.Equal("m1", cand.Snapshot.ModelName);
    }

    [Theory]
    [InlineData(49.99, true)]  // < 0.5×base → 丢弃
    [InlineData(50.0, false)]  // = 0.5×base → 闭区间放行
    [InlineData(150.0, false)] // = 1.5×base → 闭区间放行
    [InlineData(150.01, true)] // > 1.5×base → 丢弃
    public void ParseAndValidate_OutlierBandAroundBaseline(double candidateAmount, bool expectDiscarded)
    {
        var channel = MakeChannel(new StubHttpMessageHandler());
        var baseline = new Money(100m, "CNY");
        var fact = @"{""current"":{""amount"":" + candidateAmount.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                   @",""currency"":""CNY""},""confidence"":""high"",""sources"":[],""knowledge_cutoff"":""2026-09""}";

        var result = channel.ParseAndValidate(ResponseWith(fact), baseline);

        if (expectDiscarded)
        {
            Assert.False(result.IsOk);
            Assert.Equal(PriceError.LlmOutlierDiscarded, result.Error);
        }
        else
        {
            Assert.True(result.IsOk); // 闭区间边界（0.5×/1.5×）放行
        }
    }

    [Theory]
    [InlineData("length", PriceError.LlmRefused)]
    [InlineData("tool_calls", PriceError.LlmRefused)]
    public void ParseAndValidate_NonStopFinishReason_Refused(string finishReason, PriceError expected)
    {
        var channel = MakeChannel(new StubHttpMessageHandler());

        var result = channel.ParseAndValidate(ResponseWith(FactJson, finishReason), null);

        Assert.False(result.IsOk);
        Assert.Equal(expected, result.Error);
    }

    [Fact]
    public void ParseAndValidate_BlankContent_Refused()
    {
        var channel = MakeChannel(new StubHttpMessageHandler());
        var body = @"{""choices"":[{""finish_reason"":""stop"",""message"":{""content"":""   ""}}]}";

        var result = channel.ParseAndValidate(body, null);

        Assert.False(result.IsOk);
        Assert.Equal(PriceError.LlmRefused, result.Error);
    }

    [Fact]
    public void ParseAndValidate_MalformedJson_Deserialization()
    {
        var channel = MakeChannel(new StubHttpMessageHandler());

        var result = channel.ParseAndValidate("这不是 JSON", null);

        Assert.False(result.IsOk);
        Assert.Equal(PriceError.Deserialization, result.Error);
    }

    [Fact]
    public void ParseAndValidate_ConfidenceNone_Refused()
    {
        var channel = MakeChannel(new StubHttpMessageHandler());
        var fact = @"{""current"":{""amount"":36.0,""currency"":""CNY""},""confidence"":""none""," +
                   @"""sources"":[],""knowledge_cutoff"":""2026-09""}";

        var result = channel.ParseAndValidate(ResponseWith(fact), null);

        Assert.False(result.IsOk);
        Assert.Equal(PriceError.LlmRefused, result.Error);
    }

    [Fact]
    public async Task GetPriceAsync_NotConfigured_FailsWithoutNetwork()
    {
        var handler = new StubHttpMessageHandler();
        var channel = MakeChannel(handler, new LlmPriceOptions()); // 三槽皆空 → 未配置

        var result = await channel.GetPriceAsync(new AppId(4000), "Half-Life 2", baselineCurrent: null);

        Assert.False(result.IsOk);
        Assert.Equal(PriceError.LlmNotConfigured, result.Error);
        Assert.Equal(0, handler.CallCount); // 未配置不触网
    }

    [Theory]
    [InlineData(401, PriceError.LlmRefused)]
    [InlineData(403, PriceError.LlmRefused)]
    [InlineData(429, PriceError.RateLimited)]
    [InlineData(500, PriceError.Network)]
    public async Task GetPriceAsync_ErrorStatus_MapsToContract(int status, PriceError expected)
    {
        var handler = new StubHttpMessageHandler();
        handler.Enqueue(status, "");
        var channel = MakeChannel(handler);

        var result = await channel.GetPriceAsync(new AppId(4000), "Half-Life 2", null);

        Assert.False(result.IsOk);
        Assert.Equal(expected, result.Error);
    }

    [Fact]
    public async Task GetPriceAsync_Ok_ReturnsCandidateWithBearerHeader()
    {
        var handler = new StubHttpMessageHandler();
        handler.EnqueueOk(ResponseWith(FactJson));
        var channel = MakeChannel(handler);

        var result = await channel.GetPriceAsync(new AppId(4000), "Half-Life 2", null);

        Assert.True(result.IsOk);
        Assert.Equal(LlmConfidence.High, result.Value!.Confidence);
        Assert.Equal(1, handler.CallCount);
        var auth = handler.Requests[0].Headers.Authorization!;
        Assert.Equal("Bearer", auth.Scheme);
        Assert.Equal("k", auth.Parameter); // 密钥走头部，不进请求体/URL
    }
}
