// SN-9 Prices.Router 子域测试：降级矩阵（key 缺失→LLM / lookup 失败→LLM(itadFailed) /
// 双字段齐→不调 LLM / 部分缺失→LLM 只补不覆盖）+ InferChange 变化推断 + R-B 旁路缓存。
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Prices;
using Swdm2.Steam.Tests.Resilience;
using Xunit;

namespace Swdm2.Steam.Tests.Prices;

public class PriceChannelRouterTests
{
    private static readonly DateTimeOffset NowUtc =
        new(2026, 10, 2, 12, 0, 0, TimeSpan.Zero);

    private const string Uuid = "uuid-1";

    private static PriceSnapshot ItadSnapshot(bool withLow) =>
        new(PriceSource.Itad, NowUtc, isAuthoritative: true)
        {
            Current = new Money(36m, "CNY"),
            HistoricalLow = withLow ? new Money(18m, "CNY") : null
        };

    private static ItadPriceContext MakeContext() => new()
    {
        ShopId = "61",
        ShopName = "Steam",
        CutPercent = 50,
        Url = new Uri("https://store.steampowered.com/app/4000/"),
        CurrentAsOf = NowUtc,
        EffectiveCountry = "CN",
        EffectiveCurrency = "CNY",
        CurrencyFallback = false
    };

    private static ItadPricePack Pack(bool withLow) =>
        new(ItadSnapshot(withLow), MakeContext()) { Id = Uuid };

    private static PriceSnapshot LlmSnapshot() =>
        new(PriceSource.LLM, NowUtc, isAuthoritative: false)
        {
            Current = new Money(42m, "CNY"),
            HistoricalLow = new Money(12m, "CNY")
        };

    private static LlmPriceCandidate LlmCandidate() =>
        new(LlmSnapshot(), LlmConfidence.High, new[] { "src-a" }, "2026-09");

    internal sealed class StubKeySource : IItadKeySource
    {
        private readonly string? _key;
        public StubKeySource(string? key) => _key = key;
        public string? TryGetKey() => _key;
    }

    internal sealed class StubLookup : IItadLookupClient
    {
        public Result<string, PriceError> Result = Result<string, PriceError>.Ok(Uuid);
        public int Calls;
        public Task<Result<string, PriceError>> ResolveUuidAsync(AppId appId, CancellationToken ct = default)
        { Calls++; return Task.FromResult(Result); }
    }

    internal sealed class StubPriceClient : IItadPriceClient
    {
        public Result<IReadOnlyList<ItadPricePack>, PriceError> OverviewResult =
            Result<IReadOnlyList<ItadPricePack>, PriceError>.Ok(new[] { Pack(withLow: true) });
        public Result<IReadOnlyList<ItadHistoryEntry>, PriceError> HistoryResult =
            Result<IReadOnlyList<ItadHistoryEntry>, PriceError>.Ok(Array.Empty<ItadHistoryEntry>());
        public int OverviewCalls, HistoryCalls;

        public Task<Result<IReadOnlyList<ItadPricePack>, PriceError>> GetOverviewAsync(
            IReadOnlyList<string> uuids, CancellationToken ct = default)
        { OverviewCalls++; return Task.FromResult(OverviewResult); }

        public Task<Result<IReadOnlyList<ItadHistoryEntry>, PriceError>> GetHistoryAsync(
            string uuid, DateTimeOffset since, CancellationToken ct = default)
        { HistoryCalls++; return Task.FromResult(HistoryResult); }
    }

    internal sealed class StubLlmChannel : ILlmPriceChannel
    {
        public Result<LlmPriceCandidate, PriceError> Result =
            Result<LlmPriceCandidate, PriceError>.Ok(LlmCandidate());
        public int Calls;
        public Task<Result<LlmPriceCandidate, PriceError>> GetPriceAsync(
            AppId appId, string? title, Money? baselineCurrent, CancellationToken ct = default)
        { Calls++; return Task.FromResult(Result); }
    }

    private static PriceChannelRouter MakeRouter(
        StubKeySource? key = null, StubLookup? lookup = null,
        StubPriceClient? prices = null, StubLlmChannel? llm = null, FakeTimeProvider? time = null)
    {
        time ??= new FakeTimeProvider();
        return new PriceChannelRouter(
            key ?? new StubKeySource("real-key"),
            lookup ?? new StubLookup(),
            prices ?? new StubPriceClient(),
            llm ?? new StubLlmChannel(),
            new PriceCache(time), time);
    }

    [Fact]
    public async Task KeyMissing_GoesLlmOnly_NoLookup()
    {
        var lookup = new StubLookup();
        var llm = new StubLlmChannel();
        var router = MakeRouter(key: new StubKeySource(null), lookup: lookup, llm: llm);

        var bundle = await router.GetSnapshotAsync(new AppId(4000), "Half-Life 2");

        Assert.True(bundle.IsOk);
        Assert.Equal(0, lookup.Calls);    // key 缺失 → lookup 都不调
        Assert.Equal(1, llm.Calls);
        Assert.False(bundle.Value!.LlmSupplemented);
        Assert.Null(bundle.Value.ItadContext);
    }

    [Fact]
    public async Task LookupFailure_GoesLlm_WithoutContext()
    {
        var lookup = new StubLookup { Result = Result<string, PriceError>.Fail(PriceError.Network) };
        var llm = new StubLlmChannel();
        var router = MakeRouter(lookup: lookup, llm: llm);

        var bundle = await router.GetSnapshotAsync(new AppId(4000), "Half-Life 2");

        Assert.True(bundle.IsOk);         // itadFailed=true → LLM 兜底成功
        Assert.Equal(1, llm.Calls);
        Assert.False(bundle.Value!.LlmSupplemented);
        Assert.Null(bundle.Value.ItadContext); // 无 ITAD 上下文
    }

    [Fact]
    public async Task LookupAndLlmBothFail_ReturnsBothFailed()
    {
        var lookup = new StubLookup { Result = Result<string, PriceError>.Fail(PriceError.Network) };
        var llm = new StubLlmChannel { Result = Result<LlmPriceCandidate, PriceError>.Fail(PriceError.LlmRefused) };
        var router = MakeRouter(lookup: lookup, llm: llm);

        var bundle = await router.GetSnapshotAsync(new AppId(4000), "Half-Life 2");

        Assert.False(bundle.IsOk);
        Assert.Equal(PriceError.BothFailed, bundle.Error);
    }

    [Theory]
    [InlineData(PriceError.KeyNotConfigured, PriceError.LlmNotConfigured)]
    [InlineData(PriceError.Network, PriceError.Timeout)]
    public async Task Detailed_Overview_Failure_Preserves_Both_Reasons_And_Legacy_Error(PriceError itad, PriceError ai)
    {
        var prices = new StubPriceClient { OverviewResult = Result<IReadOnlyList<ItadPricePack>, PriceError>.Fail(itad) };
        var llm = new StubLlmChannel { Result = Result<LlmPriceCandidate, PriceError>.Fail(ai) };
        var router = MakeRouter(prices: prices, llm: llm);
        var query = await router.GetSnapshotWithDetailsAsync(new AppId(4000), "Fixture");
        Assert.False(query.Result.IsOk);
        Assert.Equal(PriceError.BothFailed, query.Result.Error);
        Assert.Equal(new PriceFailureDetails(itad, ai, true), query.Failure);
        Assert.Equal(1, prices.OverviewCalls); Assert.Equal(1, llm.Calls);
        var legacy = await router.GetSnapshotAsync(new AppId(4000), "Fixture");
        Assert.Equal(PriceError.BothFailed, legacy.Error);
        Assert.Equal(2, prices.OverviewCalls); Assert.Equal(2, llm.Calls);
        prices.OverviewResult = Result<IReadOnlyList<ItadPricePack>, PriceError>.Ok(new[] { Pack(withLow: true) });
        var recovered = await router.GetSnapshotWithDetailsAsync(new AppId(4000), "Fixture");
        Assert.True(recovered.Result.IsOk); Assert.Null(recovered.Failure);
        Assert.Equal(36m, recovered.Result.Value!.Snapshot.Current!.Amount);
        Assert.Equal(3, prices.OverviewCalls); Assert.Equal(2, llm.Calls);
    }

    [Fact]
    public async Task Detailed_Failure_Is_Request_Scoped_And_Clears_On_Success()
    {
        var lookup = new StubLookup { Result = Result<string, PriceError>.Fail(PriceError.NotFound) };
        var llm = new StubLlmChannel { Result = Result<LlmPriceCandidate, PriceError>.Fail(PriceError.LlmRefused) };
        var router = MakeRouter(lookup: lookup, llm: llm);
        var failed = await router.GetSnapshotWithDetailsAsync(new AppId(4000), "Fixture");
        Assert.Equal(new PriceFailureDetails(PriceError.NotFound, PriceError.LlmRefused, true), failed.Failure);
        lookup.Result = Result<string, PriceError>.Ok(Uuid);
        var success = await router.GetSnapshotWithDetailsAsync(new AppId(570), "Other fixture");
        Assert.True(success.Result.IsOk); Assert.Null(success.Failure);
        Assert.NotNull(failed.Failure);
        var skipped = await MakeRouter(key: new StubKeySource(null), llm: llm)
            .GetSnapshotWithDetailsAsync(new AppId(4000), "Fixture");
        Assert.Equal(new PriceFailureDetails(PriceError.KeyNotConfigured, PriceError.LlmRefused, false), skipped.Failure);
        Assert.Equal(PriceError.LlmRefused, skipped.Result.Error);
    }

    [Fact]
    public async Task KeyMissingAndLlmFails_PropagatesLlmError()
    {
        var llm = new StubLlmChannel { Result = Result<LlmPriceCandidate, PriceError>.Fail(PriceError.LlmRefused) };
        var router = MakeRouter(key: new StubKeySource(null), llm: llm);

        var bundle = await router.GetSnapshotAsync(new AppId(4000), "Half-Life 2");

        Assert.False(bundle.IsOk);
        Assert.Equal(PriceError.LlmRefused, bundle.Error); // itadFailed=false → 透传 LLM 错误，不升级 BothFailed
    }

    [Fact]
    public async Task ItadBothFields_SkipsLlm_AttachesContext()
    {
        var llm = new StubLlmChannel();
        var router = MakeRouter(llm: llm);

        var bundle = await router.GetSnapshotAsync(new AppId(4000), "Half-Life 2");

        Assert.True(bundle.IsOk);
        Assert.Equal(0, llm.Calls);       // 双字段齐 → 不调 LLM
        Assert.False(bundle.Value!.LlmSupplemented);
        Assert.NotNull(bundle.Value.ItadContext);
        Assert.Equal("CNY", bundle.Value.ItadContext!.EffectiveCurrency);
    }

    [Fact]
    public async Task ItadPartialMissing_LlmOnlyFillsGap()
    {
        var prices = new StubPriceClient();
        prices.OverviewResult = Result<IReadOnlyList<ItadPricePack>, PriceError>.Ok(new[] { Pack(withLow: false) });
        var llm = new StubLlmChannel();
        var router = MakeRouter(prices: prices, llm: llm);

        var bundle = await router.GetSnapshotAsync(new AppId(4000), "Half-Life 2");

        Assert.True(bundle.IsOk);
        Assert.Equal(1, llm.Calls);
        var snap = bundle.Value!.Snapshot;
        Assert.Equal(36m, snap.Current!.Amount);          // ITAD 值不被 LLM 覆盖
        Assert.Null(snap.HistoricalLow);                 // ITAD 未提供的字段不得被 AI 污染
        Assert.Equal(PriceSource.Itad, snap.Source);
        Assert.True(snap.IsAuthoritative);
        var supplement = Assert.IsType<LlmPriceCandidate>(bundle.Value.LlmSupplement);
        Assert.Equal(12m, supplement.Snapshot.HistoricalLow!.Amount);
        Assert.Null(supplement.Snapshot.Current);        // 主渠道已有字段不重复补充
        Assert.Equal(PriceSource.LLM, supplement.Snapshot.Source);
        Assert.False(supplement.Snapshot.IsAuthoritative);
        Assert.True(bundle.Value.LlmSupplemented);
    }

    [Fact]
    public async Task ItadPartialMissing_LlmFails_ReturnsPartialUntainted()
    {
        var prices = new StubPriceClient();
        prices.OverviewResult = Result<IReadOnlyList<ItadPricePack>, PriceError>.Ok(new[] { Pack(withLow: false) });
        var llm = new StubLlmChannel { Result = Result<LlmPriceCandidate, PriceError>.Fail(PriceError.LlmRefused) };
        var router = MakeRouter(prices: prices, llm: llm);

        var bundle = await router.GetSnapshotAsync(new AppId(4000), "Half-Life 2");

        Assert.True(bundle.IsOk);      // 补充失败不拖垮主链
        Assert.Null(bundle.Value!.Snapshot.HistoricalLow);
        Assert.False(bundle.Value.LlmSupplemented);
        Assert.Null(bundle.Value.LlmSupplement);
    }

    [Fact]
    public async Task Missing_Current_Remains_Separate_From_Authoritative_Low()
    {
        var prices = new StubPriceClient
        {
            OverviewResult = Result<IReadOnlyList<ItadPricePack>, PriceError>.Ok(new[]
            {
                Pack(withLow: true) with { Snapshot = ItadSnapshot(withLow: true) with { Current = null } }
            })
        };
        var result = await MakeRouter(prices: prices).GetSnapshotAsync(new AppId(4000), "Fixture");
        Assert.True(result.IsOk);
        Assert.Null(result.Value!.Snapshot.Current);
        Assert.Equal(18m, result.Value.Snapshot.HistoricalLow!.Amount);
        Assert.Equal(42m, result.Value.LlmSupplement!.Snapshot.Current!.Amount);
        Assert.Null(result.Value.LlmSupplement.Snapshot.HistoricalLow);
        Assert.False(result.Value.LlmSupplement.Snapshot.IsAuthoritative);
    }

    [Fact]
    public async Task Custom_Llm_Channel_Cannot_Declare_Authoritative_Prices()
    {
        var llm = new StubLlmChannel
        {
            Result = Result<LlmPriceCandidate, PriceError>.Ok(LlmCandidate() with
            {
                Snapshot = LlmSnapshot() with { IsAuthoritative = true }
            })
        };
        var result = await MakeRouter(key: new StubKeySource(null), llm: llm).GetSnapshotAsync(new AppId(4000), "Fixture");
        Assert.True(result.IsOk);
        Assert.Equal(PriceSource.LLM, result.Value!.Snapshot.Source);
        Assert.False(result.Value.Snapshot.IsAuthoritative);
    }

    [Fact]
    public async Task ItadOverviewFail_FallsBackToLlm()
    {
        var prices = new StubPriceClient();
        prices.OverviewResult = Result<IReadOnlyList<ItadPricePack>, PriceError>.Fail(PriceError.Network);
        var llm = new StubLlmChannel();
        var router = MakeRouter(prices: prices, llm: llm);

        var bundle = await router.GetSnapshotAsync(new AppId(4000), "Half-Life 2");

        Assert.True(bundle.IsOk);                 // ③ 失败 → LlmOnlyAsync(itadFailed:true)
        Assert.Equal(1, llm.Calls);
        Assert.False(bundle.Value!.LlmSupplemented);
    }

    [Fact]
    public async Task SecondCall_ServesFromItadCache()
    {
        var prices = new StubPriceClient();
        var lookup = new StubLookup();
        var router = MakeRouter(lookup: lookup, prices: prices);

        await router.GetSnapshotAsync(new AppId(4000), "Half-Life 2");
        var second = await router.GetSnapshotAsync(new AppId(4000), "Half-Life 2");

        Assert.True(second.IsOk);
        Assert.Equal(1, prices.OverviewCalls); // R-B 旁路缓存：第二次走缓存不重取
        Assert.Equal(2, lookup.Calls);         // lookup 在 Router 层每次解析（客户端内部自缓存，本桩不计）
    }

    [Fact]
    public async Task HistoryLatestHigher_MarksIncreased()
    {
        var prices = new StubPriceClient();
        prices.HistoryResult = Result<IReadOnlyList<ItadHistoryEntry>, PriceError>.Ok(new[]
        {
            new ItadHistoryEntry(NowUtc, "61", "Steam", new Money(40m, "CNY"), new Money(80m, "CNY"), 50),
            new ItadHistoryEntry(NowUtc.AddDays(-10), "61", "Steam", new Money(30m, "CNY"), null, null)
        });
        var router = MakeRouter(prices: prices);

        var bundle = await router.GetSnapshotAsync(new AppId(4000), "Half-Life 2");

        Assert.True(bundle.IsOk);
        Assert.Equal(PriceChange.Increased, bundle.Value!.Snapshot.Change);
    }

    [Fact]
    public async Task HistoryFailure_LeavesChangeNoneAndKeepsBundle()
    {
        var prices = new StubPriceClient();
        prices.HistoryResult = Result<IReadOnlyList<ItadHistoryEntry>, PriceError>.Fail(PriceError.Network);
        var router = MakeRouter(prices: prices);

        var bundle = await router.GetSnapshotAsync(new AppId(4000), "Half-Life 2");

        Assert.True(bundle.IsOk);                          // FillChange 失败不拖垮
        Assert.Equal(PriceChange.None, bundle.Value!.Snapshot.Change);
    }

    [Theory]
    [InlineData(null, PriceChange.None)]      // 无历史 → None
    [InlineData(0, PriceChange.None)]         // 不足 2 笔 → None
    [InlineData(1, PriceChange.Increased)]    // latest 40 > previous 30
    [InlineData(2, PriceChange.Decreased)]    // latest 20 < previous 30
    [InlineData(3, PriceChange.Steady)]       // latest 30 == previous 30
    public void InferChange_ReadsLatestVersusPrevious(int? mode, PriceChange expected)
    {
        IReadOnlyList<ItadHistoryEntry>? entries = mode switch
        {
            null => null,
            0 => Array.Empty<ItadHistoryEntry>(),
            1 => new[] { Entry(40m), Entry(30m) },
            2 => new[] { Entry(20m), Entry(30m) },
            _ => new[] { Entry(30m), Entry(30m) }
        };

        Assert.Equal(expected, PriceChannelRouter.InferChange(entries!));
    }

    private static ItadHistoryEntry Entry(decimal deal) =>
        new(NowUtc, "61", "Steam", new Money(deal, "CNY"), null, null);
}
