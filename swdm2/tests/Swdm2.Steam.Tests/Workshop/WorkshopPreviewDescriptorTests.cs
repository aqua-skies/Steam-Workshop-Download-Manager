using Swdm2.Steam.Workshop;
using Xunit;

namespace Swdm2.Steam.Tests.Workshop;

public sealed class WorkshopPreviewDescriptorTests
{
    [Fact]
    public void Explicit_Url_Request_Dimensions_And_Letterbox_Are_Not_Actual_Image_Dimensions()
    {
        var entry=new WorkshopBrowseEntry("135509255","Prop Hunt",Array.Empty<string>(),PreviewImageUrl:
            "https://images.steamusercontent.com/ugc/123/image/?imw=322&imh=322&ima=fit&impolicy=Letterbox");
        Assert.Equal(322,entry.Preview.RequestedWidth);Assert.Equal(322,entry.Preview.RequestedHeight);
        Assert.Equal(WorkshopPreviewVariant.Letterbox,entry.Preview.Variant);
        Assert.True(entry.Preview.HasPreview);
        var changed=entry with {PreviewImageUrl="https://example.test/other.jpg"};
        Assert.Null(changed.Preview.RequestedWidth);Assert.Null(changed.Preview.RequestedHeight);
        Assert.Equal(WorkshopPreviewVariant.Unknown,changed.Preview.Variant);
    }
    [Theory]
    [InlineData(null,WorkshopPreviewAvailability.NoPreview)]
    [InlineData("",WorkshopPreviewAvailability.NoPreview)]
    [InlineData("   ",WorkshopPreviewAvailability.NoPreview)]
    [InlineData("not a URL",WorkshopPreviewAvailability.InvalidUrl)]
    [InlineData("file:///C:/fake.jpg",WorkshopPreviewAvailability.InvalidUrl)]
    [InlineData("https://example.test/image.jpg",WorkshopPreviewAvailability.Available)]
    public void Unknown_Empty_And_Invalid_Do_Not_Manufacture_Dimensions_Or_A_Variant(string? url,WorkshopPreviewAvailability expected)
    {
        var preview=WorkshopPreviewDescriptor.FromUrl(url);
        Assert.Equal(expected,preview.Availability);
        Assert.Null(preview.RequestedWidth);Assert.Null(preview.RequestedHeight);
        Assert.Equal(WorkshopPreviewVariant.Unknown,preview.Variant);
        Assert.Equal(expected==WorkshopPreviewAvailability.Available,preview.HasPreview);
    }
    [Fact]
    public void Tiny_Is_Source_Metadata_And_Invalid_Or_Ambiguous_Dimensions_Stay_Unknown()
    {
        var preview=WorkshopPreviewDescriptor.FromUrl("https://example.test/image?imw=322&imw=64&imh=-1",WorkshopPreviewSource.StoreSearchTiny);
        Assert.Equal(WorkshopPreviewVariant.Tiny,preview.Variant);
        Assert.Null(preview.RequestedWidth);Assert.Null(preview.RequestedHeight);
    }
    [Fact]
    public void Entry_Tags_Are_A_ReadOnly_Defensive_Snapshot()
    {
        var tags=new List<string>{"maps"};var entry=new WorkshopBrowseEntry("1","Map",tags);
        tags[0]="changed";tags.Add("extra");
        Assert.Equal(new[]{"maps"},entry.Tags);
        Assert.Throws<NotSupportedException>(()=>((IList<string>)entry.Tags)[0]="mutated");
    }
}
