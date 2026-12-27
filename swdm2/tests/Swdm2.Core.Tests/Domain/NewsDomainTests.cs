using Swdm2.Core.Domain;
using Swdm2.Core.Results;

namespace Swdm2.Core.Tests.Domain;

/// <summary>
/// C1 新闻领域模型原语单测：NewsId（string 承载强 ID）、NewsItem（实体不可变+双路径防御拷贝）、
/// NewsSource/NewsError 枚举契约（Enum.IsDefined 全量遍历，对齐 ResultTests.cs:123 模式）。
/// 新闻两通道零账号零 key（research 实测匿名 200），失败传播一律 Result&lt;T, NewsError&gt;。
/// </summary>
public sealed class NewsDomainTests
{
    // ---- NewsId（string 承载强类型主键）----

    [Fact]
    public void NewsId_Ctor_Rejects_Empty_And_Whitespace()
    {
        Assert.Throws<ArgumentException>(() => new NewsId(""));
        Assert.Throws<ArgumentException>(() => new NewsId("   "));
        Assert.Throws<ArgumentException>(() => new NewsId("\t\n "));
        Assert.Throws<ArgumentException>(() => new NewsId(null!));
    }

    [Fact]
    public void NewsId_TryParse_Accepts_Gid_And_Guid_Forms()
    {
        // 两通道主键形态：ISteamNews gid（数值字符串）与 store RSS guid（URL 字符串）
        Assert.True(NewsId.TryParse("4282448848099550589", out var gid));
        Assert.Equal("4282448848099550589", gid.Value);

        Assert.True(NewsId.TryParse("https://store.steampowered.com/news/12345", out var guid));
        Assert.Equal("https://store.steampowered.com/news/12345", guid.Value);
    }

    [Fact]
    public void NewsId_TryParse_Rejects_Empty_And_Whitespace()
    {
        Assert.False(NewsId.TryParse("", out _));
        Assert.False(NewsId.TryParse("   ", out _));
        Assert.False(NewsId.TryParse(null, out _));
        Assert.False(NewsId.TryParse("\t", out _));
    }

    [Fact]
    public void NewsId_Is_Immutable_Record()
    {
        var id = new NewsId("abc123");
        var clone = id with { Value = "def456" };

        Assert.Equal("abc123", id.Value);              // 原实例未变
        Assert.Equal("def456", clone.Value);
        Assert.NotSame(id, clone);
        Assert.Equal("abc123", id.ToString());
        Assert.Equal("abc123", (string)id);
    }

    [Fact]
    public void NewsId_Value_Is_Trimmed_Canonical_Form()
    {
        // 规范形式：Trim 后存储，避免 " gid " 与 "gid" 不相等
        var id = new NewsId("  gid-7  ");
        Assert.Equal("gid-7", id.Value);
        Assert.Equal(new NewsId("gid-7"), id);
    }

    [Fact]
    public void NewsId_Equality_Is_Value_Based()
    {
        Assert.Equal(new NewsId("x1"), new NewsId("x1"));
        Assert.True(new NewsId("x1").Equals(new NewsId("x1")));
        Assert.NotEqual(new NewsId("x1"), new NewsId("x2"));
        Assert.Equal(new NewsId("x1").GetHashCode(), new NewsId("x1").GetHashCode());
    }

    // ---- NewsItem（实体：init-only + 双路径防御拷贝）----

    [Fact]
    public void NewsItem_Is_Immutable_Record()
    {
        var item = MakeItem();
        var clone = item with { Title = "改名" };

        Assert.Equal("标题", item.Title);              // 原实例未变
        Assert.Equal("改名", clone.Title);
        Assert.NotSame(item, clone);
        // with 走拷贝构造：Tags 数组引用共享，但仅以 IReadOnlyList 暴露（不可写）
        Assert.Equal(item.Tags, clone.Tags);
    }

    [Fact]
    public void NewsItem_Tags_Are_Defensively_Copied_Via_Ctor()
    {
        var mutable = new List<string> { "更新", "活动" };
        var item = new NewsItem(new NewsId("n1"), new AppId(440), "标题", mutable);

        mutable.Add("突变");                            // 外部突变不污染领域实例（ctor 路径）
        Assert.Equal(2, item.Tags.Count);
        Assert.Equal("活动", item.Tags[1]);
        Assert.IsAssignableFrom<IReadOnlyList<string>>(item.Tags);
    }

    [Fact]
    public void NewsItem_Tags_Are_Defensively_Copied_Via_Init_Setter()
    {
        // C1 修 L5：init setter 注入的集合同样拷贝（旧类型 WorkshopItem 未守此路径，新类型不带旧债）
        var mutable = new List<string> { "更新" };
        var item = new NewsItem(new NewsId("n1"), new AppId(440), "标题")
        {
            Tags = mutable
        };

        mutable.Add("突变");                            // 外部突变不污染领域实例（init setter 路径）
        Assert.Single(item.Tags);
        Assert.Equal("更新", item.Tags[0]);
    }

    [Fact]
    public void NewsItem_Default_Tags_Is_Empty_And_Never_Null()
    {
        var item = new NewsItem(new NewsId("n1"), new AppId(440), "标题");
        Assert.NotNull(item.Tags);
        Assert.Empty(item.Tags);
    }

    [Fact]
    public void NewsItem_Null_Tags_Init_Falls_Back_To_Empty()
    {
        var item = new NewsItem(new NewsId("n1"), new AppId(440), "标题") { Tags = null! };
        Assert.NotNull(item.Tags);
        Assert.Empty(item.Tags);
    }

    [Fact]
    public void NewsItem_Equality_Is_Value_Based()
    {
        var a = MakeItem();
        var b = new NewsItem(new NewsId("n1"), new AppId(440), "标题", new[] { "更新", "活动" })
        {
            Summary = "摘要",
            Url = "https://example.com/n1",
            Author = "编辑",
            PublishedUtc = new DateTime(2026, 10, 8, 12, 0, 0, DateTimeKind.Utc),
            FeedLabel = "community_news",
            Source = NewsSource.StoreRss,
        };
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());

        var c = b with { Source = NewsSource.SteamNews };
        Assert.NotEqual(a, c);
    }

    [Fact]
    public void NewsItem_Result_Error_Propagation_Uses_NewsError()
    {
        // C1：新闻相关失败一律 Result<T, NewsError>（Result 双参数泛型契约，见 Result.cs:9）
        var ok = Result<NewsItem, NewsError>.Ok(MakeItem());
        Assert.True(ok.IsOk);
        Assert.NotNull(ok.Value);
        Assert.Null(ok.Error);

        var err = Result<NewsItem, NewsError>.Fail(NewsError.RateLimited);
        Assert.False(err.IsOk);
        Assert.Equal(NewsError.RateLimited, err.Error);

        var ex = Assert.Throws<InvalidOperationException>(() => err.GetValueOrThrow());
        Assert.Contains("RateLimited", ex.Message);
    }

    // ---- 枚举契约（对齐 ResultTests.cs:123 Error_Enums_Have_Contract_Members）----

    [Fact]
    public void NewsSource_Members_Have_Enum_Contract()
    {
        Assert.True(Enum.IsDefined(NewsSource.SteamNews));
        Assert.True(Enum.IsDefined(NewsSource.StoreRss));
        Array.ForEach((NewsSource[])Enum.GetValues(typeof(NewsSource)),
            e => Assert.True(Enum.IsDefined(e)));
    }

    [Fact]
    public void NewsError_Members_Have_Enum_Contract()
    {
        Assert.True(Enum.IsDefined(NewsError.RateLimited));
        Assert.True(Enum.IsDefined(NewsError.Network));
        Assert.True(Enum.IsDefined(NewsError.Deserialization));
        Array.ForEach((NewsError[])Enum.GetValues(typeof(NewsError)),
            e => Assert.True(Enum.IsDefined(e)));
    }

    private static NewsItem MakeItem() =>
        new(new NewsId("n1"), new AppId(440), "标题", new[] { "更新", "活动" })
        {
            Summary = "摘要",
            Url = "https://example.com/n1",
            Author = "编辑",
            PublishedUtc = new DateTime(2026, 10, 8, 12, 0, 0, DateTimeKind.Utc),
            FeedLabel = "community_news",
            Source = NewsSource.StoreRss,
        };
}
