// SN-9 Prices.Cache 子域测试：stale-while-revalidate 语义（R-B 旁路不变量）。
// TTL: Current=10min / HistoricalLow=24h / Llm=1h；过期返回旧值并触发后台单飞刷新。
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Prices;
using Swdm2.Steam.Tests.Resilience;
using Xunit;

namespace Swdm2.Steam.Tests.Prices;

public class PriceCacheTests
{
    private static readonly DateTimeOffset FetchUtc =
        new(2026, 10, 2, 12, 0, 0, TimeSpan.Zero);

    private static PriceSnapshot MakeSnapshot(decimal current = 36m, string currency = "CNY") =>
        new(PriceSource.Itad, FetchUtc, isAuthoritative: true)
        {
            Current = new Money(current, currency),
            HistoricalLow = new Money(18m, currency)
        };

    private static PriceSnapshot FactorySnapshot(decimal current = 36m) => MakeSnapshot(current);

    [Fact]
    public async Task FirstCall_InvokesFactory_ReturnsSnapshot()
    {
        var time = new FakeTimeProvider();
        var cache = new PriceCache(time);
        int calls = 0;

        var result = await cache.GetSnapshotAsync("k1", PriceCacheKind.Current,
            ct => { calls++; return Task.FromResult(FactorySnapshot()); });

        Assert.True(result.IsOk);
        Assert.Equal(1, calls);
        Assert.Equal(36m, result.Value!.Current!.Amount);
    }

    [Fact]
    public async Task SecondCall_WithinTtl_SkipsFactory_ReturnsClone()
    {
        var time = new FakeTimeProvider();
        var cache = new PriceCache(time);
        int calls = 0;

        var first = await cache.GetSnapshotAsync("k2", PriceCacheKind.Current,
            ct => { calls++; return Task.FromResult(FactorySnapshot()); });
        var second = await cache.GetSnapshotAsync("k2", PriceCacheKind.Current,
            ct => { calls++; return Task.FromResult(FactorySnapshot(999m)); });

        Assert.True(second.IsOk);
        Assert.Equal(1, calls); // TTL 内未过期 → 不重调工厂
        Assert.NotSame(first.Value, second.Value); // 返回的是克隆，不是同一引用
        Assert.Equal(36m, second.Value!.Current!.Amount);
    }

    [Fact]
    public async Task Expired_ReturnsStaleValue_And_TriggersBackgroundRefresh()
    {
        var time = new FakeTimeProvider();
        var cache = new PriceCache(time);
        int calls = 0;

        await cache.GetSnapshotAsync("k3", PriceCacheKind.Current,
            ct => { calls++; return Task.FromResult(FactorySnapshot()); });

        // Current TTL=10min，推进 11 分钟使其过期
        time.Advance(TimeSpan.FromMinutes(11));

        var stale = await cache.GetSnapshotAsync("k3", PriceCacheKind.Current,
            ct => { calls++; return Task.FromResult(FactorySnapshot(42m)); });

        // 过期 → 立即返回旧值（stale-while-revalidate，不阻塞）
                Assert.True(stale.IsOk);
        Assert.Equal(36m, stale.Value!.Current!.Amount);

        // 后台单飞刷新已派发；等它落定后工厂被再次调用
        var pending = cache.GetPendingRefreshTask("k3");
                Assert.NotNull(pending);
        await pending!;
                Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Factory_ThrowsPriceCacheFactoryException_FailsWithError()
    {
        var cache = new PriceCache(new FakeTimeProvider());

        var result = await cache.GetSnapshotAsync("k4", PriceCacheKind.Current,
            ct => throw new PriceCacheFactoryException(PriceError.NotFound));

        Assert.False(result.IsOk);
        Assert.Equal(PriceError.NotFound, result.Error);
    }

    [Fact]
    public async Task Factory_ThrowsOperationCanceledException_FailsCancelled()
    {
        var cache = new PriceCache(new FakeTimeProvider());

        var result = await cache.GetSnapshotAsync("k5", PriceCacheKind.Current,
            ct => throw new OperationCanceledException());

        Assert.False(result.IsOk);
        Assert.Equal(PriceError.Cancelled, result.Error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Initial_Failure_Or_Cancellation_Is_Not_A_Cached_Snapshot_And_Retry_Can_Recover(bool cancelled)
    {
        var cache = new PriceCache(new FakeTimeProvider());
        var calls = 0;
        Task<PriceSnapshot> FailingFactory(CancellationToken ct)
        {
            calls++;
            if (cancelled) throw new OperationCanceledException();
            throw new PriceCacheFactoryException(PriceError.Network);
        }
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var failed = await cache.GetSnapshotAsync("retry", PriceCacheKind.Current, FailingFactory);
            Assert.False(failed.IsOk);
            Assert.Equal(cancelled ? PriceError.Cancelled : PriceError.Network, failed.Error);
            Assert.Null(failed.Value);
        }
        var recovered = await cache.GetSnapshotAsync("retry", PriceCacheKind.Current,
            ct => { calls++; return Task.FromResult(FactorySnapshot(42m)); });
        var cached = await cache.GetSnapshotAsync("retry", PriceCacheKind.Current,
            ct => throw new InvalidOperationException("Recovered snapshot should be cached."));
        Assert.True(recovered.IsOk); Assert.True(cached.IsOk);
        Assert.Equal(42m, cached.Value!.Current!.Amount);
        Assert.NotSame(recovered.Value, cached.Value);
        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task Request_During_Initial_Fetch_Waits_Instead_Of_Cloning_Empty_Entry()
    {
        var cache = new PriceCache(new FakeTimeProvider());
        var pending = new TaskCompletionSource<PriceSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = cache.GetSnapshotAsync("pending", PriceCacheKind.Current, ct => pending.Task);
        var second = cache.GetSnapshotAsync("pending", PriceCacheKind.Current, ct => Task.FromResult(FactorySnapshot(42m)));
        Assert.False(second.IsCompleted);
        pending.SetResult(FactorySnapshot());
        Assert.True((await first).IsOk);
        Assert.True((await second).IsOk);
    }

    [Theory]
    [InlineData(PriceCacheKind.Current, 10)]
    [InlineData(PriceCacheKind.HistoricalLow, 1440)] // 24h
    [InlineData(PriceCacheKind.Llm, 60)]             // 1h
    public void TtlOf_MapsKindsToContractTtlMinutes(PriceCacheKind kind, int expectedMinutes)
    {
        Assert.Equal(TimeSpan.FromMinutes(expectedMinutes), PriceCache.TtlOf(kind));
    }

    [Fact]
    public async Task Clear_ForcesFactoryRefetchOnNextCall()
    {
        var cache = new PriceCache(new FakeTimeProvider());
        int calls = 0;

        await cache.GetSnapshotAsync("k6", PriceCacheKind.Current,
            ct => { calls++; return Task.FromResult(FactorySnapshot()); });
        cache.Clear();
        var after = await cache.GetSnapshotAsync("k6", PriceCacheKind.Current,
            ct => { calls++; return Task.FromResult(FactorySnapshot()); });

        Assert.True(after.IsOk);
        Assert.Equal(2, calls); // Clear 后条目清空 → 首次语义重调工厂
    }
}
