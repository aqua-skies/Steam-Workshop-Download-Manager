using Swdm2.Core.Domain;
using Swdm2.Steam.News;
using Xunit;

namespace Swdm2.Steam.Tests.News;

public sealed class NewsWorkshopLinksTests
{
    [Theory]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/?id=1", 1UL)]
    [InlineData("http://steamcommunity.com/workshop/filedetails?id=18446744073709551615&l=english", ulong.MaxValue)]
    [InlineData("https://STEAMCOMMUNITY.COM/sharedfiles/filedetails/?l=schinese&id=00042#section", 42UL)]
    public void Accepts_Only_Absolute_Workshop_Links(string url, ulong expected)
    {
        Assert.True(NewsWorkshopLinks.TryParse(url, out var id));
        Assert.Equal(expected, id.Value);
    }

    [Theory]
    [InlineData("https://steamcommunity.com.evil.test/sharedfiles/filedetails/?id=1")]
    [InlineData("https://steamcommunity.com@evil.test/sharedfiles/filedetails/?id=1")]
    [InlineData("https://evil@steamcommunity.com/sharedfiles/filedetails/?id=1")]
    [InlineData("https://steamcommunity.com./sharedfiles/filedetails/?id=1")]
    [InlineData("https://steamcommunity.com:8443/sharedfiles/filedetails/?id=1")]
    [InlineData("//steamcommunity.com/sharedfiles/filedetails/?id=1")]
    [InlineData("steam://url/CommunityFilePage/1")]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/extra?id=1")]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/?id=0")]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/?id=-1")]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/?id=+1")]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/?id=18446744073709551616")]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/?id=1&id=1")]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/?id=1&ID=2")]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/?id=1&%69d=2")]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/?%69d=1")]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/?id=%31")]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/??id=1")]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/?id=1;id=2")]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/?id=1%26id%3d2")]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/?id=1.0")]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/?id= 1")]
    [InlineData("https://steamcommunity.com/sharedfiles/filedetails/?l=english")]
    public void Rejects_Host_Identity_And_Query_Ambiguity(string url)
        => Assert.False(NewsWorkshopLinks.TryParse(url, out _));

    [Fact]
    public void Extracts_Original_Html_And_Bbcode_Before_Body_Stripping_And_Deduplicates()
    {
        const string content = """
            <a href="https://steamcommunity.com/sharedfiles/filedetails/?id=42&amp;l=english">Item</a>
            [url=https://steamcommunity.com/workshop/filedetails/?id=42]Duplicate[/url]
            [url]https://steamcommunity.com/workshop/filedetails/?id=43[/url]
            <a href="https://steamcommunity.com.evil.test/sharedfiles/filedetails/?id=44">Bad</a>
            <script>https://steamcommunity.com/sharedfiles/filedetails/?id=45</script>
            <img src="https://steamcommunity.com/sharedfiles/filedetails/?id=46">
            """;
        var ids = NewsWorkshopLinks.Extract(content);
        Assert.Equal(new ulong[] { 42, 43 }, ids.Select(id => id.Value));
        var payload = new SteamNewsResponse { AppNews = new SteamNewsAppNews { NewsItems = new()
        { new SteamNewsItem { Gid = "1", Title = "News", Date = 1760000000, Contents = content } } } };
        var item = Assert.Single(NewsClient.MapPrimaryItems(payload, new AppId(4000)));
        Assert.Equal(ids, item.RelatedModIds);
        Assert.DoesNotContain("id=42", item.Body!);
    }

    [Fact]
    public void Rss_Uses_Both_Source_Fields_Without_Changing_Body_Summary_Semantics()
    {
        const string xml = """
            <rss xmlns:content="http://purl.org/rss/1.0/modules/content/"><channel><item><title>News</title><guid>1</guid>
            <description><![CDATA[<a href="https://steamcommunity.com/sharedfiles/filedetails/?id=1">Summary</a>]]></description>
            <content:encoded><![CDATA[[url=https://steamcommunity.com/workshop/filedetails/?id=2]Body[/url]]]></content:encoded>
            </item></channel></rss>
            """;
        var item = Assert.Single(RssFeedParser.TryParse(xml, new AppId(4000)).Value!);
        Assert.Equal(new ulong[] { 1, 2 }, item.RelatedModIds.Select(id => id.Value));
        Assert.Equal("Summary", item.Summary);
        Assert.Equal("Body", item.Body);
    }
}
