using Swdm2.Core.Domain;
using Xunit;

namespace Swdm2.Core.Tests.Domain;

public sealed class InstalledModBaselineTests
{
    [Fact]
    public void Published_Observation_RoundTrips_But_Does_Not_Claim_Installed_Version_Verified()
    {
        var directory = Path.Combine(Path.GetTempPath(), "swdm-baseline-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var item = new WorkshopItem(new PublishedFileId(123), new AppId(4000), "Actual title")
            { ContentHandle = 999, FileSize = 42, LastUpdatedUtc = DateTime.UtcNow };
            InstalledModBaseline.WriteObservation(directory, item);
            var baseline = InstalledModBaseline.Read(directory, item.AppId, item.Id);
            Assert.NotNull(baseline);
            Assert.Equal((ulong)999, baseline.ContentHandle);
            Assert.Equal(item.LastUpdatedUtc, baseline.RemoteUpdatedUtc);
            Assert.False(baseline.VerifiedInstalledVersion);
            Assert.Null(InstalledModBaseline.Read(directory, new AppId(440), item.Id));
            Assert.Empty(Directory.GetFiles(directory, "*.tmp"));
            File.WriteAllText(Path.Combine(directory, InstalledModBaseline.FileName), "broken json");
            Assert.Null(InstalledModBaseline.Read(directory, item.AppId, item.Id));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public void Opaque_Content_Handle_Participates_In_Workshop_Value_Equality()
    {
        var item = new WorkshopItem(new PublishedFileId(123), new AppId(4000), "A") { ContentHandle = 1 };
        Assert.Equal(item, item with { });
        Assert.NotEqual(item, item with { ContentHandle = 2 });
    }
}
