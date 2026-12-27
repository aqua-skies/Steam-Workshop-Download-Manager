using System.Net;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.News;
using Xunit;

namespace Swdm2.Steam.Tests.News;

/// <summary>
/// SN-7 RssFeedParser 直测（internal+InternalsVisibleTo；解析器零新依赖、XmlReader 流式）。
/// 全 [Theory]+InlineData。诚实语义：结构失配=Deserialization（伪 200 错误页学费）；
/// 合法 rss 0 item=Ok(空)（R-I）；guid 缺失=link fallback；pubDate 失败=null 诚实标注。
/// </summary>
[Trait("Category", "News")]
public class RssFeedParserTests
{
    private const string RssFullPayload = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<rss version=""2.0""><channel><title>Team Fortress 2 News</title><link>https://store.steampowered.com/news/app/440/</link><description>Official TF2 news</description>
<item><title>Patch Notes</title><link>https://steamcommunity.com/games/440/announcements/detail/123</link><guid>guid-123</guid><pubDate>Tue, 07 Oct 2025 12:00:00 GMT</pubDate><description>&lt;p&gt;Fixed &amp; improved&lt;/p&gt;&lt;br/&gt;More details</description></item>
<item><title>Maintenance</title><link>https://steamcommunity.com/games/440/announcements/detail/456</link><guid>guid-456</guid><pubDate>Wed, 08 Oct 2025 09:15:00 +0200</pubDate><description><![CDATA[<b>Scheduled</b> downtime]]></description></item>
</channel></rss>";

    private const string RssNoItems = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<rss version=""2.0""><channel><title>TF2 News</title><link>https://store.steampowered.com/news/app/440/</link><description>none</description></channel></rss>";

    private const string RssHtmlErrorPage = @"<html><body>Maintenance page</body></html>";

    private const string RssNotRssRoot = @"<feed><channel><item><title>X</title></item></channel></feed>";

    private const string RssMalformed = @"<rss version=""2.0""><channel><item><title>Unclosed";

    private const string RssFallbackGuidPayload = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<rss version=""2.0""><channel><title>Ch</title>
<item><title>NoGuid</title><link>https://steamcommunity.com/games/440/announcements/detail/789</link><pubDate>Thu, 09 Oct 2025 00:00:00 GMT</pubDate><description>desc</description></item>
<item><title>NoLinkNoGuid</title><pubDate>Thu, 09 Oct 2025 00:00:00 GMT</pubDate></item>
<item><title></title><link>https://x.example/y</link></item>
</channel></rss>";

    /// <summary>摘要超长（250 字符纯文本）→ 截断 200 + "…"。</summary>
    private const string RssLongSummaryPayload = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<rss version=""2.0""><channel><title>Ch</title>
<item><title>Long</title><link>https://store.steampowered.com/news/app/440/</link><guid>guid-long</guid><pubDate>Tue, 07 Oct 2025 12:00:00 GMT</pubDate><description><![CDATA[" + LongText + @"]]></description></item>
</channel></rss>";

    private const string LongText = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    private static readonly AppId App = new(440);

    [Theory]
    [InlineData(RssFullPayload)]
    public void FullPayload_MapsAllFields(string xml)
    {
        var result = RssFeedParser.TryParse(xml, App);
        Assert.True(result.IsOk);
        var items = result.Value!;
        Assert.Equal(2, items.Count);
        var first = items[0];
        Assert.Equal("guid-123", first.Id.Value);
        Assert.Equal(440, first.AppId.Value);
        Assert.Equal("Patch Notes", first.Title);
        Assert.Equal("Fixed & improved More details", first.Summary);
        Assert.Equal("https://steamcommunity.com/games/440/announcements/detail/123", first.Url);
        Assert.Null(first.Author); // §5.2：RSS 无作者字段=诚实 null
        Assert.Equal(new DateTime(2025, 10, 7, 12, 0, 0, DateTimeKind.Utc), first.PublishedUtc);
        Assert.Equal("Steam 商店", first.FeedLabel);
        Assert.Equal(NewsSource.StoreRss, first.Source);
        Assert.Empty(first.Tags);
        Assert.Equal(new DateTime(2025, 10, 8, 7, 15, 0, DateTimeKind.Utc), items[1].PublishedUtc);
        Assert.Equal("Scheduled downtime", items[1].Summary);
    }

    [Theory]
    [InlineData(RssHtmlErrorPage)]   // 非 XML（伪 200 错误页）
    [InlineData(RssNotRssRoot)]      // 合法 XML 但根非 rss
    [InlineData(RssMalformed)]       // 烂 XML（未闭合）
    [InlineData("")]                 // 空载荷
    [InlineData("   ")]              // 空白载荷
    public void StructuralFailure_ReturnsDeserialization(string xml)
    {
        var result = RssFeedParser.TryParse(xml, App);
        Assert.False(result.IsOk);
        Assert.Equal(SteamError.Deserialization, result.Error);
    }

    [Theory]
    [InlineData(RssNoItems)]
    [InlineData(@"<?xml version=""1.0""?><rss version=""2.0""><channel></channel></rss>")]
    public void EmptyChannel_ReturnsOkEmpty(string xml)
    {
        var result = RssFeedParser.TryParse(xml, App);
        Assert.True(result.IsOk); // R-I：0 条=确定性答案，不是失败
        Assert.Empty(result.Value!);
    }

    [Theory]
    [InlineData(RssFallbackGuidPayload)]
    public void GuidFallback_AndDroppedItems(string xml)
    {
        var result = RssFeedParser.TryParse(xml, App);
        Assert.True(result.IsOk);
        var item = Assert.Single(result.Value!);
        Assert.Equal("NoGuid", item.Title);
        Assert.Equal("https://steamcommunity.com/games/440/announcements/detail/789", item.Id.Value); // guid 缺→link fallback
        Assert.Equal(item.Id.Value, item.Url);
        Assert.Null(item.Author);
        Assert.NotNull(item.PublishedUtc);
        Assert.Equal("Steam 商店", item.FeedLabel);
    }

    [Theory]
    [InlineData(RssLongSummaryPayload)]
    public void OverlongSummary_TruncatesWithEllipsis(string xml)
    {
        var result = RssFeedParser.TryParse(xml, App);
        Assert.True(result.IsOk);
        var item = Assert.Single(result.Value!);
        Assert.NotNull(item.Summary);
        Assert.Equal(201, item.Summary!.Length); // 200 字符 + "…"
        Assert.EndsWith("…", item.Summary);
        Assert.StartsWith(new string('A', 100), item.Summary);
    }

    [Theory]
    [InlineData("<rss version=\"2.0\"><channel><item><title>BadDate</title><link>https://x.example/</link><pubDate>not a date</pubDate></item></channel></rss>")]
    public void BadPubDate_NullsDateButKeepsItem(string xml)
    {
        var result = RssFeedParser.TryParse(xml, App);
        Assert.True(result.IsOk);
        var item = Assert.Single(result.Value!);
        Assert.Null(item.PublishedUtc); // 诚实标注，不丢弃（§5.2：RSS 时间可空）
        Assert.Equal("BadDate", item.Title);
    }
}
