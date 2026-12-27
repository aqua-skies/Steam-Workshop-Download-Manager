// SN-9 价格通道路由实现（设计 §5 降级矩阵 R1-R7 + §6 LLM 叠加）。
// 组合 ITAD（权威优先）与 LLM（兜底叠加）两条通道，统一缓存与熔断门面。
// 信道：所有下游失败统一为 PriceError；PriceCacheFactoryException 只在缓存工厂内抛（R-A）。
namespace Swdm2.Steam.Prices;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Resilience;

/// <summary>
/// ITAD 优先 + LLM 兜底的价格通道路由。
/// 缓存：ITAD/合并快照走 IPriceCache(Current)；LLM 单源快照走 IPriceCache(Llm)；
/// ItadContext 走 Router 自持旁路（10min，与快照同生命周期：快照工厂内存入）。
/// 熔断：ITAD 取数经 PriceResilience 门面包裹（bucket="itad"，开态→RateLimited）。
/// </summary>
public sealed class PriceChannelRouter : IPriceChannelRouter, IPriceFailureDetailsRouter
{
    private static readonly TimeSpan ContextTtl = TimeSpan.FromMinutes(10);

    private readonly IItadKeySource _keySource;

    private readonly IItadLookupClient _lookup;

    private readonly IItadPriceClient _priceClient;

    private readonly ILlmPriceChannel _llm;

    private readonly IPriceCache _snapshotCache;

    private readonly ITimeProvider _time;

    private readonly ICircuitBreaker? _breaker;

    private readonly ConcurrentDictionary<string, ContextSideEntry> _contexts = new();

    public PriceChannelRouter(
        IItadKeySource keySource,
        IItadLookupClient lookup,
        IItadPriceClient priceClient,
        ILlmPriceChannel llm,
        IPriceCache snapshotCache,
        ITimeProvider time,
        ICircuitBreaker? breaker = null)
    {
        _keySource = keySource ?? throw new ArgumentNullException(nameof(keySource));
        _lookup = lookup ?? throw new ArgumentNullException(nameof(lookup));
        _priceClient = priceClient ?? throw new ArgumentNullException(nameof(priceClient));
        _llm = llm ?? throw new ArgumentNullException(nameof(llm));
        _snapshotCache = snapshotCache ?? throw new ArgumentNullException(nameof(snapshotCache));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _breaker = breaker;
    }

    /// <inheritdoc />
    public Task<Result<PriceBundle, PriceError>> GetSnapshotAsync(
        AppId appId, string? title, CancellationToken ct = default) =>
        GetSnapshotCoreAsync(appId, title, null, ct);

    public async Task<PriceQueryResult> GetSnapshotWithDetailsAsync(
        AppId appId, string? title, CancellationToken ct = default)
    {
        PriceFailureDetails? failure = null;
        var result = await GetSnapshotCoreAsync(appId, title, details => failure = details, ct).ConfigureAwait(false);
        return new PriceQueryResult(result, failure);
    }

    private async Task<Result<PriceBundle, PriceError>> GetSnapshotCoreAsync(
        AppId appId,
        string? title,
        Action<PriceFailureDetails>? reportFailure,
        CancellationToken ct)
    {
        if (appId is null)
        {
            throw new ArgumentNullException(nameof(appId));
        }

        // ① key 未配置：跳过 ITAD，直接 LLM 兜底（R2：未配置不触网络）。
        if (string.IsNullOrWhiteSpace(_keySource.TryGetKey()))
        {
            return await LlmOnlyAsync(appId, title, baselineCurrent: null, itadError: PriceError.KeyNotConfigured, itadFailed: false, reportFailure, ct)
                .ConfigureAwait(false);
        }

        // ② lookup：AppId→uuid（失败 → LLM 兜底）。
        var uuidResult = await _lookup.ResolveUuidAsync(appId, ct).ConfigureAwait(false);
        if (!uuidResult.IsOk)
        {
            return await LlmOnlyAsync(appId, title, baselineCurrent: null, itadError: uuidResult.Error!.Value, itadFailed: true, reportFailure, ct)
                .ConfigureAwait(false);
        }

        var uuid = uuidResult.Value!;

        // ③ ITAD 取数（Current kind 缓存 + 熔断门面）。
        var itadResult = await GetItadSnapshotAsync(appId, uuid, ct).ConfigureAwait(false);
        if (!itadResult.IsOk)
        {
            // R5：ITAD 失败 → LLM 兜底；LLM 也失败 → BothFailed。
            return await LlmOnlyAsync(appId, title, baselineCurrent: null, itadError: itadResult.Error!.Value, itadFailed: true, reportFailure, ct)
                .ConfigureAwait(false);
        }

        var itadSnapshot = itadResult.Value!;

        // ④ 双字段齐全：不调 LLM（省配额），直接返回。
        if (itadSnapshot.Current is not null && itadSnapshot.HistoricalLow is not null)
        {
            return Result<PriceBundle, PriceError>.Ok(new PriceBundle(
                await FillChangeAsync(itadSnapshot, uuid, ct).ConfigureAwait(false),
                TryGetContext(appId),
                LlmSupplemented: false));
        }

        // ⑤ 部分缺失：LLM 补缺失字段（R4 只补不覆盖）。
        var candidate = await TrySupplementAsync(appId, title, itadSnapshot, ct).ConfigureAwait(false);

        LlmPriceCandidate? supplement = null;
        if (candidate is not null)
        {
            var independentSnapshot = candidate.Snapshot with
            {
                Source = PriceSource.LLM,
                IsAuthoritative = false,
                Current = itadSnapshot.Current is null ? candidate.Snapshot.Current : null,
                HistoricalLow = itadSnapshot.HistoricalLow is null ? candidate.Snapshot.HistoricalLow : null,
                Change = PriceChange.None,
            };
            if (independentSnapshot.Current is not null || independentSnapshot.HistoricalLow is not null)
                supplement = candidate with { Snapshot = independentSnapshot };
        }

        return Result<PriceBundle, PriceError>.Ok(new PriceBundle(
            await FillChangeAsync(itadSnapshot, uuid, ct).ConfigureAwait(false),
            TryGetContext(appId),
            LlmSupplemented: supplement is not null) { LlmSupplement = supplement });
    }

    // LLM 单源路径（ITAD 不可用时），含 Llm kind 缓存。
    // itadFailed=true 且 LLM 失败 → BothFailed（R5）；否则透传 LLM 错误。
    private async Task<Result<PriceBundle, PriceError>> LlmOnlyAsync(
        AppId appId,
        string? title,
        Money? baselineCurrent,
        PriceError itadError,
        bool itadFailed,
        Action<PriceFailureDetails>? reportFailure,
        CancellationToken ct)
    {
        var llmResult = await _llm.GetPriceAsync(appId, title, baselineCurrent, ct).ConfigureAwait(false);
        if (!llmResult.IsOk)
        {
            reportFailure?.Invoke(new PriceFailureDetails(itadError, llmResult.Error!.Value, itadFailed));
            return itadFailed
                ? Result<PriceBundle, PriceError>.Fail(PriceError.BothFailed)
                : Result<PriceBundle, PriceError>.Fail(llmResult.Error!.Value);
        }

        // Defend the boundary even when a custom channel supplies a malformed authority flag.
        var snapshot = llmResult.Value!.Snapshot with { Source = PriceSource.LLM, IsAuthoritative = false };

        // Llm kind 缓存（工厂恒返回已有快照，不重取）。
        try
        {
            await _snapshotCache.GetSnapshotAsync(
                $"llm:{appId.Value}",
                PriceCacheKind.Llm,
                _ => Task.FromResult(snapshot),
                ct).ConfigureAwait(false);
        }
        catch (PriceCacheFactoryException)
        {
            // 写缓存失败不影响主结果。
        }

        return Result<PriceBundle, PriceError>.Ok(
            new PriceBundle(snapshot, ItadContext: null, LlmSupplemented: false));
    }

    // ITAD 快照：Current kind 缓存 + 熔断门面（R-A：缓存工厂内失败抛 PriceCacheFactoryException）。
    private async Task<Result<PriceSnapshot, PriceError>> GetItadSnapshotAsync(AppId appId, string uuid, CancellationToken ct)
    {
        var cacheKey = $"itad:{appId.Value}";
        try
        {
            return await _snapshotCache.GetSnapshotAsync(
                cacheKey,
                PriceCacheKind.Current,
                async innerCt =>
                {
                    // 熔断门面包 ITAD 取数（breaker 为 null 时直调，限流由客户端自带的 rate gate 保证）。
                    var packResult = _breaker is null
                        ? await _priceClient.GetOverviewAsync(new[] { uuid }, innerCt).ConfigureAwait(false)
                        : await PriceResilience.ExecuteAsync(
                            _breaker,
                            c => _priceClient.GetOverviewAsync(new[] { uuid }, c),
                            innerCt).ConfigureAwait(false);

                    if (!packResult.IsOk)
                    {
                        throw new PriceCacheFactoryException(packResult.Error!.Value);
                    }

                    var pack = packResult.Value!.FirstOrDefault(p => p.Id == uuid)
                        ?? throw new PriceCacheFactoryException(PriceError.NotFound);

                    // context 随快照工厂同周期落盘（10min 旁路）。
                    if (pack.Context is not null)
                    {
                        _contexts[appId.Value.ToString()] = new ContextSideEntry(pack.Context, _time.UtcNow + ContextTtl);
                    }

                    return pack.Snapshot;
                },
                ct).ConfigureAwait(false);
        }
        catch (PriceCacheFactoryException ex)
        {
            return Result<PriceSnapshot, PriceError>.Fail(ex.Error);
        }
    }

    // 尝试用 LLM 补缺失字段；LLM 不可用/失败 → null（上层降级为不补充，不失败主流程）。
    private async Task<LlmPriceCandidate?> TrySupplementAsync(
        AppId appId, string? title, PriceSnapshot itadSnapshot, CancellationToken ct)
    {
        // 基准=ITAD 当前价（同币种离群判定）；ITAD 无当前价 → 无基线跳过离群。
        var llmResult = await _llm.GetPriceAsync(appId, title, itadSnapshot.Current, ct).ConfigureAwait(false);
        return llmResult.IsOk ? llmResult.Value : null;
    }

    // context 旁路读（过期/缺失 → null，不影响主路径）。
    private ItadPriceContext? TryGetContext(AppId appId) =>
        _contexts.TryGetValue(appId.Value.ToString(), out var e) && e.ExpiryUtc > _time.UtcNow
            ? e.Context
            : null;

    // 填充 Change：history 前两笔 deal 比较；<2 笔或失败 → None（不失败 bundle）。
    private async Task<PriceSnapshot> FillChangeAsync(PriceSnapshot snapshot, string uuid, CancellationToken ct)
    {
        try
        {
            var since = new DateTimeOffset(_time.UtcNow, TimeSpan.Zero).AddDays(-30);
            var history = await _priceClient.GetHistoryAsync(uuid, since, ct).ConfigureAwait(false);
            if (!history.IsOk)
            {
                return snapshot with { Change = PriceChange.None };
            }

            return snapshot with { Change = InferChange(history.Value!) };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            // history 为辅助字段：任何意外不拖垮主快照。
            return snapshot with { Change = PriceChange.None };
        }
    }

    // 最近两笔（按时间倒序）：deal 金额比较 → Increased/Decreased/Steady；不足 2 笔 → None。
    internal static PriceChange InferChange(IReadOnlyList<ItadHistoryEntry> entries)
    {
        if (entries is null || entries.Count < 2)
        {
            return PriceChange.None;
        }

        var latest = entries[0];
        var previous = entries[1];
        if (latest.Deal.Amount > previous.Deal.Amount)
        {
            return PriceChange.Increased;
        }

        if (latest.Deal.Amount < previous.Deal.Amount)
        {
            return PriceChange.Decreased;
        }

        return PriceChange.Steady;
    }

    private sealed class ContextSideEntry
    {
        internal ContextSideEntry(ItadPriceContext context, DateTimeOffset expiryUtc)
        {
            Context = context;
            ExpiryUtc = expiryUtc;
        }

        internal ItadPriceContext Context { get; }

        internal DateTimeOffset ExpiryUtc { get; }
    }
}
