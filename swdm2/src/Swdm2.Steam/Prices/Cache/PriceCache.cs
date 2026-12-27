// SN-9 PriceCache 实现（R-B：自持旁路状态 + stale-while-revalidate）。
// 设计 §7.1 修订：core AsyncCache 用真实 UtcNow 判过期且无 peek 接口，
// 无法支撑"过期返回旧值"语义 → 本类自持 ConcurrentDictionary 旁路：
//   entry = {Snapshot(clone 出口), ExpiryUtc, SemaphoreSlim(单飞)}
// 过期 → 立即返回旧快照（IsStale 语义由 ttl 状态表达）+ 后台 fire-and-forget 单飞刷新（不阻塞调用方）；
// 首次调用（无 entry）→ 同步 await 工厂，失败即 Result.Fail（无旧值可降级）；
// 有旧值时工厂失败 → Ok(旧值)（R-B 明文：失败不丢上次已知好值）。
// R-A：工厂失败映射为 PriceCacheFactoryException（core 不缓存异常）；Ok 值才缓存。
// 导出用 record `with {}` 克隆（PriceSnapshot 字段图不可变 ⇒ with 即深拷贝）。
namespace Swdm2.Steam.Prices;

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Resilience;

/// <summary>
/// 价格快照缓存（stale-while-revalidate + 单飞刷新）。
/// TTL 由 PriceCacheKind 决定：Current=10min、HistoricalLow=24h、Llm=1h。
/// </summary>
public sealed class PriceCache : IPriceCache
{
    private readonly ITimeProvider _time;

    private readonly ConcurrentDictionary<string, PriceSideEntry> _entries = new();

    /// <summary>后台单飞刷新任务表（key → in-flight Task），供测试观察。</summary>
    private readonly ConcurrentDictionary<string, Task> _pendingRefreshes = new();

    public PriceCache(ITimeProvider time)
    {
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    /// <summary>kind → TTL。</summary>
    internal static TimeSpan TtlOf(PriceCacheKind kind) => kind switch
    {
        PriceCacheKind.Current => TimeSpan.FromMinutes(10),
        PriceCacheKind.HistoricalLow => TimeSpan.FromHours(24),
        PriceCacheKind.Llm => TimeSpan.FromHours(1),
        _ => TimeSpan.FromMinutes(10),
    };

    /// <inheritdoc />
    public async Task<Result<PriceSnapshot, PriceError>> GetSnapshotAsync(
        string key,
        PriceCacheKind kind,
        Func<CancellationToken, Task<PriceSnapshot>> factory,
        CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(key))
        {
            throw new ArgumentException("cache key required", nameof(key));
        }

        ArgumentNullException.ThrowIfNull(factory);

        var ttl = TtlOf(kind);
        var now = _time.UtcNow;

        // 命中且未过期：直接返回（出口克隆，防调用方意外改共享条目）。
        if (_entries.TryGetValue(key, out var fresh) && fresh.GetSnapshot() is { } freshSnapshot && fresh.ExpiryUtc > now)
        {
            return Result<PriceSnapshot, PriceError>.Ok(CloneSnapshot(freshSnapshot));
        }

        // 命中但已过期：返回旧值 + 后台单飞刷新（fire-and-forget，不阻塞调用方）。
        // 先克隆旧值再派发刷新：工厂若同步完成，TriggerRefresh 会立即覆盖 entry 快照，
        // 先取快照保证 R-B 契约（过期=Ok(旧值)）不被时序击穿。
        if (_entries.TryGetValue(key, out var stale) && stale.GetSnapshot() is { } previousSnapshot)
        {
            var staleSnapshot = CloneSnapshot(previousSnapshot);
            _ = TriggerRefresh(key, stale, factory, ttl);
            return Result<PriceSnapshot, PriceError>.Ok(staleSnapshot);
        }

        // An entry can exist before its first successful factory call. It is only
        // a synchronization slot until a snapshot is published, never a cache hit.
        // Keep the slot after failure so concurrent waiters retain the same gate.
        // 首次：同步 await 工厂（entry 单飞锁防并发重复取数），工厂失败=Fail。
        var entry = _entries.GetOrAdd(key, _ => new PriceSideEntry(ttl, _time));
        try
        {
            var snapshot = await entry.SingleFlight(factory, ct).ConfigureAwait(false);
            return Result<PriceSnapshot, PriceError>.Ok(CloneSnapshot(snapshot));
        }
        catch (PriceCacheFactoryException ex)
        {
            return Result<PriceSnapshot, PriceError>.Fail(ex.Error);
        }
        catch (OperationCanceledException)
        {
            return Result<PriceSnapshot, PriceError>.Fail(PriceError.Cancelled);
        }
    }

    /// <summary>测试观察：key 是否有 in-flight 后台刷新任务。</summary>
    internal Task? GetPendingRefreshTask(string key) =>
        _pendingRefreshes.TryGetValue(key, out var t) ? t : null;

    /// <inheritdoc />
    public void Clear()
    {
        foreach (var kv in _entries)
        {
            kv.Value.Dispose();
        }

        _entries.Clear();
        _pendingRefreshes.Clear();
    }

    // 后台刷新：同 key 单飞；失败保留旧值（下次调用再触发刷新）。
    private Task TriggerRefresh(
        string key,
        PriceSideEntry entry,
        Func<CancellationToken, Task<PriceSnapshot>> factory,
        TimeSpan ttl)
    {
        var task = RefreshAsync();
        _pendingRefreshes[key] = task;
        return task;

        async Task RefreshAsync()
        {
            try
            {
                await entry.SingleFlight(factory, CancellationToken.None).ConfigureAwait(false);
                entry.RenewExpiry(_time.UtcNow + ttl);
            }
            catch (PriceCacheFactoryException)
            {
                // R-B：工厂失败不丢旧值；过期状态保持，下次调用会再次触发刷新。
            }
            catch (OperationCanceledException)
            {
                // 后台刷新被取消：保留旧值，不动条目。
            }
            finally
            {
                _pendingRefreshes.TryRemove(key, out _);
            }
        }
    }

    /// <summary>PriceSnapshot 为 sealed record 且字段图全不可变 ⇒ with 克隆等价深拷贝。</summary>
    private static PriceSnapshot CloneSnapshot(PriceSnapshot s) => s with { };
}

/// <summary>旁路条目：快照 + 过期时刻 + 单飞锁。</summary>
internal sealed class PriceSideEntry : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    private PriceSnapshot? _snapshot;

    internal PriceSideEntry(TimeSpan ttl, ITimeProvider time)
    {
        ExpiryUtc = time.UtcNow + ttl;
    }

    internal DateTimeOffset ExpiryUtc { get; private set; }

    // 单飞：同一 key 只允许一个工厂在跑；成功才落盘。
    internal async Task<PriceSnapshot> SingleFlight(
        Func<CancellationToken, Task<PriceSnapshot>> factory,
        CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var snapshot = await factory(ct).ConfigureAwait(false);
            _snapshot = snapshot;
            return snapshot;
        }
        finally
        {
            _gate.Release();
        }
    }

    internal PriceSnapshot? GetSnapshot() => _snapshot;

    internal void RenewExpiry(DateTimeOffset newExpiry) => ExpiryUtc = newExpiry;

    public void Dispose() => _gate.Dispose();
}
