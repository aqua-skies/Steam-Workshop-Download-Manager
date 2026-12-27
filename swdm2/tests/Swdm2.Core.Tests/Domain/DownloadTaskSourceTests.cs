using Swdm2.Core.Domain;

namespace Swdm2.Core.Tests.Domain;

public sealed class DownloadTaskSourceTests
{
    [Fact]
    public void Explicit_Direct_Source_Keeps_Constructor_Compatibility_And_Record_Value_Semantics()
    {
        var app = new AppId(570);
        var item = new WorkshopItem(new PublishedFileId(123), app, "item") { PreviewUrl = "https://images.example.test/cover" };
        var task = new DownloadTask(DownloadTaskId.New(), item, app, Path.GetTempPath());
        Assert.Null(task.SourceUrl);
        var direct = task with { SourceUrl = "https://files.example.test/file" };
        Assert.Equal(direct, direct with { });
        Assert.Equal(direct.GetHashCode(), (direct with { }).GetHashCode());
        Assert.NotEqual(task, direct);
        Assert.Equal(item.PreviewUrl, direct.Item.PreviewUrl);
    }
}
