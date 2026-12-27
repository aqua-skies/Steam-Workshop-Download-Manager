using Swdm2.Steam.SteamCmd;
using Xunit;

namespace Swdm2.Steam.Tests.SteamCmd;

public sealed class SteamCmdFileProgressProbeTests
{
    private static (string Root, string Content, string Downloads) NewDirectories()
    {
        var root = Path.Combine(Path.GetTempPath(), "swdm2_file_progress_" + Guid.NewGuid().ToString("N"));
        var content = Path.Combine(root, "steamapps", "workshop", "content", "4000", "135509255");
        var downloads = Path.Combine(root, "steamapps", "workshop", "downloads", "4000", "135509255");
        Directory.CreateDirectory(content);
        Directory.CreateDirectory(downloads);
        return (root, content, downloads);
    }

    [Fact]
    public void Existing_Preallocated_Files_Are_Only_A_Baseline()
    {
        var (_, content, downloads) = NewDirectories();
        File.WriteAllBytes(Path.Combine(downloads, "preallocated.bin"), new byte[4096]);
        var probe = new SteamCmdFileProgressProbe(content, downloads);

        var first = probe.Sample();
        var second = probe.Sample();

        Assert.Equal(4096L, first.Bytes);
        Assert.False(first.HasActivity);
        Assert.False(second.HasActivity);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Same_Length_InPlace_Write_Is_Activity_Once(bool nativeDownload)
    {
        var (_, content, downloads) = NewDirectories();
        var path = Path.Combine(nativeDownload ? downloads : content, "item.bin");
        File.WriteAllBytes(path, new byte[4096]);
        var baselineTime = DateTime.UtcNow.AddMinutes(-1);
        File.SetLastWriteTimeUtc(path, baselineTime);
        var probe = new SteamCmdFileProgressProbe(content, downloads);
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
        {
            stream.WriteByte(1);
            stream.Flush();
        }
        File.SetLastWriteTimeUtc(path, baselineTime);

        var changed = probe.Sample();

        Assert.Equal(4096L, changed.Bytes);
        Assert.True(changed.HasActivity);
        Assert.False(probe.Sample().HasActivity);
    }

    [Fact]
    public void Length_Change_Is_Activity_Even_If_Write_Time_Is_Unchanged()
    {
        var (_, content, downloads) = NewDirectories();
        var path = Path.Combine(downloads, "item.bin");
        File.WriteAllBytes(path, new byte[10]);
        var baselineTime = File.GetLastWriteTimeUtc(path);
        var probe = new SteamCmdFileProgressProbe(content, downloads);
        File.WriteAllBytes(path, new byte[20]);
        File.SetLastWriteTimeUtc(path, baselineTime);

        var changed = probe.Sample();

        Assert.Equal(20L, changed.Bytes);
        Assert.True(changed.HasActivity);
    }

    [Fact]
    public void Other_Item_Files_And_General_Logs_Do_Not_Count_As_Activity()
    {
        var (root, content, downloads) = NewDirectories();
        File.WriteAllBytes(Path.Combine(content, "item.bin"), new byte[10]);
        var probe = new SteamCmdFileProgressProbe(content, downloads);
        foreach (var kind in new[] { "content", "downloads" })
        {
            var other = Path.Combine(root, "steamapps", "workshop", kind, "4000", "999");
            Directory.CreateDirectory(other);
            File.WriteAllBytes(Path.Combine(other, "unrelated.bin"), new byte[100]);
        }
        var logs = Path.Combine(root, "logs");
        Directory.CreateDirectory(logs);
        File.WriteAllText(Path.Combine(logs, "content_log.txt"), "Network retry diagnostics");

        var unchanged = probe.Sample();

        Assert.Equal(10L, unchanged.Bytes);
        Assert.False(unchanged.HasActivity);
    }

    [Fact]
    public void Native_Log_Requires_New_Target_Download_Activity_And_Rejects_Chatter()
    {
        var (root, _, _) = NewDirectories();
        var path = Path.Combine(root, "content_log.txt");
        const string start = "AppID 4000 Workshop update changed : Running Update,Downloading,Staging,\n";
        const string rate = "Current download rate: 0.344 Mbps\n";
        File.WriteAllText(path, start + rate);
        var probe = new SteamCmdNativeProgressProbe(path, 4000, 135509255);
        Assert.False(probe.Sample(true)); // Prior run is never replayed.
        File.AppendAllText(path, rate);
        Assert.False(probe.Sample(true)); // Old download context is not inherited.
        File.AppendAllText(path, start + rate);
        Assert.True(probe.Sample(true));
        Assert.False(probe.Sample(true));
        File.AppendAllText(path, "HTTPS negotiated HTTP/2\n9 chunk download failures\nCurrent download rate: 0.000 Mbps\n");
        Assert.False(probe.Sample(true));
        File.AppendAllText(path, "AppID 5000 Workshop update changed : Downloading,\n" + rate);
        Assert.False(probe.Sample(true));
        File.AppendAllText(path, "Validating active workshop item 999 ...\n" + start + rate);
        Assert.False(probe.Sample(true));
        File.AppendAllText(path, "Validating active workshop item 135509255 ...\n" + start + rate);
        Assert.False(probe.Sample(false)); // stdout has not identified this request's item.
        File.AppendAllText(path, "AppID 4000 update started : download 123/999\n");
        Assert.True(probe.Sample(true));
        File.AppendAllText(path, "AppID 4000 update started : download 123/999\n");
        Assert.False(probe.Sample(true));
        File.AppendAllText(path, "AppID 4000 Workshop update changed : None\n" + rate);
        Assert.False(probe.Sample(true));
    }

    [Fact]
    public void Oversized_Log_Line_Is_Discarded_Without_Unbounded_Buffering()
    {
        var (root, _, _) = NewDirectories();
        var path = Path.Combine(root, "content_log.txt");
        var probe = new SteamCmdNativeProgressProbe(path, 4000, 135509255);
        File.WriteAllText(path, new string('x', 200_000) + "Current download rate: 100 Mbps\n");
        for (var i = 0; i < 5; i++) Assert.False(probe.Sample(true));
    }
}
