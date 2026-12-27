using Swdm2.Downloads.Providers;
using Xunit;

namespace Swdm2.Downloads.Tests.Providers;

public sealed class SteamCmdContentPublisherTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "swdm-publish-" + Guid.NewGuid().ToString("N"));
    private string Source => Path.Combine(_root, ".swdm-staging", "4000", "17906", "steamapps", "workshop", "content", "4000", "17906");
    private string Destination => Path.Combine(_root, "library", "4000", "17906");

    private static void Write(string directory, string name, string content)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, name), content);
    }

    [Fact]
    public void Valid_Staged_Content_Replaces_Installed_Item_And_Removes_Backup()
    {
        Write(Source, "new.bin", "new content");
        Write(Destination, "old.bin", "old content");
        SteamCmdContentPublisher.Publish(Source, Destination);
        Assert.Equal("new content", File.ReadAllText(Path.Combine(Destination, "new.bin")));
        Assert.False(File.Exists(Path.Combine(Destination, "old.bin")));
        Assert.False(Directory.Exists(Source));
        Assert.Empty(Directory.EnumerateDirectories(Path.GetDirectoryName(Destination)!, "*.swdm-backup-*"));
    }

    [Fact]
    public void Empty_Staging_Is_Rejected_Before_Installed_Version_Is_Touched()
    {
        Write(Source, "empty.bin", string.Empty);
        Write(Destination, "old.bin", "old content");
        Assert.Throws<InvalidDataException>(() => SteamCmdContentPublisher.Publish(Source, Destination));
        Assert.Equal("old content", File.ReadAllText(Path.Combine(Destination, "old.bin")));
        Assert.True(Directory.Exists(Source));
    }

    [Fact]
    public void Metadata_Sidecar_Alone_Cannot_Make_An_Empty_Download_Publishable()
    {
        Write(Source, Swdm2.Core.Domain.InstalledModBaseline.FileName, "positive-size metadata");
        Write(Destination, "old.bin", "old content");
        Assert.Throws<InvalidDataException>(() => SteamCmdContentPublisher.Publish(Source, Destination));
        Assert.Equal("old content", File.ReadAllText(Path.Combine(Destination, "old.bin")));
    }

    [Fact]
    public void Failed_Replacement_Rolls_Back_Previous_Version_And_Keeps_Staging()
    {
        Write(Source, "partial.bin", "staged content");
        Write(Destination, "old.bin", "old content");
        void Move(string from, string to)
        {
            if (string.Equals(from, Source, StringComparison.OrdinalIgnoreCase)) throw new IOException("Simulated publish failure");
            Directory.Move(from, to);
        }
        Assert.Throws<IOException>(() => SteamCmdContentPublisher.Publish(Source, Destination, Move));
        Assert.Equal("old content", File.ReadAllText(Path.Combine(Destination, "old.bin")));
        Assert.Equal("staged content", File.ReadAllText(Path.Combine(Source, "partial.bin")));
    }

    [Fact]
    public void Same_Or_Nested_Paths_And_Arbitrary_Nonstaging_Sources_Are_Rejected()
    {
        Write(Source, "mod.bin", "content");
        Assert.Throws<IOException>(() => SteamCmdContentPublisher.Publish(Source, Source));
        Assert.Throws<IOException>(() => SteamCmdContentPublisher.Publish(Source, Path.Combine(Source, "nested")));
        Assert.Throws<IOException>(() => SteamCmdContentPublisher.Publish(Source, Path.GetDirectoryName(Source)!));
        var arbitrary = Path.Combine(_root, "untrusted-output");
        Write(arbitrary, "mod.bin", "content");
        Assert.Throws<IOException>(() => SteamCmdContentPublisher.Publish(arbitrary, Destination));
        Assert.True(File.Exists(Path.Combine(Source, "mod.bin")));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
