// SN-9 令牌桶限流门测试：容量耗尽、补充恢复、Retry-After 暂停与钳制、取消。
// 全部用 FakeTimeProvider（逻辑时间推进，真实毫秒不流逝）。
using Swdm2.Core.Results;
using Swdm2.Steam.Prices;
using Swdm2.Steam.Resilience;
using Swdm2.Steam.Tests.Resilience;
using Xunit;

namespace Swdm2.Steam.Tests.Prices;

public class TokenBucketRateGateTests
{
    [Fact]
    public async Task AcquireAsync_桶满时连续放行至容量上限()
    {
        var time = new FakeTimeProvider();
        var gate = new TokenBucketRateGate(time, capacity: 3, refillInterval: TimeSpan.FromSeconds(5));

        for (var i = 0; i < 3; i++)
        {
            var permit = await gate.AcquireAsync();
            Assert.True(permit.IsOk);
        }
    }

    [Fact]
    public async Task AcquireAsync_容量耗尽后等待一个补充间隔再放行()
    {
        // 设计 §8 语义：桶空不立即失败，而是 await 一个补充间隔（DelayAsync）后放行；
        // 立即失败只发生在 429 暂停期（见下条测试）。
        var time = new FakeTimeProvider();
        var gate = new TokenBucketRateGate(time, capacity: 2, refillInterval: TimeSpan.FromSeconds(5));

        Assert.True((await gate.AcquireAsync()).IsOk);
        Assert.True((await gate.AcquireAsync()).IsOk);

        var third = await gate.AcquireAsync();
        Assert.True(third.IsOk);
        Assert.Single(time.FireTimes); // 恰一次 DelayAsync 推进（5s 补一令牌）
    }

    [Fact]
    public async Task AcquireAsync_等待补充后放行()
    {
        var time = new FakeTimeProvider();
        var gate = new TokenBucketRateGate(time, capacity: 1, refillInterval: TimeSpan.FromSeconds(5));

        var first = await gate.AcquireAsync();
        Assert.True(first.IsOk);

        // 第二次：桶空 → 等一个补充间隔（FakeTimeProvider.DelayAsync 推进逻辑时间）→ 放行。
        var second = await gate.AcquireAsync();
        Assert.True(second.IsOk);
        Assert.Single(time.FireTimes); // 一次 DelayAsync 放行（5s 推进）
    }

    [Fact]
    public async Task AcquireAsync_暂停期返回RateLimited()
    {
        var time = new FakeTimeProvider();
        var gate = new TokenBucketRateGate(time, capacity: 10, refillInterval: TimeSpan.FromSeconds(5));

        gate.NotifyRateLimited(retryAfterSeconds: 60);

        var permit = await gate.AcquireAsync();
        Assert.False(permit.IsOk);
        Assert.Equal(PriceError.RateLimited, permit.Error);
    }

    [Fact]
    public async Task AcquireAsync_暂停期过后恢复()
    {
        var time = new FakeTimeProvider();
        var gate = new TokenBucketRateGate(time, capacity: 10, refillInterval: TimeSpan.FromSeconds(5));

        gate.NotifyRateLimited(retryAfterSeconds: 60);
        time.Advance(TimeSpan.FromSeconds(61));

        var permit = await gate.AcquireAsync();
        Assert.True(permit.IsOk);
    }

    [Fact]
    public async Task NotifyRateLimited_钳制至最大暂停300秒()
    {
        var time = new FakeTimeProvider();
        var gate = new TokenBucketRateGate(time, capacity: 10, refillInterval: TimeSpan.FromSeconds(5));

        // 天文数字 retry-after 也只暂停 300s（MaxPause）。
        gate.NotifyRateLimited(retryAfterSeconds: 100_000);

        time.Advance(TimeSpan.FromSeconds(299));
        Assert.False((await gate.AcquireAsync()).IsOk); // 仍在暂停

        time.Advance(TimeSpan.FromSeconds(2));
        Assert.True((await gate.AcquireAsync()).IsOk); // 越过 300s 边界恢复
    }

    [Fact]
    public async Task NotifyRateLimited_暂停只增不缩()
    {
        var time = new FakeTimeProvider();
        var gate = new TokenBucketRateGate(time, capacity: 10, refillInterval: TimeSpan.FromSeconds(5));

        gate.NotifyRateLimited(retryAfterSeconds: 100);
        gate.NotifyRateLimited(retryAfterSeconds: 10); // 更短声明不得缩短既有暂停

        time.Advance(TimeSpan.FromSeconds(50));
        Assert.False((await gate.AcquireAsync()).IsOk); // 100s 暂停未过

        time.Advance(TimeSpan.FromSeconds(51));
        Assert.True((await gate.AcquireAsync()).IsOk);
    }

    [Fact]
    public async Task AcquireAsync_等待期取消返回Cancelled()
    {
        var gate = new TokenBucketRateGate(new CancelingTimeProvider(), capacity: 1, refillInterval: TimeSpan.FromSeconds(5));

        Assert.True((await gate.AcquireAsync()).IsOk);

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var result = await gate.AcquireAsync(cts.Token);
        Assert.False(result.IsOk);
        Assert.Equal(PriceError.Cancelled, result.Error);
    }

    [Fact]
    public void 默认参数与常量匹配设计()
    {
        Assert.Equal(10, TokenBucketRateGate.DefaultCapacity);
        Assert.Equal(TimeSpan.FromSeconds(5), TokenBucketRateGate.DefaultRefillInterval);
        Assert.Equal(TimeSpan.FromSeconds(300), TokenBucketRateGate.MaxPause);
    }

    [Fact]
    public async Task 默认桶101次许可保持突发与滑动300秒预算()
    {
        var time = new FakeTimeProvider();
        var gate = new TokenBucketRateGate(time);
        var start = time.UtcNow;
        var permits = new List<DateTime>();
        for (var i = 0; i < 101; i++)
        {
            Assert.True((await gate.AcquireAsync()).IsOk);
            permits.Add(time.UtcNow);
        }

        Assert.All(permits.Take(10), instant => Assert.Equal(start, instant));
        Assert.Equal(start.AddSeconds(5), permits[10]);
        Assert.Equal(start.AddSeconds(455), permits[100]);
        foreach (var instant in permits.Distinct())
        {
            Assert.InRange(permits.Count(p => p >= instant && p < instant.AddSeconds(300)), 1, 69);
            Assert.InRange(permits.Count(p => p >= instant && p <= instant.AddSeconds(300)), 1, 70);
        }
        Assert.Equal(70, permits.Count(p => p <= start.AddSeconds(300)));
    }

    [Fact]
    public async Task 默认桶429恢复后瞬时最多10次而非60次()
    {
        var time = new FakeTimeProvider();
        var gate = new TokenBucketRateGate(time);
        for (var i = 0; i < 10; i++) Assert.True((await gate.AcquireAsync()).IsOk);
        gate.NotifyRateLimited(199);
        time.Advance(TimeSpan.FromSeconds(198));
        Assert.Equal(PriceError.RateLimited, (await gate.AcquireAsync()).Error);
        time.Advance(TimeSpan.FromSeconds(1));
        var resumed = time.UtcNow;
        for (var i = 0; i < 10; i++)
        {
            Assert.True((await gate.AcquireAsync()).IsOk);
            Assert.Equal(resumed, time.UtcNow);
        }
        Assert.True((await gate.AcquireAsync()).IsOk);
        Assert.Equal(resumed.AddSeconds(5), time.UtcNow);
    }
}
