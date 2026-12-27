using System.Net;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.News;
using Swdm2.Steam.Web;
using Xunit;

namespace Swdm2.Steam.Tests.News;

/// <summary>
/// SN-7 白天在线 2 族（真实双通道；同 SteamWebApiOnlineTests 门：
/// [Category=Online] + SWDM2_SKIP_ONLINE=1 可跳，不假绿）。
/// 零账号零 key：ISteamNews 匿名 200 + store RSS 匿名 200（域上任回执已证本机直连可用）。
/// </summary>
[Trait("Category", "Online")]
public class NewsClientOnlineTests
{
    private static bool ShouldSkipOnline => Environment.GetEnvironmentVariable("SWDM2_SKIP_ONLINE") == "1";

    private static void Skip()
    {
        if (ShouldSkipOnline)
            Console.WriteLine("[ONLINE-SKIP] SWDM2_SKIP_ONLINE=1");
    }

    /// <summary>在线族 1：主源 ISteamNews 真实匿名拉取+载荷映射（440=TF2 / 730=CS2）。</summary>
    [Theory]
    [InlineData(440)]
    [InlineData(730)]
    public async Task Online_PrimarySteamNews_MapsRealItems(int appIdValue)
    {
        Skip();
        if (ShouldSkipOnline) return;
        var client = new NewsClient(new PlainHttpClientFactory());
        var query = new NewsQuery { AppId = new AppId(appIdValue), Count = 5 };
        var result = await client.FetchAsync(query, CancellationToken.None);
        Assert.True(result.IsOk);
        Assert.NotNull(result.Value);
        Assert.All(result.Value!, i =>
        {
            Assert.Equal(NewsSource.SteamNews, i.Source);
            Assert.False(string.IsNullOrWhiteSpace(i.Id.Value));
            Assert.False(string.IsNullOrWhiteSpace(i.Title));
            Assert.NotNull(i.PublishedUtc);
        });
    }

    /// <summary>在线族 2：主源不可达→降级 store RSS 真实匿名解析（降级矩阵端到端核实）。</summary>
    [Theory]
    [InlineData(440)]
    public async Task Online_StoreRss_FallbackPath(int appIdValue)
    {
        Skip();
        if (ShouldSkipOnline) return;
        // 主源指向不可达回环端口：连接拒绝→Network→降级（生产端点不变，仅测试注入）
        var client = new NewsClient(new PlainHttpClientFactory(),
            timeout: TimeSpan.FromSeconds(10), bodyReadTimeout: TimeSpan.FromSeconds(10),
            primaryEndpointOverride: _ => "http://127.0.0.1:1/never-reachable");
        var query = new NewsQuery { AppId = new AppId(appIdValue), Count = 5 };
        var result = await client.FetchAsync(query, CancellationToken.None);
        Assert.True(result.IsOk);
        Assert.NotNull(result.Value);
        Assert.All(result.Value!, i => Assert.Equal(NewsSource.StoreRss, i.Source));
    }

    /// <summary>裸 HttpClient 工厂（真实出口；指纹头属装配侧，在线测试不消费）。</summary>
    private sealed class PlainHttpClientFactory : Swdm2.Steam.Web.IHttpClientFactory
    {
        public Result<HttpClient, SteamError> CreateClient()
            => Result<HttpClient, SteamError>.Ok(new HttpClient());
    }
}
