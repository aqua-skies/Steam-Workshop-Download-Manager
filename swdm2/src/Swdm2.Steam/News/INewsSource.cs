using Swdm2.Core.Domain;
using Swdm2.Core.Results;

namespace Swdm2.Steam.News;

/// <summary>
/// 新闻数据源契约（SN-7；sysfeat S3.2 消费本契约）。
/// 错误类型=<see cref="NewsError"/>（core C1 真源：不复用 <c>SteamError</c>——任务书/sysfeat 中
/// 引用 <c>SteamError</c> 为笔误，新闻域失败传播一律走 <c>Result&lt;T, NewsError&gt;</c>）。
/// 双通道匿名零 key：主源 ISteamNews（api.steampowered.com）+ 降级源 store RSS。
/// 语义：**空列表=确定性答案**（Ok(空)，R-E/R-I），不代表失败。
/// </summary>
public interface INewsSource
{
    /// <summary>
    /// 拉取新闻列表：主源 ISteamNews，失败按降级矩阵（§5.1）回落 store RSS。
    /// </summary>
    /// <param name="query">查询参数（必填）。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>Ok=条目快照（可为空，确定性答案）；Fail=<see cref="NewsError"/> 域错误码。</returns>
    Task<Result<IReadOnlyList<NewsItem>, NewsError>> FetchAsync(NewsQuery query, CancellationToken ct = default);
}

/// <summary>
/// 新闻查询参数（SN-7 §1.1）。record 不可变。
/// </summary>
public sealed record NewsQuery
{
    /// <summary>Exclusive upper Unix-second bound (Steam enddate); null means the first page.</summary>
    public uint? EndDateUnixSeconds { get; init; }
    /// <summary>应用 Id（必填；<see cref="AppId"/> 构造守卫非 0）。</summary>
    public required AppId AppId { get; init; }

    /// <summary>条数，[1,50]，默认 20（越界=InvalidConfiguration 前置守卫，0 请求）。</summary>
    public int Count { get; init; } = 20;

    /// <summary>语言（ISteamNews <c>l</c> 参数；null/空白=省略，走端点默认）。</summary>
    public string? Language { get; init; }

    /// <summary>订阅源过滤（ISteamNews <c>feeds</c> 参数；null/空白=省略）。</summary>
    public string? Feeds { get; init; }

    /// <summary>Every request dimension participates; first page and cursor pages never alias.</summary>
    public string CacheKey => System.Text.Json.JsonSerializer.Serialize(new
    {
        AppId = AppId.Value, Count, Language = Language?.Trim() ?? string.Empty,
        Feeds = Feeds?.Trim() ?? string.Empty, EndDateUnixSeconds
    });
}

/// <summary>缓存页载体（IAsyncCache 深拷贝出口契约 C5——api_cache 污染学费的断言化）。</summary>
public sealed record NewsPage(IReadOnlyList<NewsItem> Items);
