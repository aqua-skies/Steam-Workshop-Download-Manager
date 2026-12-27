using Swdm2.Core.Caching;

namespace Swdm2.Core.Tests.Caching;

/// <summary>
/// C6.1 每实例默认 TTL 验收（设计 core_c4_c6_design.md §3.1）：构造注入 defaultTtl 后
/// GetOrAddAsync 可省略逐调用 ttl；逐调用与实例默认均无 TTL 时抛 ArgumentException（防静默无限缓存）。
/// </summary>
public sealed class AsyncCacheDefaultTtlTests
{
    /// <summary>验收判据（C6.1）：无实例默认 + 不传逐调用 ttl = ArgumentException，不静默无限缓存。</summary>
    [Fact]
    public async Task No_Default_And_No_Call_Ttl_Throws_ArgumentException()
    {
        var cache = new AsyncCache<string, MutableItem>();

        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await cache.GetOrAddAsync("k", _ => Task.FromResult(new MutableItem { Name = "v" })));
    }

    /// <summary>
    /// 验收判据（C6.1）：实例默认 TTL 注入成功——省略逐调用 ttl 时按默认 TTL 缓存：
    /// 第二次调用命中（默认 TTL 生效），默认 TTL 过期后重算（非无限缓存）。
    /// 参数最小可测值——50ms，经验复验纪律（沿用 AsyncCacheTests 既有先例）。
    /// </summary>
    [Fact]
    public async Task Default_Ttl_Applies_When_Call_Omits_Ttl()
    {
        var cache = new AsyncCache<string, MutableItem>(defaultTtl: TimeSpan.FromMilliseconds(50));
        var calls = 0;

        var first = await cache.GetOrAddAsync("k", _ => { calls++; return Task.FromResult(new MutableItem { Name = "v1" }); });
        var second = await cache.GetOrAddAsync("k", _ => { calls++; return Task.FromResult(new MutableItem { Name = "v2" }); });
        Assert.Equal(1, calls); // 第二次命中=默认 TTL 已注入（未传逐调用 ttl 仍被缓存）
        Assert.Equal("v1", second!.Name);

        await Task.Delay(120); // 默认 TTL（50ms）过期
        var third = await cache.GetOrAddAsync("k", _ => { calls++; return Task.FromResult(new MutableItem { Name = "v3" }); });
        Assert.Equal(2, calls); // 过期后重算=默认 TTL 真实生效（不是无限期缓存）
        Assert.Equal("v3", third!.Name);
    }

    private sealed class MutableItem
    {
        public string Name { get; set; } = string.Empty;
    }
}
