using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Steam.Workshop;
using Xunit;

namespace Swdm2.UiTests.Tests.Browse;

public sealed class WorkshopPreviewMappingTests
{
    [Theory]
    [InlineData(null,false)]
    [InlineData("",false)]
    [InlineData("invalid image",false)]
    [InlineData("file:///C:/unavailable-preview.jpg",false)]
    [InlineData("https://example.test/image?imw=322&imh=322",true)]
    public void Browse_Consumer_Preserves_Real_Url_And_Uses_Explicit_Placeholder_When_Unavailable(string? url,bool hasPreview)
    {
        var entry=new WorkshopBrowseEntry("135509255","Prop Hunt",Array.Empty<string>(),PreviewImageUrl:url)
            {PreviewSource=WorkshopPreviewSource.StoreSearchTiny};
        var item=Assert.Single(WorkshopBrowseItem.FromEntries(new[]{entry},new AppId(4000)));
        Assert.Equal(url,item.PreviewImageUrl);Assert.Equal(entry.Preview,item.Preview);
        Assert.Equal(hasPreview,item.HasPreview);
        Assert.Equal(hasPreview ? url : null, item.RenderablePreviewUrl);
        if(!hasPreview)Assert.Equal(WorkshopPreviewVariant.Unknown,item.Preview.Variant);
        else Assert.Equal(WorkshopPreviewVariant.Tiny,item.Preview.Variant);
    }
}
