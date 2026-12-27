using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Web;
using Swdm2.Steam.Workshop;
using Xunit;

namespace Swdm2.Steam.Tests.Workshop;

/// <summary>
/// D9.2/t68 社区 HTML 工坊浏览源解析回归：
/// 真实快照（2026-10-04 抓取 steamcommunity.com/workshop/browse?appid=550)
/// =30 真实 L4D2 工坊条目（PublishedFileId/标题/预览图）。
/// 样本=离线快照文件（快照随 Steam 页面结构变化需重抓；解析失败=源端
/// SteamError.Deserialization 明确错误态不静默）。
/// </summary>
public sealed class CommunityBrowseSourceTests
{
    private const string SnapshotResourceName =
        "Swdm2.Steam.Tests.Workshop.browse_l4d2_snapshot.html";

    private static string LoadSnapshot()
    {
        var dir = Path.GetDirectoryName(typeof(CommunityBrowseSourceTests).Assembly.Location)!;
        var file = Path.Combine(dir, "Workshop", "browse_l4d2_snapshot.html");
        if (!File.Exists(file)
            && Path.GetDirectoryName(dir) is { } parent)
            file = Path.Combine(parent, "Workshop", "browse_l4d2_snapshot.html");
        return File.Exists(file)
            ? File.ReadAllText(file, System.Text.Encoding.UTF8)
            : throw new FileNotFoundException("snapshot missing: " + file);
    }

    /// <summary>真实快照解析=30 条真实 id+标题+预览图。</summary>
    [Fact]
    public void ParseEntries_RealSnapshot_Gets_Real_Items()
    {
        var html = LoadSnapshot();
        var entries = CommunityWorkshopBrowseSource.ParseEntries(html, new AppId(550));

        Assert.Equal(30, entries.Count);
        Assert.All(entries, e => Assert.False(string.IsNullOrEmpty(e.Title)));
        Assert.All(entries, e => Assert.False(string.IsNullOrEmpty(e.Id)));
        Assert.All(entries, e => Assert.False(string.IsNullOrEmpty(e.PreviewImageUrl)));
        Assert.All(entries, e => Assert.Equal(WorkshopPreviewSource.CommunityHtml,e.Preview.Source));
    }

    /// <summary>条目 Id=真实 PublishedFileId(数字字符串=下载链可直接消费）。</summary>
    [Fact]
    public void ParseEntries_Ids_Are_PublicationIds()
    {
        var entries = CommunityWorkshopBrowseSource.ParseEntries(LoadSnapshot(), new AppId(550));

        Assert.Contains(entries, e => e.Id == "2121557118");
        Assert.Contains(entries, e => e.Title.Contains("Improved Blood Textures"));
        Assert.All(entries, e => Assert.True(long.TryParse(e.Id, out _)));
    }

    /// <summary>去重保序（同 id 重复出现=只留首条）。</summary>
    [Fact]
    public void ParseEntries_Dedupes_Keeps_First()
    {
        var html = LoadSnapshot();
        var first = CommunityWorkshopBrowseSource.ParseEntries(html, new AppId(550));
        var doubled = CommunityWorkshopBrowseSource.ParseEntries(html + html, new AppId(550));

        Assert.Equal(first.Count, doubled.Count);
        Assert.Equal(first[0].Id, doubled[0].Id);
    }

    /// <summary>空/坏 HTML=0 条（不抛=失败语义交 Result.Fail 处理）。</summary>
    [Fact]
    public void ParseEntries_Empty_Html_Returns_Zero()
    {
        Assert.Empty(CommunityWorkshopBrowseSource.ParseEntries(string.Empty, new AppId(550)));
        Assert.Empty(CommunityWorkshopBrowseSource.ParseEntries("<html>broken</html>", new AppId(550)));
    }

    /// <summary>记录请求 PathAndQuery 并回放快照 HTML 的处理器（FetchAsync 离线验收）。</summary>
    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly string _html;
        public string? LastQuery { get; private set; }

        public RecordingHandler(string html) => _html = html;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken ct)
        {
            LastQuery = request.RequestUri?.PathAndQuery;
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_html, System.Text.Encoding.UTF8, "text/html")
            };
            return Task.FromResult(response);
        }
    }

    /// <summary>同程序集直测 internal BuildBrowseQueryString 的工厂桩（仿 StoreSearch 源测试）。</summary>
    private sealed class StubFactory : IHttpClientFactory
    {
        private readonly HttpMessageHandler _handler;
        public StubFactory(HttpMessageHandler handler) => _handler = handler;
        // disposeHandler:false=源 using 可释放客户端而不杀共享处理器
        public Result<HttpClient, SteamError> CreateClient() =>
            Result<HttpClient, SteamError>.Ok(new HttpClient(_handler, disposeHandler: false));
    }

    /// <summary>
    /// SN-1:SortKey→端点 URL 排序参数映射三分量；Title=无服务端排序键→保持
    /// 端点默认（totaluniquesubscribers）+ LastSortDegraded 诚实降级标注
    /// （端点序不造假；客户端重排=App 域 VM 职责 C3）。
    /// </summary>
    [Theory]
    [InlineData(WorkshopBrowseSortKey.Subscribers, "totaluniquesubscribers", false)]
    [InlineData(WorkshopBrowseSortKey.UpdatedAt, "mostrecent", false)]
    [InlineData(WorkshopBrowseSortKey.Title, "totaluniquesubscribers", true)]
    public async Task SortKey_Maps_To_Endpoint_Sort_Param_And_Degrades_Honestly(
        WorkshopBrowseSortKey sortKey, string expectedSortParam, bool degrades)
    {
        // 纯函数直测（internal static=同程序集测试可见；C1）
        var query = new WorkshopBrowseQuery(SearchText: "550", Page: 1, PageSize: 100, SortKey: sortKey);
        var queryStr = CommunityWorkshopBrowseSource.BuildBrowseQueryString(query);
        Assert.Contains("appid=550&", queryStr);
        Assert.Contains("browsesort=" + expectedSortParam, queryStr);
        Assert.Contains("sort=" + expectedSortParam, queryStr);
        Assert.Contains("actualsort=" + expectedSortParam, queryStr);
        Assert.Contains("&p=1", queryStr);
        Assert.Contains("&numm=100", queryStr);

        // 端到端（快照 HTML 回放；无缓存路径）
        var handler = new RecordingHandler(LoadSnapshot());
        var source = new CommunityWorkshopBrowseSource(new StubFactory(handler));
        var result = await source.FetchAsync(query);
        Assert.True(result.IsOk);
        Assert.NotNull(handler.LastQuery);
        Assert.Contains("appid=550", handler.LastQuery!);
        Assert.Contains("browsesort=" + expectedSortParam, handler.LastQuery!);
        Assert.Contains("sort=" + expectedSortParam, handler.LastQuery!);
        Assert.Contains("actualsort=" + expectedSortParam, handler.LastQuery!);

        // 端点序保持=结果 Id 序与 ParseEntries（快照）序一致（Title 也不造假重排；C5）
        Assert.Equal(
            CommunityWorkshopBrowseSource.ParseEntries(LoadSnapshot(), new AppId(550)).Select(e => e.Id),
            result.Value!.Select(e => e.Id));

        // 诚实降级标注（Title=置标志=排序未服务端化；其余键=null=真实映射）
        Assert.Equal((WorkshopBrowseSortKey?)(degrades ? sortKey : null), source.LastSortDegraded);
    }

    /// <summary>
    /// SN-2 守护：默认 SortKey=Subscribers=与服务端端点默认 totaluniquesubscribers
    /// 口径统一（默认查询直走端点默认序，无降级、无客户端排序）。
    /// </summary>
    [Fact]
    public void Default_SortKey_Is_Subscribers_Aligned_With_Endpoint()
    {
        var query = new WorkshopBrowseQuery(SearchText: "550");
        Assert.Equal(WorkshopBrowseSortKey.Subscribers, query.SortKey);
        Assert.Contains("browsesort=totaluniquesubscribers",
            CommunityWorkshopBrowseSource.BuildBrowseQueryString(query));
    }

    [Theory]
    [InlineData("")]
    [InlineData("game name")]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task Invalid_AppId_Is_Rejected_Before_Network(string appId)
    {
        var handler = new RecordingHandler(LoadSnapshot());
        var source = new CommunityWorkshopBrowseSource(new StubFactory(handler));
        var result = await source.FetchAsync(new WorkshopBrowseQuery(SearchText: appId));
        Assert.False(result.IsOk);
        Assert.Equal(SteamError.InvalidConfiguration, result.Error);
        Assert.Null(handler.LastQuery);
    }
}
