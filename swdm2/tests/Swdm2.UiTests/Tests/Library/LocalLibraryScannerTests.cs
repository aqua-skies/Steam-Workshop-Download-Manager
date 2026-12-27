using System.IO;
using Swdm2.App.Library;
using Swdm2.App.ViewModels;
using Swdm2.Core.Paths;
using Xunit;

namespace Swdm2.UiTests.Tests.Library;

public sealed class LocalLibraryScannerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "swdm-library-" + Guid.NewGuid().ToString("N"));
    private PathService Paths => new(PathMode.Portable, _root);

    [WpfFact]
    public async Task First_Run_Real_Scanner_Shows_Empty_Library_Instead_Of_Permission_Error()
    {
        var vm = new LibraryPageViewModel(new LocalLibraryScanner(Paths), Paths);
        await vm.LoadAsync();
        Assert.Empty(vm.Rows);
        Assert.Contains("库为空", vm.EmptyHint);
        Assert.DoesNotContain("失败", vm.EmptyHint);
    }

    [WpfFact]
    public async Task Real_Scanner_Reads_Numeric_Game_And_Item_Directories_And_Actual_File_Size()
    {
        var content = Path.Combine(Paths.SteamCmdDirectory, "steamapps", "workshop", "content");
        var item = Path.Combine(content, "4000", "123");
        Directory.CreateDirectory(Path.Combine(item, "nested"));
        await File.WriteAllBytesAsync(Path.Combine(item, "a.bin"), new byte[17]);
        await File.WriteAllBytesAsync(Path.Combine(item, "nested", "b.bin"), new byte[23]);
        Directory.CreateDirectory(Path.Combine(content, "not-a-game", "123"));
        Directory.CreateDirectory(Path.Combine(content, "4000", "not-an-item"));
        Directory.CreateDirectory(Path.Combine(content, "440", "456"));
        var entries = await new LocalLibraryScanner(Paths, new[] { 4000 }).ScanAsync();
        var entry = Assert.Single(entries);
        Assert.Equal("4000" + Path.DirectorySeparatorChar + "123", entry.RelativePath);
        Assert.Equal((ulong)40, entry.FileSize);
    }

    [WpfFact]
    public async Task Real_Scanner_Observes_Cancellation_Even_When_Content_Directory_Is_Missing()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new LocalLibraryScanner(Paths).ScanAsync(cts.Token));
    }

    [WpfFact]
    public async Task Scanner_Reads_Actual_Installed_Baseline_And_Separates_Metadata_From_Content_Size()
    {
        var app = new Swdm2.Core.Domain.AppId(4000);
        var id = new Swdm2.Core.Domain.PublishedFileId(123);
        var item = Path.Combine(Paths.WorkshopContent(app), "123");
        Directory.CreateDirectory(item);
        await File.WriteAllBytesAsync(Path.Combine(item, "content.bin"), new byte[17]);
        var baseline = new Swdm2.Core.Domain.InstalledModBaseline(1, app.Value, id.Value, "Real title",
            DateTime.UtcNow.AddDays(-1), 17, 456, DateTimeOffset.UtcNow, true);
        Swdm2.Core.Domain.InstalledModBaseline.Write(item, baseline);
        var scanner = new LocalLibraryScanner(Paths);
        var first = Assert.Single(await scanner.ScanAsync());
        Assert.Equal("Real title", first.Title);
        Assert.Equal((ulong)17, first.FileSize);
        Assert.Equal(baseline, first.Baseline);
        Assert.Equal(baseline.RemoteUpdatedUtc, first.ItemLastUpdatedUtc);
        Assert.Equal(first.ScanFingerprint, Assert.Single(await scanner.ScanAsync()).ScanFingerprint);
        await File.WriteAllBytesAsync(Path.Combine(item, "content.bin"), new byte[19]);
        var changed = Assert.Single(await scanner.ScanAsync());
        Assert.NotEqual(first.ScanFingerprint, changed.ScanFingerprint);
        Assert.Equal(baseline.RemoteSize, changed.Baseline!.RemoteSize); // Local bytes never overwrite remote size.
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
