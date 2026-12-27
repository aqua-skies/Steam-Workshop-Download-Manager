using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Steam.Workshop;
using Xunit;

namespace Swdm2.UiTests.Tests.Browse;

public sealed class WorkshopBrowseMetadataTests
{
    [WpfFact]
    public void Missing_Metadata_Displays_Unknown_Without_Zero_Or_Minimum_Date()
    {
        var item = Assert.Single(WorkshopBrowseItem.FromEntries(
            new[] { new WorkshopBrowseEntry("123", "Title", Array.Empty<string>()) }, new AppId(4000)));
        Assert.Null(item.KnownSubscribers);
        Assert.Null(item.KnownUpdatedAt);
        Assert.Null(item.Subscribers);
        Assert.Null(item.UpdatedAt);
        Assert.Equal("订阅数未知", item.SubscribersText);
        Assert.Equal("更新时间未知", item.UpdatedAtText);
    }

    [WpfFact]
    public void Real_Zero_Is_Preserved_As_Known_And_Legacy_Constructors_Remain_Compatible()
    {
        var date = new DateTimeOffset(2026, 10, 28, 0, 0, 0, TimeSpan.Zero);
        var item = new WorkshopBrowseItem(123, "Title", "Author", Array.Empty<string>(), 0, date, null);
        Assert.Equal(0L, item.KnownSubscribers);
        Assert.Equal(date, item.KnownUpdatedAt);
        Assert.Equal("0 订阅", item.SubscribersText);
        Assert.Equal("2026-10-28", item.UpdatedAtText);
    }
}
