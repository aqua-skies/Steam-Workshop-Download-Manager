using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Swdm2.Core.Caching;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Resilience;
using Swdm2.Steam.Connectivity;
using Swdm2.Steam.Web;

namespace Swdm2.Steam.News;

/// <summary>
/// 新闻数据源客户端（SN-7；主源 ISteamNews + 降级 store RSS，双通道匿名零 key）。
///
/// **架构分层**：
/// 1. 契约=<see cref="INewsSource"/>（NewsError 域错误码；sysfeat S3.2 消费）；
/// 2. 弹性=<see cref="ResiliencePipeline"/>（SteamError 类型化）：
///    主源走 <see cref="ThrottleBuckets.News"/>（§8-B 实测标定 50ms）+ **独立** newsBreaker；
///    RSS 走 <see cref="ThrottleBuckets.Store"/>（同 host store 共享节流串行）+ **独立** rssBreaker；
/// 3. 边界=<see cref="MapError"/>（SteamError→NewsError 纯函数 seam，R-H）。
///
/// **R-E（评审必落实）**：非错误语义的 Fail（如 Empty）**不经** <see cref="ResiliencePipeline"/> 传播
/// （Throttler.cs:225-229 对任何 Fail 都 RecordFailure 会污染熔断计数）——主源/RSS 的空载荷判定
/// 在 pipeline **外**完成：action 一律返 Ok（含空列表），外层按 R-I 归 Ok(空)。
///
/// **R-G**：双 breaker 独立实例（默认自持两份，禁复用 AppHost SharedCircuitBreaker——跨域计数污染）。
///
/// **三层超时**（§8 学费：单发 body 挂起实测 85 分钟，<see cref="HttpClient.Timeout"/> 不覆盖正文读取）：
/// ① client.Timeout=15s；② ResponseHeadersRead + 正文读取独立 linked CTS=10s；
/// ③ 降级总时长≈2×15s+节流。
/// </summary>
public sealed class NewsClient : INewsSource
{
    /// <summary>主源端点（ISteamNews；匿名 200，gid 稳定主键，官方配额 100k/天）。</summary>
    private const string PrimaryEndpoint = "https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/";

    /// <summary>降级源端点模板（store RSS 2.0；CDN max-age=120）。</summary>
    private const string RssEndpointTemplate = "https://store.steampowered.com/feeds/news/app/{0}/";

    /// <summary>Zero requests original formatted contents; positive values make Steam strip links/formatting.
    /// Summary and body are still bounded locally by RssFeedParser (200 / 100000).</summary>
    private const int MaxLength = 0;

    /// <summary>条数上限（§1.1；越界=InvalidConfiguration 前置守卫）。</summary>
    private const int MaxCount = 50;

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly IHttpClientFactory _factory;
    private readonly IAsyncCache<string, NewsPage>? _cache;
    private readonly IThrottler? _throttler;
    private readonly IConnectivityState? _connectivity;
    private readonly ICircuitBreaker _newsBreaker; // R-G：主源独立 breaker
    private readonly ICircuitBreaker _rssBreaker;  // R-G：降级源独立 breaker
    private readonly TimeSpan _timeout;
    private readonly TimeSpan _bodyReadTimeout;
    private readonly TimeSpan _cacheTtl;
    private readonly Func<string, string> _primaryEndpointOverride;
    private readonly Func<AppId, string> _rssEndpointBuilder;

    /// <summary>
    /// 构造；生产装配须注入端点状态、节流器及两个独立熔断器。
    /// </summary>
    /// <param name="factory">HTTP 客户端工厂（指纹头随工厂注入；裸出口属装配侧）。</param>
    /// <param name="cache">可选缓存（null=直连；TTL 默认 10min 单值）。</param>
    /// <param name="throttler">可选节流器（null=Acquire 旁路；生产用 AppHost 单例）。</param>
    /// <param name="newsBreaker">主源 breaker（null=自持独立实例；R-G）。</param>
    /// <param name="rssBreaker">降级源 breaker（null=自持独立实例；R-G）。</param>
    /// <param name="timeout">整体超时（默认 15s）。</param>
    /// <param name="bodyReadTimeout">正文读取超时（默认 10s；§8 学费防护）。</param>
    /// <param name="cacheTtl">缓存存活期（默认 10min）。</param>
    /// <param name="primaryEndpointOverride">主源端点覆盖（测试注入）。</param>
    /// <param name="rssEndpointBuilder">RSS 端点构造（测试注入）。</param>
    /// <param name="connectivity">端点状态；null 仅用于独立测试的门旁路。</param>
    public NewsClient(IHttpClientFactory factory,
        IAsyncCache<string, NewsPage>? cache = null,
        IThrottler? throttler = null,
        ICircuitBreaker? newsBreaker = null, ICircuitBreaker? rssBreaker = null,
        TimeSpan? timeout = null, TimeSpan? bodyReadTimeout = null,
        TimeSpan? cacheTtl = null,
        Func<string, string>? primaryEndpointOverride = null,
        Func<AppId, string>? rssEndpointBuilder = null,
        IConnectivityState? connectivity = null)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory;
        _cache = cache;
        _throttler = throttler;
        _connectivity = connectivity;
        // R-G：双通道 breaker 独立实例（参数=§8-C 候选标定值：阈值3/冷却30s，6/6 组合全 pass）
        _newsBreaker = newsBreaker ?? new CircuitBreaker(SystemTimeProvider.Instance, threshold: 3, cooldownMs: 30_000);
        _rssBreaker = rssBreaker ?? new CircuitBreaker(SystemTimeProvider.Instance, threshold: 3, cooldownMs: 30_000);
        _timeout = timeout ?? TimeSpan.FromSeconds(15);
        _bodyReadTimeout = bodyReadTimeout ?? TimeSpan.FromSeconds(10);
        _cacheTtl = cacheTtl ?? TimeSpan.FromMinutes(10);
        _primaryEndpointOverride = primaryEndpointOverride ?? (_ => PrimaryEndpoint);
        _rssEndpointBuilder = rssEndpointBuilder
            ?? (app => string.Format(CultureInfo.InvariantCulture, RssEndpointTemplate, app.Value));
    }

    /// <inheritdoc/>
    public Task<Result<IReadOnlyList<NewsItem>, NewsError>> FetchAsync(NewsQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        // 前置守卫（§1.1）：Count 越界=InvalidConfiguration，0 请求（不占节流/熔断）
        if (query.Count is < 1 or > MaxCount || query.EndDateUnixSeconds == 0)
            return Task.FromResult(Fail(NewsError.InvalidConfiguration));

        return _cache is null ? FetchUncachedAsync(query, ct) : CachedFetchAsync(query, ct);
    }

    /// <summary>
    /// SteamError→NewsError 边界纯函数（R-H：契约 seam；ResiliencePipeline 内部一律 SteamError，
    /// 对外契约一律 NewsError）。全表可测（internal+InternalsVisibleTo）。
    /// </summary>
    internal static NewsError MapError(SteamError error) => error switch
    {
        SteamError.None => NewsError.None,
        SteamError.RateLimited => NewsError.RateLimited,
        SteamError.Blocked => NewsError.Blocked,
        SteamError.NotFound => NewsError.NotFound,
        SteamError.Network => NewsError.Network,
        SteamError.Timeout => NewsError.Timeout,
        SteamError.Cancelled => NewsError.Cancelled,
        SteamError.Deserialization => NewsError.Deserialization,
        SteamError.InvalidConfiguration => NewsError.InvalidConfiguration,
        // 债务：core 补 NewsError.CircuitOpen 后改回直映射——R-H 临时映射 A（CircuitOpen→RateLimited）
        SteamError.CircuitOpen => NewsError.RateLimited,
        // 新闻域 N/A 的下载域码统一归 Network（不丢错、不伪造语义）
        _ => NewsError.Network,
    };

    /// <summary>降级矩阵（§5.1，12 行）：真错误→回落 RSS；确定/配置类→不降级。</summary>
    internal static bool ShouldFallBack(NewsError error) => error switch
    {
        NewsError.RateLimited => true,
        NewsError.Blocked => true,
        NewsError.Timeout => true,
        NewsError.Network => true,
        NewsError.Deserialization => true,
        NewsError.NotFound => true,
        // Cancelled=用户意图；InvalidConfiguration=配置确定性错误；Empty/None=非错误语义——均不降级
        _ => false,
    };

    private async Task<Result<IReadOnlyList<NewsItem>, NewsError>> CachedFetchAsync(
        NewsQuery query, CancellationToken ct)
    {
        var cache = _cache!;
        // GetOrAddAsync 不吞工厂异常（Core C5 契约：工厂异常不缓存失败，原样抛出）；
        // 此处捕获转回 Fail——FetchAsync 契约禁止向消费者抛异常（缓存路径与直连路径语义一致）。
        // 空列表缓存=负缓存（R-I：空是确定性答案，10min 内不重复占配额）。
        try
        {
            var page = await cache.GetOrAddAsync(query.CacheKey,
                async token =>
                {
                    var result = await FetchUncachedAsync(query, token).ConfigureAwait(false);
                    if (!result.IsOk)
                        throw new NewsSourceException(result.Error ?? NewsError.None);
                    return new NewsPage(result.Value!);
                }, _cacheTtl, ct).ConfigureAwait(false);
            return Ok((page ?? throw new NewsSourceException(NewsError.None)).Items);
        }
        catch (NewsSourceException ex)
        {
            return Fail(ex.Error);
        }
    }

    /// <summary>缓存外取数：主源→（按矩阵）降级 RSS（R-E：Ok 含空列表=确定性答案，不降级）。</summary>
    private async Task<Result<IReadOnlyList<NewsItem>, NewsError>> FetchUncachedAsync(
        NewsQuery query, CancellationToken ct)
    {
        // 主源：news 桶 + _newsBreaker（R-G）
        var primary = IsReachable(EndpointKind.Api)
            ? await ResiliencePipeline.ExecuteAsync(
            ThrottleBuckets.News, _throttler, _newsBreaker,
            _ => CoreFetchPrimaryAsync(query, ct), ct).ConfigureAwait(false)
            : Result<IReadOnlyList<NewsItem>, SteamError>.Fail(SteamError.Network);
        if (primary.IsOk)
            // R-E/R-I：action 返 Ok（含空列表）——空载荷判定在 pipeline 外，不经 Fail 传播
            return MapToNewsResult(primary);

        var primaryError = MapError(primary.Error ?? SteamError.None);
        if (!ShouldFallBack(primaryError))
            return Fail(primaryError);
        // RSS is a latest-news feed with no enddate capability. Returning it here would
        // present the same first page as an older page and make pagination dishonest.
        if (query.EndDateUnixSeconds is not null) return Fail(primaryError);

        // 降级：store 桶（同 host 共享节流串行）+ _rssBreaker（R-G 独立实例）
        if (!IsReachable(EndpointKind.Store)) return Fail(NewsError.BothSourcesFailed);
        var rss = await ResiliencePipeline.ExecuteAsync(
            ThrottleBuckets.Store, _throttler, _rssBreaker,
            _ => CoreFetchRssAsync(query, ct), ct).ConfigureAwait(false);
        if (rss.IsOk)
            return MapToNewsResult(rss);
        // Cancellation remains caller intent, rather than a two-source outage.
        return Fail(rss.Error == SteamError.Cancelled ? NewsError.Cancelled : NewsError.BothSourcesFailed);
    }

    private bool IsReachable(EndpointKind endpoint) => _connectivity is null
        || (_connectivity.Current.TryGetValue(endpoint, out var status)
            && status.Reach is Reachability.Direct or Reachability.ViaProxy);

    private async Task<Result<IReadOnlyList<NewsItem>, SteamError>> CoreFetchPrimaryAsync(
        NewsQuery query, CancellationToken ct)
    {
        var clientResult = _factory.CreateClient();
        if (!clientResult.IsOk)
            return Result<IReadOnlyList<NewsItem>, SteamError>.Fail(clientResult.Error ?? SteamError.None);
        using var client = clientResult.Value!;
        client.Timeout = _timeout;

        var builder = new UriBuilder(_primaryEndpointOverride(PrimaryEndpoint))
        {
            Query = BuildPrimaryQuery(query),
        };

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(_timeout);
        HttpResponseMessage response;
        try
        {
            // ResponseHeadersRead：头到即返回，正文读取超时由 bodyCts 独立覆盖（§8 学费）
            response = await client.GetAsync(builder.Uri, HttpCompletionOption.ResponseHeadersRead, cts.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return Result<IReadOnlyList<NewsItem>, SteamError>.Fail(SteamError.Timeout);
        }
        catch (OperationCanceledException)
        {
            return Result<IReadOnlyList<NewsItem>, SteamError>.Fail(SteamError.Cancelled);
        }
        catch (HttpRequestException)
        {
            return Result<IReadOnlyList<NewsItem>, SteamError>.Fail(SteamError.Network);
        }
        using (response)
        {
            if (!response.IsSuccessStatusCode)
                return Result<IReadOnlyList<NewsItem>, SteamError>.Fail(MapHttpStatus(response.StatusCode));
            try
            {
                // ② body-read 超时：client.Timeout 不覆盖 ResponseHeadersRead 之后的正文读取
                using var bodyCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                bodyCts.CancelAfter(_bodyReadTimeout);
                var bytes = await response.Content.ReadAsByteArrayAsync(bodyCts.Token).ConfigureAwait(false);
                var payload = JsonSerializer.Deserialize<SteamNewsResponse>(bytes, JsonOptions);
                // R-E：空载荷在 pipeline action 内=Ok(空)（不过 Fail 传播污染熔断）
                var items = MapPrimaryItems(payload, query.AppId);
                return Result<IReadOnlyList<NewsItem>, SteamError>.Ok(items);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return Result<IReadOnlyList<NewsItem>, SteamError>.Fail(SteamError.Timeout);
            }
            catch (OperationCanceledException)
            {
                return Result<IReadOnlyList<NewsItem>, SteamError>.Fail(SteamError.Cancelled);
            }
            catch (HttpRequestException)
            {
                // 正文传输中断（连接中途断开）
                return Result<IReadOnlyList<NewsItem>, SteamError>.Fail(SteamError.Network);
            }
            catch (JsonException)
            {
                return Result<IReadOnlyList<NewsItem>, SteamError>.Fail(SteamError.Deserialization);
            }
        }
    }

    private async Task<Result<IReadOnlyList<NewsItem>, SteamError>> CoreFetchRssAsync(
        NewsQuery query, CancellationToken ct)
    {
        var clientResult = _factory.CreateClient();
        if (!clientResult.IsOk)
            return Result<IReadOnlyList<NewsItem>, SteamError>.Fail(clientResult.Error ?? SteamError.None);
        using var client = clientResult.Value!;
        client.Timeout = _timeout;
        var rssUrl = _rssEndpointBuilder(query.AppId);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(_timeout);
        HttpResponseMessage response;
        try
        {
            response = await client.GetAsync(rssUrl, HttpCompletionOption.ResponseHeadersRead, cts.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return Result<IReadOnlyList<NewsItem>, SteamError>.Fail(SteamError.Timeout);
        }
        catch (OperationCanceledException)
        {
            return Result<IReadOnlyList<NewsItem>, SteamError>.Fail(SteamError.Cancelled);
        }
        catch (HttpRequestException)
        {
            return Result<IReadOnlyList<NewsItem>, SteamError>.Fail(SteamError.Network);
        }
        using (response)
        {
            if (!response.IsSuccessStatusCode)
                return Result<IReadOnlyList<NewsItem>, SteamError>.Fail(MapHttpStatus(response.StatusCode));
            try
            {
                using var bodyCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                bodyCts.CancelAfter(_bodyReadTimeout);
                var bytes = await response.Content.ReadAsByteArrayAsync(bodyCts.Token).ConfigureAwait(false);
                // store RSS=UTF-8（XML 声明编码由 XmlReader 尊显式处理，此处按字节直传解析）
                var xml = Encoding.UTF8.GetString(bytes);
                return RssFeedParser.TryParse(xml, query.AppId);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return Result<IReadOnlyList<NewsItem>, SteamError>.Fail(SteamError.Timeout);
            }
            catch (OperationCanceledException)
            {
                return Result<IReadOnlyList<NewsItem>, SteamError>.Fail(SteamError.Cancelled);
            }
            catch (HttpRequestException)
            {
                return Result<IReadOnlyList<NewsItem>, SteamError>.Fail(SteamError.Network);
            }
        }
    }

    /// <summary>ISteamNews 查询串构造：maxlength=0 保留原始链接和段落，本地限长；不抓取外部页面。</summary>
    private static string BuildPrimaryQuery(NewsQuery query)
    {
        var sb = new StringBuilder();
        sb.Append("appid=").Append(Uri.EscapeDataString(
            query.AppId.Value.ToString(CultureInfo.InvariantCulture)));
        sb.Append("&count=").Append(query.Count.ToString(CultureInfo.InvariantCulture));
        sb.Append("&maxlength=").Append(MaxLength.ToString(CultureInfo.InvariantCulture));
        if (query.EndDateUnixSeconds is { } enddate)
            sb.Append("&enddate=").Append(enddate.ToString(CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(query.Language))
            sb.Append("&l=").Append(Uri.EscapeDataString(query.Language.Trim()));
        if (!string.IsNullOrWhiteSpace(query.Feeds))
            sb.Append("&feeds=").Append(Uri.EscapeDataString(query.Feeds.Trim()));
        return sb.ToString();
    }

    /// <summary>主源载荷映射（§5.1 诚实过滤：gid 缺陷/空标题/坏 unix 时间→丢弃；全坏→Ok(空)）。</summary>
    internal static IReadOnlyList<NewsItem> MapPrimaryItems(SteamNewsResponse? payload, AppId appId)
    {
        var raw = payload?.AppNews?.NewsItems;
        if (raw is null or { Count: 0 })
            return Array.Empty<NewsItem>(); // R-I：0 条=Ok(空)（确定性答案）
        var items = new List<NewsItem>(raw.Count);
        foreach (var i in raw)
        {
            // gid 缺陷 → 丢弃（NewsId 守卫：主键不可缺）
            if (i is null || !NewsId.TryParse(i.Gid, out var id))
                continue;
            // 空标题 → 丢弃（UI 主文本不可造假）
            if (string.IsNullOrWhiteSpace(i.Title))
                continue;
            // 坏 unix 时间 → 该条丢弃（时间为主排序键；RSS 通道才允许 null 诚实标注）
            if (i.Date is null or <= 0)
                continue;
            DateTime published;
            try
            {
                published = DateTimeOffset.FromUnixTimeSeconds(i.Date.Value).UtcDateTime;
            }
            catch (ArgumentOutOfRangeException)
            {
                continue;
            }
            items.Add(new NewsItem(id, appId, i.Title!.Trim())
            {
                Body = RssFeedParser.BodyText(i.Contents),
                RelatedModIds = NewsWorkshopLinks.Extract(i.Contents),
                Summary = RssFeedParser.StripHtml(i.Contents), // HTML/BBCode 清理后截断 200（§5.4）
                Url = string.IsNullOrWhiteSpace(i.Url) ? null : i.Url!.Trim(),
                Author = string.IsNullOrWhiteSpace(i.Author) ? null : i.Author!.Trim(),
                PublishedUtc = published,
                FeedLabel = string.IsNullOrWhiteSpace(i.FeedLabel) ? null : i.FeedLabel!.Trim(),
                Source = NewsSource.SteamNews,
            });
        }
        return items;
    }

    private static Result<IReadOnlyList<NewsItem>, NewsError> MapToNewsResult(
        Result<IReadOnlyList<NewsItem>, SteamError> result)
        => result.MapError(MapError);

    private static SteamError MapHttpStatus(HttpStatusCode status) => status switch
    {
        HttpStatusCode.TooManyRequests => SteamError.RateLimited,
        HttpStatusCode.Forbidden => SteamError.Blocked,
        HttpStatusCode.NotFound => SteamError.NotFound,
        _ => SteamError.Network,
    };

    private static Result<IReadOnlyList<NewsItem>, NewsError> Fail(NewsError error)
        => Result<IReadOnlyList<NewsItem>, NewsError>.Fail(error);

    private static Result<IReadOnlyList<NewsItem>, NewsError> Ok(IReadOnlyList<NewsItem> items)
        => Result<IReadOnlyList<NewsItem>, NewsError>.Ok(items);

    /// <summary>缓存失败不缓存的传播异常（AsyncCache 工厂失败语义；同 Workshop 源模式）。</summary>
    private sealed class NewsSourceException(NewsError error) : Exception($"news source: {error}")
    {
        public NewsError Error { get; } = error;
    }
}

/// <summary>ISteamNews 响应载荷（D4 同构：appnews.newsitems[]）。</summary>
internal sealed class SteamNewsResponse
{
    [JsonPropertyName("appnews")]
    public SteamNewsAppNews? AppNews { get; set; }
}

internal sealed class SteamNewsAppNews
{
    [JsonPropertyName("newsitems")]
    public List<SteamNewsItem>? NewsItems { get; set; }
}

internal sealed class SteamNewsItem
{
    [JsonPropertyName("gid")]
    public string? Gid { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("author")]
    public string? Author { get; set; }

    [JsonPropertyName("contents")]
    public string? Contents { get; set; }

    /// <summary>发布时间（unix 秒；坏值→该条丢弃）。</summary>
    [JsonPropertyName("date")]
    public long? Date { get; set; }

    [JsonPropertyName("feedlabel")]
    public string? FeedLabel { get; set; }
}
