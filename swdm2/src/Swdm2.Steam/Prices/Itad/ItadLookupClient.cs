// SN-9 ITAD lookup 客户端实现（lookup/id/shop/61/v1）。
// 请求形态实活核验：POST，body = 裸 JSON 数组 ["app/4000"]，
// 响应 = 按商店条目 ID 索引的对象（null 表示无映射）。
// uuid 映射稳定 → core IAsyncCache<string,string> 缓存 7 天（R-A：uuid 缓存走 core，
// 失败不缓存——core 工厂返回 null 会被负缓存，故失败经异常信道 Result 缺席时直接返回）。
namespace Swdm2.Steam.Prices;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Swdm2.Core.Caching;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Resilience;

/// <summary>
/// AppId → ITAD uuid 解析客户端。构造注入 HttpClient（sysfeat 提供裸 client，
// 不复用 Steam 域指纹头 client——ITAD 是 key 认证的常规 API）。
/// </summary>
public sealed class ItadLookupClient : IItadLookupClient
{
    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private readonly IItadKeySource? _keySource;
    private readonly IItadRateGate _rateGate;
    private readonly ICircuitBreaker? _breaker;
    private readonly IAsyncCache<string, string> _uuidCache;

    /// <param name="http">裸 HttpClient（超时由装配方配置）。</param>
    /// <param name="uuidCache">core 通用缓存（uuid TTL建议 7 天，由调用方/装配配置 TTL）。</param>
    public ItadLookupClient(
        HttpClient http,
        string baseUrl,
        IItadKeySource? keySource,
        IItadRateGate rateGate,
        ICircuitBreaker? breaker,
        IAsyncCache<string, string> uuidCache)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _baseUrl = baseUrl ?? throw new ArgumentNullException(nameof(baseUrl));
        _keySource = keySource;
        _rateGate = rateGate ?? throw new ArgumentNullException(nameof(rateGate));
        _breaker = breaker;
        _uuidCache = uuidCache ?? throw new ArgumentNullException(nameof(uuidCache));
    }

    /// <inheritdoc />
    public Task<Result<string, PriceError>> ResolveUuidAsync(AppId appId, CancellationToken ct = default)
    {
        if (appId is null)
        {
            throw new ArgumentNullException(nameof(appId));
        }

        return ResolveUuidInternalAsync(appId, ct);
    }

    private async Task<Result<string, PriceError>> ResolveUuidInternalAsync(AppId appId, CancellationToken ct)
    {
        var cacheKey = $"itad:uuid:{appId.Value}";
        var shopItem = $"app/{appId.Value.ToString(CultureInfo.InvariantCulture)}";
        var body = JsonSerializer.Serialize(new[] { shopItem });

        // R-A：core 缓存工厂信道不承载 Result——失败映射为 PriceCacheFactoryException 抛出，
        // core AsyncCache 对工厂抛异常不缓存（只缓存 null 的负缓存），抛出直接传播。
        // 外层 try 把它转回 Result<,> 失败。
        string? uuid;
        try
        {
            uuid = await _uuidCache.GetOrAddAsync(
                cacheKey,
                async token => await FetchUuidAsync(shopItem, body, token).ConfigureAwait(false) ?? string.Empty,
                ItadApiConstants.UuidCacheTtl,
                ct).ConfigureAwait(false);
        }
        catch (PriceCacheFactoryException ex)
        {
            return Result<string, PriceError>.Fail(ex.Error);
        }

        return string.IsNullOrEmpty(uuid)
            ? Result<string, PriceError>.Fail(PriceError.NotFound)
            : Result<string, PriceError>.Ok(uuid);
    }

    // 返回 null = 该 app 无 ITAD uuid 映射（lookup 返回空位）。
    // 抛 PriceCacheFactoryException 承载通道失败（R-A 异常信道）。
    private async Task<string?> FetchUuidAsync(string shopItem, string jsonBody, CancellationToken ct)
    {
        var response = _breaker is null
            ? await ItadHttp.SendAsync(_http, _baseUrl, ItadApiConstants.LookupIdPath, isPost: true, jsonBody, queryString: null, _keySource, _rateGate, ct).ConfigureAwait(false)
            : await PriceResilience.ExecuteAsync(
                _breaker,
                token => ItadHttp.SendAsync(_http, _baseUrl, ItadApiConstants.LookupIdPath, isPost: true, jsonBody, queryString: null, _keySource, _rateGate, token),
                ct).ConfigureAwait(false);

        if (!response.IsOk)
        {
            throw new PriceCacheFactoryException(response.Error!.Value);
        }

        try
        {
            using var document = JsonDocument.Parse(response.Value!.Body);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new JsonException("Expected lookup map keyed by shop item ID.");
            if (!document.RootElement.TryGetProperty(shopItem, out var value)
                || value.ValueKind == JsonValueKind.Null) return null;
            if (value.ValueKind != JsonValueKind.String)
                throw new JsonException("Expected a game UUID string or null.");
            var uuid = value.GetString()?.Trim();
            return string.IsNullOrEmpty(uuid) ? null : uuid;
        }
        catch (JsonException ex)
        {
            // R2：解析失败映射 Deserialization，计入熔断。
            throw new PriceCacheFactoryException(PriceError.Deserialization, "ITAD lookup 响应解析失败", ex);
        }

    }
}
