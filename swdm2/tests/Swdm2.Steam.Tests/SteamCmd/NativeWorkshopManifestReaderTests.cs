using Swdm2.Core.Domain;
using Swdm2.Steam.SteamCmd;
using Xunit;

namespace Swdm2.Steam.Tests.SteamCmd;

public sealed class NativeWorkshopManifestReaderTests
{
    private const string Acf = """
        "AppWorkshop"
        {
          "appid" "4000"
          "NeedsUpdate" "0"
          "NeedsDownload" "0"
          "WorkshopItemsInstalled"
          {
            "135509255" { "size" "7370049" "timeupdated" "1756156629" "manifest" "3610345731342413136" }
          }
          "WorkshopItemDetails"
          {
            "135509255" { "manifest" "3610345731342413136" "timeupdated" "1756156629"
              "latest_manifest" "3610345731342413136" "latest_timeupdated" "1756156629" }
          }
        }
        """;

    [Fact]
    public void Exact_Completed_Installed_Item_Produces_Actual_Version_Baseline()
    {
        var result = NativeWorkshopManifestReader.Parse(Acf, new AppId(4000), new PublishedFileId(135509255), "Actual mod", 7370049);
        Assert.NotNull(result);
        Assert.True(result.VerifiedInstalledVersion);
        Assert.Equal((ulong)3610345731342413136, result.ContentHandle);
        Assert.Equal((ulong)7370049, result.RemoteSize);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1756156629).UtcDateTime, result.RemoteUpdatedUtc);
    }

    [Theory]
    [InlineData("wrong-app")]
    [InlineData("wrong-item")]
    [InlineData("incomplete")]
    [InlineData("size")]
    [InlineData("latest-version")]
    [InlineData("duplicate-item")]
    [InlineData("nested-decoy")]
    [InlineData("broken")]
    public void Unknown_Or_Inconsistent_Native_Metadata_Never_Claims_Verified(string scenario)
    {
        var text = scenario switch
        {
            "incomplete" => Acf.Replace("\"NeedsDownload\" \"0\"", "\"NeedsDownload\" \"1\""),
            "latest-version" => Acf.Replace("\"latest_manifest\" \"3610345731342413136\"", "\"latest_manifest\" \"7\""),
            "duplicate-item" => Acf.Replace("\"size\" \"7370049\"", "\"size\" \"7370049\" \"size\" \"7370049\""),
            "nested-decoy" => Acf.Replace("\"WorkshopItemsInstalled\"", "\"Unrelated\""),
            "broken" => "not an acf",
            _ => Acf
        };
        var result = NativeWorkshopManifestReader.Parse(text, new AppId(scenario == "wrong-app" ? 440 : 4000),
            new PublishedFileId(scenario == "wrong-item" ? 1UL : 135509255UL), "A", scenario == "size" ? 1UL : 7370049UL);
        Assert.Null(result);
    }
}
