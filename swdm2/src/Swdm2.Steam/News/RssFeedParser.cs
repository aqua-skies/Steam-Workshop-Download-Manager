using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Resilience;

namespace Swdm2.Steam.News;

/// <summary>
/// store RSS 2.0 降级源解析器（SN-7 §5.2；XmlReader 流式、零新依赖）。
/// 诚实语义：
/// - 结构失配（非 XML / 根非 <c>rss</c> / 空载荷）→ <see cref="SteamError.Deserialization"/>
///   （**不把错误页当"0 条"**——社区 games RSS 伪 200 错误页的学费防护）；
/// - 合法 rss 但 0 item → <c>Ok(空)</c>（R-I：确定性答案，不是失败。
///   R-E：<c>Fail(Empty)</c> 不得经 <see cref="ResiliencePipeline"/> 传播——会污染熔断计数）。
/// </summary>
internal static class RssFeedParser
{
    /// <summary>摘要最大字符数（SN-7 §5.4；超出截断加"…"）。</summary>
    internal const int MaxSummaryChars = 200;

    /// <summary>store RSS 条目的来源徽章（§5.2：feedlabel 固定值）。</summary>
    private const string StoreFeedLabel = "Steam 商店";

    private static readonly Regex HtmlTagPattern = new(@"<[^>]*>", RegexOptions.Compiled, TimeSpan.FromSeconds(1));

    private static readonly Regex WhitespacePattern = new(@"\s+", RegexOptions.Compiled, TimeSpan.FromSeconds(1));

    /// <summary>
    /// 解析 RSS 2.0 载荷。失败=<see cref="SteamError.Deserialization"/>；0 条=<c>Ok(空)</c>（R-I）。
    /// </summary>
    /// <param name="xml">RSS 正文（UTF-8 解码后）。</param>
    /// <param name="appId">条目归属 AppId。</param>
    internal static Result<IReadOnlyList<NewsItem>, SteamError> TryParse(string xml, AppId appId)
    {
        ArgumentNullException.ThrowIfNull(appId);
        if (string.IsNullOrWhiteSpace(xml))
            return FailDeserialization();

        var items = new List<NewsItem>();
        try
        {
            using var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Ignore,
                IgnoreWhitespace = true,
            });
            // 根元素必须为 rss（结构失配=Deserialization；非 RSS 载荷不得被判作"0 条"）
            if (!TryMoveToRootElement(reader, out var rootLocalName) || rootLocalName != "rss")
                return FailDeserialization();
            // item 逐条外读：ReadToFollowing 前向查首个 item，其后靠 ReadOuterXml 的落点逐条推进。
            // 教训（SN-9 修复 ①）：不能在 while(Read()) 循环里混用 ReadElementContentAsString——
            // 该调用后 reader 落点已在元素结束标签之后，下一次 Read 会进入下一兄弟的文本子节点，
            // 被 "NodeType!=Element continue" 跳过，造成交替读字段 + 跨 item 吞数据。
            // 教训（SN-9 修复 ②）：ReadToFollowing 内部先 Read() 再匹配，会跳过"当前节点"上的 <item>——
            // ReadOuterXml 落到下一个 <item> 起始标签上时，再调 ReadToFollowing 会错过它。
            // 故首个 item 用 ReadToFollowing 定位；后续 item 直接检查当前节点，不再前向搜索。
            while (reader.ReadToFollowing("item"))
            {
                do
                {
                    var itemXml = reader.ReadOuterXml();
                    var item = ParseItem(XElement.Parse(itemXml), appId);
                    if (item is not null)
                        items.Add(item);
                }
                while (reader.NodeType == XmlNodeType.Element && reader.LocalName == "item");
            }
            // 消费至 EOF：item 之后的非法残余（未闭合等）同样判 Deserialization（与旧行为一致）
            while (reader.Read()) { }
        }
        catch (XmlException)
        {
            return FailDeserialization();
        }
        catch (IOException)
        {
            return FailDeserialization();
        }
        return Result<IReadOnlyList<NewsItem>, SteamError>.Ok(items);
    }

    /// <summary>
    /// HTML/BBCode→安全纯文本，复用正文清理后折叠空白，再按摘要限长截断加"…"。
    /// 失败/空结果=null（诚实标注，不伪造摘要）。
    /// </summary>
    internal static string? StripHtml(string? html, int maxLength = MaxSummaryChars)
    {
        if (string.IsNullOrEmpty(html))
            return null;
        try
        {
            // Strip complete source markup before truncating: a long [url=...]
            // must never be cut into a partial tag/URL exposed on the news card.
            var decoded = BodyText(html);
            if (decoded is null) return null;
            var text = WhitespacePattern.Replace(decoded, " ").Trim();
            if (text.Length == 0)
                return null;
            if (text.Length <= maxLength)
                return text;
            return text.Substring(0, maxLength).TrimEnd() + "…";
        }
        catch (RegexMatchTimeoutException)
        {
            return null; // 超时保护：不伪造摘要
        }
    }

    /// <summary>Safe text only: no active HTML, paragraphs retained, source bounded locally.</summary>
    internal static string? BodyText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        try
        {
            var text = WebUtility.HtmlDecode(value);
            text = Regex.Replace(text, @"<(script|style)\b[^>]*>.*?</\1\s*>", " ", RegexOptions.IgnoreCase | RegexOptions.Singleline, TimeSpan.FromSeconds(1));
            text = Regex.Replace(text, @"<br\b[^>]*>|</?(?:p|div|h[1-6]|li|ul|ol)\b[^>]*>|\[/?(?:p|h[1-6]|list|olist|\*)[^\]]*\]", "\n\n", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
            text = HtmlTagPattern.Replace(text, " ");
            text = Regex.Replace(text, @"\[/?[a-zA-Z][^\]]*\]", " ", RegexOptions.None, TimeSpan.FromSeconds(1));
            text = Regex.Replace(text, @"[^\S\n]+", " ", RegexOptions.None, TimeSpan.FromSeconds(1));
            text = Regex.Replace(text, @"\n\s*\n(?:\s*\n)*", "\n\n", RegexOptions.None, TimeSpan.FromSeconds(1)).Trim();
            return text.Length == 0 ? null : text.Length <= 100_000 ? text : text[..100_000] + "\n\n[来源内容过长，请打开原文继续阅读]";
        }
        catch (RegexMatchTimeoutException) { return null; }
    }

    private static bool TryMoveToRootElement(XmlReader reader, out string localName)
    {
        localName = string.Empty;
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element)
            {
                localName = reader.LocalName;
                return true;
            }
        }
        return false;
    }

    private static NewsItem? ParseItem(XElement item, AppId appId)
    {
        var title = (string?)item.Element("title");
        // 诚实过滤：标题空或主键（guid 缺时 fallback link）不可用 → 丢弃（不伪造条目）
        if (string.IsNullOrWhiteSpace(title))
            return null;
        var link = (string?)item.Element("link");
        var guid = (string?)item.Element("guid");
        var idText = !string.IsNullOrWhiteSpace(guid) ? guid : link;
        if (!NewsId.TryParse(idText, out var id))
            return null;

        var description = (string?)item.Element("description");
        var pubDate = (string?)item.Element("pubDate");
        return new NewsItem(id, appId, title.Trim())
        {
            Summary = StripHtml(description),
            RelatedModIds = NewsWorkshopLinks.Extract(description,
                (string?)item.Element(XName.Get("encoded", "http://purl.org/rss/1.0/modules/content/"))),
            Body = BodyText((string?)item.Element(XName.Get("encoded", "http://purl.org/rss/1.0/modules/content/"))),
            Url = string.IsNullOrWhiteSpace(link) ? null : link.Trim(),
            Author = null, // §5.2：RSS 降级源无作者字段=诚实 null
            PublishedUtc = TryParseRfc822(pubDate), // 失败=null 诚实标注（不伪造时间）
            FeedLabel = StoreFeedLabel,
            Source = NewsSource.StoreRss,
        };
    }

    /// <summary>RFC822（如 "Tue, 07 Oct 2025 12:00:00 GMT"）→ UTC；失败=null（诚实标注）。</summary>
    private static DateTime? TryParseRfc822(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal, out var dto)
            ? dto.UtcDateTime
            : null;
    }

    private static Result<IReadOnlyList<NewsItem>, SteamError> FailDeserialization()
        => Result<IReadOnlyList<NewsItem>, SteamError>.Fail(SteamError.Deserialization);
}
