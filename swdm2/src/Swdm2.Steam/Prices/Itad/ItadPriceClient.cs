// SN-9 ITAD 价格客户端实现（overview/v2 + history/v2）。
// 请求形态实活核验（steamnet_v2_report_01.md）：
//   overview/v2 = POST /games/overview/v2?country=CN，body=裸 JSON 数组 ["uuid",…]
//   history/v2  = GET /games/history/v2?id=<uuid>&country=CN&since=<完整 ISO8601>
// R-C：请求 country=CN；响应币种非 CNY → 以 country=US 重试一次（消耗令牌），
//   标 CurrencyFallback=true/EffectiveCountry="US"/EffectiveCurrency=实际值；
//   仍非 USD → 用实际币种保留 CurrencyFallback=true。
// R2：403→KeyNotConfigured（不熔不断不重试）；429→RateLimited；5xx/4xx→Network；
//   解析失败→Deserialization（计熔断）；空流水/空位条目不失败。
namespace Swdm2.Steam.Prices;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Resilience;

/// <summary>
/// ITAD overview/history 客户端。构造注入裸 HttpClient（sysfeat 提供；
// 不复用 Steam 指纹头 client——ITAD 是 key 认证常规 API）。
/// </summary>
public sealed class ItadPriceClient : IItadPriceClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private readonly IItadKeySource? _keySource;
    private readonly IItadRateGate _rateGate;
    private readonly ICircuitBreaker? _breaker;
    private readonly ITimeProvider _time;
    private readonly string _country;
    private readonly string _preferredCurrency;

    public ItadPriceClient(
        HttpClient http,
        string baseUrl,
        IItadKeySource? keySource,
        IItadRateGate rateGate,
        ICircuitBreaker? breaker,
        ITimeProvider time,
        string country = "CN",
        string preferredCurrency = "CNY")
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _baseUrl = baseUrl ?? throw new ArgumentNullException(nameof(baseUrl));
        _keySource = keySource;
        _rateGate = rateGate ?? throw new ArgumentNullException(nameof(rateGate));
        _breaker = breaker;
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _country = country?.Trim().ToUpperInvariant() ?? throw new ArgumentNullException(nameof(country));
        _preferredCurrency = preferredCurrency?.Trim().ToUpperInvariant() ?? throw new ArgumentNullException(nameof(preferredCurrency));
        if (_country.Length != 2 || _country.Any(c => c is < 'A' or > 'Z')) throw new ArgumentException("Invalid ISO country.", nameof(country));
        if (_preferredCurrency.Length != 3 || _preferredCurrency.Any(c => c is < 'A' or > 'Z')) throw new ArgumentException("Invalid ISO currency.", nameof(preferredCurrency));
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<ItadPricePack>, PriceError>> GetOverviewAsync(
        IReadOnlyList<string> uuids,
        CancellationToken ct = default)
    {
        if (uuids is null)
        {
            throw new ArgumentNullException(nameof(uuids));
        }

        if (uuids.Count == 0)
        {
            return Task.FromResult(Result<IReadOnlyList<ItadPricePack>, PriceError>.Fail(PriceError.InvalidConfiguration));
        }

        return GetOverviewInternalAsync(uuids, ct);
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<ItadHistoryEntry>, PriceError>> GetHistoryAsync(
        string uuid,
        DateTimeOffset since,
        CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(uuid))
        {
            throw new ArgumentException("uuid 不能为空", nameof(uuid));
        }

        return GetHistoryInternalAsync(uuid, since, ct);
    }

    private async Task<Result<IReadOnlyList<ItadPricePack>, PriceError>> GetOverviewInternalAsync(
        IReadOnlyList<string> uuids,
        CancellationToken ct)
    {
        var body = JsonSerializer.Serialize(uuids);

        // Currency is only a preference: ITAD accepts country, and response money remains untouched.
        var first = await SendOverviewAsync(body, $"country={_country}", ct).ConfigureAwait(false);
        if (!first.IsOk)
        {
            return Result<IReadOnlyList<ItadPricePack>, PriceError>.Fail(first.Error!.Value);
        }

        var firstPacks = ParseOverview(first.Value!.Body, requestedCountry: _country);
        if (firstPacks is null)
        {
            return Result<IReadOnlyList<ItadPricePack>, PriceError>.Fail(PriceError.Deserialization);
        }

        // ② R-C 货币回退：响应币种 != CNY（以第一条非空币种判定）→ country=US 重试一次
        if (_country == "CN" && _preferredCurrency == "CNY" && !IsExpectedCurrency(firstPacks, "CNY"))
        {
            var second = await SendOverviewAsync(body, "country=US", ct).ConfigureAwait(false);
            if (second.IsOk)
            {
                var secondPacks = ParseOverview(second.Value!.Body, requestedCountry: "US");
                if (secondPacks is not null)
                {
                    // 回退成功（消耗一个令牌）：标 CurrencyFallback=true，币种记实际值。
                    return Result<IReadOnlyList<ItadPricePack>, PriceError>.Ok(
                        WithPreferences(MarkFallback(secondPacks, effectiveCountry: "US", expectedCurrency: "USD"), uuids));
                }
            }

            // 回退失败/解析失败：降级用首包（保持 CurrencyFallback=false），不失败整次查询。
            return Result<IReadOnlyList<ItadPricePack>, PriceError>.Ok(WithPreferences(firstPacks, uuids));
        }

        return Result<IReadOnlyList<ItadPricePack>, PriceError>.Ok(WithPreferences(firstPacks, uuids));
    }

    private IReadOnlyList<ItadPricePack> WithPreferences(IReadOnlyList<ItadPricePack> packs, IReadOnlyList<string> uuids)
        => AlignToRequest(packs.ToList(), uuids).Select(pack => pack with
        {
            Context = pack.Context with
            {
                RequestedCountry = _country,
                PreferredCurrency = _preferredCurrency,
                EffectiveCountry = pack.Context.CurrencyFallback ? pack.Context.EffectiveCountry : _country,
                EffectiveCurrency = pack.Snapshot.Current?.Currency ?? pack.Snapshot.HistoricalLow?.Currency ?? "未知"
            }
        }).ToArray();

    private async Task<Result<IReadOnlyList<ItadHistoryEntry>, PriceError>> GetHistoryInternalAsync(
        string uuid,
        DateTimeOffset since,
        CancellationToken ct)
    {
        var sinceIso = since.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);
        var query = $"id={Uri.EscapeDataString(uuid)}&country={_country}&since={Uri.EscapeDataString(sinceIso)}";

        var response = _breaker is null
            ? await ItadHttp.SendAsync(_http, _baseUrl, ItadApiConstants.HistoryPath, isPost: false, jsonBody: null, query, _keySource, _rateGate, ct).ConfigureAwait(false)
            : await PriceResilience.ExecuteAsync(
                _breaker,
                token => ItadHttp.SendAsync(_http, _baseUrl, ItadApiConstants.HistoryPath, isPost: false, jsonBody: null, query, _keySource, _rateGate, token),
                ct).ConfigureAwait(false);

        if (!response.IsOk)
        {
            return Result<IReadOnlyList<ItadHistoryEntry>, PriceError>.Fail(response.Error!.Value);
        }

        var entries = ParseHistory(response.Value!.Body);
        if (entries is null)
        {
            return Result<IReadOnlyList<ItadHistoryEntry>, PriceError>.Fail(PriceError.Deserialization);
        }

        // 稳定排序：按时间降序（最新在前），调用方取前两位算 Change 方向。
        var ordered = entries
            .OrderByDescending(e => e.TimestampUtc)
            .ToArray();
        return Result<IReadOnlyList<ItadHistoryEntry>, PriceError>.Ok(ordered);
    }

    private async Task<Result<ItadResponse, PriceError>> SendOverviewAsync(string jsonBody, string queryString, CancellationToken ct)
    {
        return _breaker is null
            ? await ItadHttp.SendAsync(_http, _baseUrl, ItadApiConstants.OverviewPath, isPost: true, jsonBody, queryString, _keySource, _rateGate, ct).ConfigureAwait(false)
            : await PriceResilience.ExecuteAsync(
                _breaker,
                token => ItadHttp.SendAsync(_http, _baseUrl, ItadApiConstants.OverviewPath, isPost: true, jsonBody, queryString, _keySource, _rateGate, token),
                ct).ConfigureAwait(false);
    }

    // 解析 overview 响应：{"prices":[{id, current:{shop,price,cut,url,timestamp}, lowest:{price}}, …]}
    // 返回 null = 响应结构不符合契约（Deserialization）；逐条字段宽容：缺字段=null。
    internal List<ItadPricePack>? ParseOverview(string body, string requestedCountry)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);

            if (!doc.RootElement.TryGetProperty("prices", out var pricesArr)
            || pricesArr.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var packs = new List<ItadPricePack>();
        foreach (var entry in pricesArr.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var id = entry.TryGetProperty("id", out var idEl) && idEl.ValueKind == JsonValueKind.String
                ? idEl.GetString()
                : null;

            var currentObj = GetObject(entry, "current");
            var lowestObj = GetObject(entry, "lowest");

            var money = currentObj is not null ? TryGetMoney(currentObj.Value, "price") : null;
            var lowMoney = lowestObj is not null ? TryGetMoney(lowestObj.Value, "price") : null;

            var fetchedAt = currentObj is not null
                ? TryGetTimestamp(currentObj.Value, "timestamp")
                : null;
            var finalFetchedAt = fetchedAt ?? new DateTimeOffset(_time.UtcNow, TimeSpan.Zero);

            var shopObj = currentObj is not null ? GetObject(currentObj.Value, "shop") : null;
            var shopId = shopObj is not null ? TryGetString(shopObj.Value, "id") : null;
            var shopName = shopObj is not null ? TryGetString(shopObj.Value, "name") : null;
            var cut = currentObj is not null ? TryGetInt32(currentObj.Value, "cut") : null;
            var url = currentObj is not null ? TryGetUri(currentObj.Value, "url") : null;

            var snapshot = new PriceSnapshot(PriceSource.Itad, finalFetchedAt, isAuthoritative: true)
            {
                Current = money,
                HistoricalLow = lowMoney,
            };

            var context = new ItadPriceContext
            {
                ShopId = shopId,
                ShopName = shopName,
                CutPercent = cut,
                RegularPrice = currentObj is not null ? TryGetMoney(currentObj.Value, "regular") : null,
                DealFlag = currentObj is not null ? TryGetString(currentObj.Value, "flag") : null,
                Url = url,
                CurrentAsOf = fetchedAt,
                EffectiveCountry = requestedCountry,
                EffectiveCurrency = money?.Currency ?? lowMoney?.Currency ?? "CNY",
                CurrencyFallback = false,
            };

            packs.Add(new ItadPricePack(snapshot, context) { Id = id });
        }

            return packs;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // 响应条目按 uuids 顺序对齐：按 entry.id 匹配；缺失的 uuid 产出空字段 pack（不失败）。
    internal static IReadOnlyList<ItadPricePack> AlignToRequest(List<ItadPricePack> packs, IReadOnlyList<string> uuids)
    {
        var byId = packs.Where(p => !string.IsNullOrEmpty(p.Id)).ToDictionary(p => p.Id!);
        var result = new List<ItadPricePack>(uuids.Count);
        foreach (var uuid in uuids)
        {
            result.Add(byId.TryGetValue(uuid, out var hit)
                ? hit
                : EmptyPack(uuid));
        }

        return result;
    }

    // R-C：给回退后的条目打标。expectedCurrency 匹配则 EffectiveCurrency=实际值；
    // 仍不匹配则同样用实际值（CurrencyFallback=true 表明非请求币种）。
    private static IReadOnlyList<ItadPricePack> MarkFallback(List<ItadPricePack> packs, string effectiveCountry, string expectedCurrency)
    {
        for (var i = 0; i < packs.Count; i++)
        {
            var p = packs[i];
            var actual = p.Context.EffectiveCurrency;
            packs[i] = p with
            {
                Context = p.Context with
                {
                    EffectiveCountry = effectiveCountry,
                    CurrencyFallback = true,
                    EffectiveCurrency = string.IsNullOrEmpty(actual) ? expectedCurrency : actual,
                },
            };
        }

        return packs;
    }

    // R-C 币种判定：所有条目币种缺失或首条非空币种 != expected 都视为需要回退。
    private static bool IsExpectedCurrency(List<ItadPricePack> packs, string expectedCurrency)
    {
        foreach (var p in packs)
        {
            var c = p.Context.EffectiveCurrency;
            if (string.IsNullOrEmpty(c))
            {
                continue;
            }

            return string.Equals(c, expectedCurrency, StringComparison.OrdinalIgnoreCase);
        }

        // 无任何币种信息：视作符合（空条目不该触发回退消耗令牌）。
        return true;
    }

    // history 响应宽容解析：主形态 = 顶层数组 [{timestamp, shop{id,name}, deal{price, regular, cut}}]；
    // 也容忍 deal 平铺在 "deals" 数组里的嵌套形态。解析失败整体 null（Deserialization）。
    private List<ItadHistoryEntry>? ParseHistory(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);

            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var entries = new List<ItadHistoryEntry>();
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                // 嵌套形态：item.deals[] 每条是一笔流水。
                if (item.TryGetProperty("deals", out var dealsArr) && dealsArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var deal in dealsArr.EnumerateArray())
                    {
                        var e = ParseHistoryEntry(deal);
                        if (e is not null)
                        {
                            entries.Add(e);
                        }
                    }

                    continue;
                }

                var entry = ParseHistoryEntry(item);
                if (entry is not null)
                {
                    entries.Add(entry);
                }
            }

            return entries;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static ItadHistoryEntry? ParseHistoryEntry(JsonElement item)
    {
        var dealObj = GetObject(item, "deal");
        if (dealObj is null)
        {
            // deal 平铺形态（price 直接在条目上）也兼容。
            var flatMoney = TryGetMoney(item, "price");
            if (flatMoney is null)
            {
                return null;
            }

            return new ItadHistoryEntry(
                TryGetTimestamp(item, "timestamp") ?? DateTimeOffset.MinValue,
                TryGetString(item, "shop") is { } flatShop ? flatShop : null,
                TryGetString(item, "shop"),
                flatMoney,
                null,
                null);
        }

        var deal = dealObj.Value;
        var money = TryGetMoney(deal, "price");
        if (money is null)
        {
            return null;
        }

        var shopObj = GetObject(item, "shop") ?? GetObject(deal, "shop");
        var ts = TryGetTimestamp(item, "timestamp") ?? TryGetTimestamp(deal, "timestamp") ?? DateTimeOffset.MinValue;
        return new ItadHistoryEntry(
            ts,
            shopObj is not null ? TryGetString(shopObj.Value, "id") : null,
            shopObj is not null ? TryGetString(shopObj.Value, "name") : null,
            money,
            TryGetMoney(deal, "regular"),
            TryGetInt32(deal, "cut"));
    }

    private static ItadPricePack EmptyPack(string uuid)
    {
        // 时间戳对齐 core 契约（Offset==Zero）：fetch 失败的空包也必须给出合法时间。
        var fetchedAt = new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var snapshot = new PriceSnapshot(PriceSource.Unknown, fetchedAt, isAuthoritative: false);
        var context = new ItadPriceContext
        {
            EffectiveCountry = "CN",
            EffectiveCurrency = "CNY",
            CurrencyFallback = false,
        };
        return new ItadPricePack(snapshot, context) { Id = uuid };
    }

    // ===== JSON 小工具 =====

    private static JsonElement? GetObject(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.Object ? el : null;

    // price 节点形态：{amount:"36.99", amountInt:3699, currency:"USD"}
    // 金额取值：amountInt/100m 优先；amount 字符串 parse 为交叉校验（不一致以 amountInt 为准）。
    internal static Money? TryGetMoney(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var priceEl) || priceEl.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return TryParseMoney(priceEl);
    }

    internal static Money? TryParseMoney(JsonElement priceEl)
    {
        string? currency = priceEl.TryGetProperty("currency", out var curEl)
            && curEl.ValueKind == JsonValueKind.String
                ? curEl.GetString()
                : null;
        if (string.IsNullOrWhiteSpace(currency))
        {
            return null;
        }

        decimal amount;
        long amountInt = 0;
        decimal amountDec = 0m;
        bool hasAmountInt = priceEl.TryGetProperty("amountInt", out var aiEl)
            && aiEl.ValueKind == JsonValueKind.Number
            && aiEl.TryGetInt64(out amountInt);
        bool hasAmountStr = priceEl.TryGetProperty("amount", out var aEl)
            && aEl.ValueKind == JsonValueKind.String
            && decimal.TryParse(
                aEl.GetString(),
                NumberStyles.Number | NumberStyles.AllowCurrencySymbol,
                CultureInfo.InvariantCulture,
                out amountDec);

        if (hasAmountInt)
        {
            amount = amountInt / 100m;
        }
        else if (hasAmountStr)
        {
            amount = amountDec;
        }
        else
        {
            return null;
        }

        try
        {
            return new Money(amount, currency!.Trim());
        }
        catch (ArgumentException)
        {
            // 非法金额/币种码：该字段置空，不失败整条解析。
            return null;
        }
    }

    internal static DateTimeOffset? TryGetTimestamp(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var s = el.GetString();
        if (string.IsNullOrEmpty(s))
        {
            return null;
        }

        // AdjustToUniversal 保证 Offset==Zero（core PriceSnapshot 硬性校验）。
        return DateTimeOffset.TryParse(
            s,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var ts)
            ? ts
            : null;
    }

    private static string? TryGetString(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String
            ? el.GetString()
            : null;

    private static int? TryGetInt32(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var el)
            && el.ValueKind == JsonValueKind.Number
            && el.TryGetInt32(out var v)
                ? v
                : null;

    private static Uri? TryGetUri(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var el)
            && el.ValueKind == JsonValueKind.String
            && Uri.TryCreate(el.GetString(), UriKind.Absolute, out var uri)
                ? uri
                : null;
}
