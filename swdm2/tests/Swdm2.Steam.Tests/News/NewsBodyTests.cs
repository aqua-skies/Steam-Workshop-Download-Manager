using Swdm2.Core.Domain;
using Swdm2.Steam.News;
using Xunit;

namespace Swdm2.Steam.Tests.News;

public sealed class NewsBodyTests
{
    [Fact]
    public void Summary_Strips_Complete_Long_Bbcode_Url_Before_The_200Character_Cut()
    {
        var contents = new string('a', 190) + " [url=https://example.com/" + new string('x', 500)
            + "]Visible linked words[/url][list][*]More text[/list]";
        var summary = RssFeedParser.StripHtml(contents)!;
        Assert.Equal(201, summary.Length);
        Assert.EndsWith("…", summary);
        Assert.Contains("Visible", summary);
        Assert.DoesNotContain("[", summary);
        Assert.DoesNotContain("]", summary);
        Assert.DoesNotContain("https", summary);
        Assert.DoesNotContain("example.com", summary);
    }

    [Fact]
    public void Full_Source_Request_Does_Not_Remove_The_Local_Body_Limit()
    {
        var body = RssFeedParser.BodyText("[p]" + new string('a', 100_001) + "[/p]")!;
        Assert.StartsWith(new string('a', 100_000), body);
        Assert.Equal(new string('a', 100_000) + "\n\n[来源内容过长，请打开原文继续阅读]", body);
    }

    [Fact]
    public void Body_Preserves_Paragraphs_And_Removes_Active_Markup_Without_Card_Truncation()
    {
        var longText = new string('x', 500);
        var body = RssFeedParser.BodyText("<p>First &amp; safe</p><script>bad()</script>[h2]Second[/h2]<p>" + longText + "</p>");
        Assert.Contains("First & safe", body!);
        Assert.Contains("\n\n", body!);
        Assert.Contains(longText, body!);
        Assert.DoesNotContain("bad()", body!);
        Assert.DoesNotContain("[h2]", body!);
    }

    [Fact]
    public void Primary_Mapping_Keeps_Source_Body_And_Short_Card_Summary()
    {
        var text = new string('q', 800);
        var payload = new SteamNewsResponse { AppNews = new SteamNewsAppNews { NewsItems = new()
        { new SteamNewsItem { Gid = "123", Title = "Update", Date = 1760000000, Contents = "<p>Start</p><p>" + text + "</p>" } } } };
        var item = Assert.Single(NewsClient.MapPrimaryItems(payload, new AppId(4000)));
        Assert.Contains(text, item.Body!);
        Assert.Contains("\n\n", item.Body!);
        Assert.True(item.Summary!.Length <= 201);
    }

    [Fact]
    public void Rss_Description_Is_Only_Summary_Encoded_Content_Is_Body()
    {
        var xml = "<rss xmlns:content='http://purl.org/rss/1.0/modules/content/'><channel><item><title>A</title><guid>1</guid><description>Short</description><content:encoded><![CDATA[<p>Long</p><p>Article</p>]]></content:encoded></item><item><title>B</title><guid>2</guid><description>Excerpt only</description></item></channel></rss>";
        var items = RssFeedParser.TryParse(xml, new AppId(4000)).Value!;
        Assert.Equal("Long\n\nArticle", items[0].Body);
        Assert.Equal("Short", items[0].Summary);
        Assert.Null(items[1].Body);
    }
}
