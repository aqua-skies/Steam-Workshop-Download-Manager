using Swdm2.App.Ui.Pages;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Workshop;
using Xunit;

namespace Swdm2.UiTests.Tests.Browse;

/// <summary>
/// G-IA M-IA3 Construction 守卫（§1.4）+ 分区缓存失效守卫（§2.2）离线确定性测试：
/// <para>Construction 红绿一条：无 GameId 的分区页构造被拒（红=运行期
/// <see cref="ArgumentNullException"/>；编译期=无 AppId 重载不存在，本文件编译即证），
/// 有 GameId 正常构造（绿=GameId 持有可读）。</para>
/// <para>§2.2 守卫：分区 VM 进入时持有 GameId ≠ 会话 GameId ⇒ 丢弃缓存重载（true）；
/// 同 GameId 重入=false 不重载（幂等，M-IA2「重复 Enter 同一游戏」同族）。</para>
/// <para>§2.4 NoSecondCurrentGame：GameId 只作参数传递——分区页无当前游戏状态。</para>
/// </summary>
public sealed class GameHubSectionGuardTests
{
    private static readonly AppId AppA = new(4000);
    private static readonly AppId AppB = new(550);

    /// <summary>Construction 红绿一条（任务书夜间门口径）。</summary>
    [WpfFact]
    public void Section_Page_Rejects_Construction_Without_GameId_And_Accepts_With()
    {
        // 红：无 GameId 构造被拒（运行期断言；编译期断言=无 AppId ctor 重载）
        Assert.Throws<ArgumentNullException>(() => new NewsSectionPage(null!));
        Assert.Throws<ArgumentNullException>(() => new PriceSectionPage(null!));

        // 绿：有 GameId 正常构造（占位分区页=诚实占位，不造假数据）
        var news = new NewsSectionPage(AppA);
        var price = new PriceSectionPage(AppA);
        Assert.Equal(AppA, news.GameId);
        Assert.Equal(AppA, price.GameId);
        Assert.Equal("新闻", NewsSectionPage.SectionName);
        Assert.Equal("价格", PriceSectionPage.SectionName);
    }

    /// <summary>core C5-1：AppId ctor 守卫 value&gt;0（分区页不可能持有非法 GameId）。</summary>
    [WpfFact]
    public void AppId_Core_Guard_Rejects_NonPositive()
    {
        Assert.Throws<ArgumentException>(() => new AppId(0));
        Assert.Throws<ArgumentException>(() => new AppId(-1));
        Assert.False(AppId.TryParse("0", out _));
        Assert.False(AppId.TryParse("", out _));
        Assert.True(AppId.TryParse("4000", out var ok));
        Assert.Equal(4000, ok!.Value);
    }

    /// <summary>§2.2：无持有→首次进入=丢弃旧缓存（true）+清空证据。</summary>
    [WpfFact]
    public void EnsureSectionGame_Invalidates_Stale_Cache()
    {
        var vm = new WorkshopBrowsePageViewModel(WorkshopBrowseItem.SampleData(50));
        Assert.Equal(50, vm.SourceCount);
        Assert.Null(vm.SectionGameId);

        // 首次进入=无持有⇒缓存失效需重载（true）
        Assert.True(vm.EnsureSectionGame(AppA));
        Assert.Equal(AppA, vm.SectionGameId);

        // 旧缓存丢弃证据（集合/计数/标签/错误态回空）
        Assert.Equal(0, vm.SourceCount);
        Assert.Empty(vm.PageItems);
        Assert.Equal(0, vm.FilteredCount);
        var onlyTag = Assert.Single(vm.TagOptions);
        Assert.Equal("全部", onlyTag);
        Assert.Equal(1, vm.CurrentPage);
        Assert.Equal(1, vm.TotalPages);
        Assert.Null(vm.ErrorMessage);
    }

    /// <summary>§2.2：持有 A ≠ 会话 B ⇒ 丢弃缓存（true，换游戏的重载路径）。</summary>
    [WpfFact]
    public void EnsureSectionGame_Invalidates_On_Game_Change()
    {
        var vm = new WorkshopBrowsePageViewModel(WorkshopBrowseItem.SampleData(50));
        Assert.True(vm.EnsureSectionGame(AppA));
        Assert.Equal(AppA, vm.SectionGameId);

        // 换游戏=持有 A ≠ 会话 B ⇒ 失效重载（true）
        Assert.True(vm.EnsureSectionGame(AppB));
        Assert.Equal(AppB, vm.SectionGameId);
        Assert.Equal(0, vm.SourceCount);
    }

    /// <summary>同 GameId 重入=缓存有效（false=不重载；幂等同族）。</summary>
    [WpfFact]
    public void EnsureSectionGame_Idempotent_On_Same_Game()
    {
        var vm = new WorkshopBrowsePageViewModel(WorkshopBrowseItem.SampleData(50));
        Assert.True(vm.EnsureSectionGame(AppA));
        Assert.False(vm.EnsureSectionGame(AppA));
        Assert.Equal(AppA, vm.SectionGameId);
    }

    /// <summary>守卫自身拒绝 null GameId（Construction 运行期断言的 VM 侧镜像）。</summary>
    [WpfFact]
    public void EnsureSectionGame_Rejects_Null_GameId()
    {
        var vm = new WorkshopBrowsePageViewModel(WorkshopBrowseItem.SampleData(10));
        Assert.Throws<ArgumentNullException>(() => vm.EnsureSectionGame(null!));
    }

    /// <summary>丢弃缓存后筛选/排序机械仍可用（Rebuild 由 LoadFromSourceAsync 重做）。</summary>
    [WpfFact]
    public void EnsureSectionGame_Discard_Keeps_Filter_Machinery_Alive()
    {
        var vm = new WorkshopBrowsePageViewModel(WorkshopBrowseItem.SampleData(50)) { PageSize = 0 };
        Assert.True(vm.EnsureSectionGame(AppA));
        vm.SearchText = "probe";
        Assert.Empty(vm.PageItems); // 源已空⇒筛选结果空（不崩）
        Assert.Equal(0, vm.FilteredCount);
    }

    /// <summary>
    /// G-IA M-IA4 §2.2 端到端（g_ia_plan §2.2）："用过期 GameId 进入分区⇒触发重载、
    /// 不渲染陈旧列表"行为级串联：A 渲染在先 → 守卫丢弃陈旧缓存（PageItems 立即空=
    /// 不渲染陈旧列表）→ B 的加载完成 ⇒ 仅渲染 B 的条目。
    /// 源=同步 Stub（FetchAsync 即时完成；在途时序的取消属 §2.3 InFlightCancellationTests）。
    /// </summary>
    [WpfFact]
    public async Task Stale_GameId_Entry_Triggers_Reload_And_Renders_New_Game_Only()
    {
        var vm = new WorkshopBrowsePageViewModel(WorkshopBrowseItem.SampleData(50));
        Assert.True(vm.EnsureSectionGame(AppA));
        await vm.LoadFromSourceAsync(new StubSource(Entry("A-item")), AppA);
        Assert.Equal("A-item", Assert.Single(vm.PageItems).Title);

        // 过期 GameId（B）进入分区：守卫丢弃陈旧缓存
        Assert.True(vm.EnsureSectionGame(AppB));

        // 不渲染陈旧列表：丢弃即刻清空（A 的条目不再可见）
        Assert.Empty(vm.PageItems);
        Assert.Equal(0, vm.SourceCount);

        // 重载完成 ⇒ 仅渲染 B（陈旧 A 不回流）
        await vm.LoadFromSourceAsync(new StubSource(Entry("B-item")), AppB);
        Assert.Equal("B-item", Assert.Single(vm.PageItems).Title);
        Assert.Equal(AppB, vm.PageItems[0].AppId);
    }

    private static IReadOnlyList<WorkshopBrowseEntry> Entry(string title)
        => new[] { new WorkshopBrowseEntry("100001", title, Array.Empty<string>()) };

    /// <summary>同步完成源（FetchAsync 即 Task.FromResult；§2.2 纯失效/重载串联用）。</summary>
    private sealed class StubSource : IWorkshopBrowseSource
    {
        private readonly Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError> _result;
        public StubSource(IReadOnlyList<WorkshopBrowseEntry> entries)
            => _result = Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError>.Ok(entries);
        public Task<Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError>> FetchAsync(
            WorkshopBrowseQuery query, CancellationToken ct = default)
            => Task.FromResult(_result);
    }
}
