using System.IO;
using System.Text;
using System.Windows;
using Serilog;
using Swdm2.App.Community;
using Swdm2.App.Connectivity;
using Swdm2.App.Games;
using Swdm2.App.Logging;
using Swdm2.App.Ui.Controls;
using Swdm2.App.Ui.Themes;
using Swdm2.App.Updates;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Core.Options;
using Swdm2.Core.Paths;
using Swdm2.Core.Results;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Providers;
using Swdm2.Downloads.Queue;
using Swdm2.Steam.Community;
using Swdm2.Steam.Web;

namespace Swdm2.UiTests.Logging;

public sealed class SwdmLoggingTests
{
    private static PathService Paths() => new(PathMode.Portable, TestScratch.NewDir("swdm_log_"));
    private static string ReadLogs(PathService paths) => string.Join("\n",
        Directory.GetFiles(paths.LogDirectory, "swdm2-*.log").Select(File.ReadAllText));

    [WpfFact]
    public void Production_Pipeline_Writes_Dated_Utf8_Logs_Redacts_All_Tails_And_Flushes()
    {
        var paths = Paths();
        var other = Paths();
        SwdmLogging.Stop();
        try
        {
            Assert.True(SwdmLogging.Start(paths));
            Assert.True(SwdmLogging.Start(other)); // idempotent startup must not replace the production pipeline.
            Log.Information("Nested {@Detail}", new { Password = "nested-secret", AccountName = "account-secret" });
            Log.Warning(new IOException("https://proxy-user:proxy-pass@localhost/x?token=query-secret " +
                "GuardCode=guard-secret Authorization=Bearer bearer-secret",
                new InvalidOperationException("password=inner-secret user@example.com")), "Diagnostic {ApiKey}", "key-secret");
            SwdmLogging.Information("Shutdown flush marker");
        }
        finally { SwdmLogging.Stop(); }

        Assert.False(Directory.Exists(other.LogDirectory));
        var logPath = Assert.Single(Directory.GetFiles(paths.LogDirectory, "swdm2-*.log"));
        Assert.Matches(@"^swdm2-\d{8}(?:_\d+)?\.log$", Path.GetFileName(logPath));
        var bytes = File.ReadAllBytes(logPath);
        Assert.False(bytes.Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF }));
        var output = Encoding.UTF8.GetString(bytes);
        Assert.Contains("Application logging started", output);
        Assert.Contains("Shutdown flush marker", output);
        Assert.Contains(nameof(IOException), output);
        Assert.Contains("***", output);
        foreach (var secret in new[] { "nested-secret", "account-secret", "proxy-user", "proxy-pass", "query-secret",
                     "guard-secret", "bearer-secret", "inner-secret", "user@example.com", "key-secret" })
            Assert.DoesNotContain(secret, output);
        using var exclusive = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.Empty(Directory.GetFiles(paths.LogDirectory, "*.tmp"));
    }

    [WpfFact]
    public void Real_Log_Directory_Failure_Does_Not_Block_Settings_Construction()
    {
        var paths = Paths();
        File.WriteAllText(paths.LogDirectory, "preserve this occupied path");
        var previousMotion = MotionPreferences.UserReducedMotion;
        SwdmLogging.Stop();
        try
        {
            Assert.False(SwdmLogging.Start(paths));
            Assert.StartsWith("LogInitializationFailed:", SwdmLogging.LastError);
            SwdmLogging.Warning(new IOException("password=not-for-disk"), "FallbackTest");
            if (Application.Current is null) new Application();
            var settings = new SettingsPageViewModel(paths, new OfflineConnectivity(), new ThemeService(),
                updateManager: new NoUpdates());
            Assert.NotNull(settings.SaveCommand);
            Assert.True(settings.SaveCommand.CanExecute(null));
            Assert.Equal("preserve this occupied path", File.ReadAllText(paths.LogDirectory));
            Assert.DoesNotContain(paths.Root, SwdmLogging.LastError!);
        }
        finally { SwdmLogging.Stop(); MotionPreferences.UserReducedMotion = previousMotion; }
    }

    [WpfFact]
    public void Production_Retention_Removes_Excess_History_Without_Touching_Unrelated_Files()
    {
        var paths = Paths();
        Directory.CreateDirectory(paths.LogDirectory);
        for (var day = 1; day <= 22; day++)
            File.WriteAllText(Path.Combine(paths.LogDirectory, $"swdm2-202001{day:00}.log"), "history");
        var unrelated = Path.Combine(paths.LogDirectory, "keep.txt");
        File.WriteAllText(unrelated, "keep");
        var logger = SwdmLogging.CreateLogger(paths);
        try { logger.Information("Current production log"); }
        finally { ((IDisposable)logger).Dispose(); }
        Assert.InRange(Directory.GetFiles(paths.LogDirectory, "swdm2-*.log").Length, 1, 14);
        Assert.Equal("keep", File.ReadAllText(unrelated));
    }

    [WpfFact]
    public async Task Seven_Formerly_Silent_Catch_Boundaries_Write_Diagnostics_And_Keep_Fallback_State()
    {
        var paths = Paths();
        SwdmLogging.Stop();
        await using var bus = new DownloadEventBus(1);
        await using var queue = new DownloadQueue();
        await using var scheduler = new DownloadScheduler(queue, (_, _) => Task.FromResult(true), 1);
        using var downloads = new DownloadsPageViewModel(bus);
        var provider = new FailingProvider();
        try
        {
            Assert.True(SwdmLogging.Start(paths));
            MainShellViewModel.StartGame(4000, _ => throw new IOException("password=launch-secret"));
            var browse = new WorkshopBrowsePageViewModel(Array.Empty<WorkshopBrowseItem>());
            var previousBrowseError = browse.ErrorMessage;
            await MainShellViewModel.LoadBrowseRealAsync(browse, new DefaultGameService(),
                () => throw new IOException("token=browse-secret"));
            Assert.Equal(previousBrowseError, browse.ErrorMessage);

            var item = new WorkshopItem(new(123), new(4000), "Real metadata", new[] { new PublishedFileId(456) });
            var details = new ModDetailPageViewModel(paths, queue, downloads, provider, scheduler,
                api: new ThrowingApi(item), community: new ThrowingCommunity(), comments: new ThrowingComments());
            await details.LoadDetailAsync(123);
            Assert.Equal(item.Title, details.ItemTitle);
            Assert.Empty(details.ErrorMessage);
            Assert.Equal("字段缺失", details.DescriptionSource);
            Assert.Equal("评论区加载失败", details.CommentsStatus);

            var failed = new ModDetailPageViewModel(paths, queue, downloads, provider, scheduler,
                api: new ThrowingApi(null));
            await failed.LoadDetailAsync(123);
            Assert.Equal("详情加载异常：IOException", failed.ErrorMessage);

            var task = new DownloadTask(DownloadTaskId.New(), item, item.AppId, paths.Root);
            var row = new DownloadTaskRowViewModel(task, provider, scheduler);
            row.Apply(new ProgressSnapshot(task.Id, DownloadState.Downloading, 1, 2, 1, null, (int?)null, null));
            row.PauseCommand.Execute(null); // failed completed Task reaches the async-void catch synchronously.
            Assert.Equal("下载中", row.StateText);
        }
        finally { SwdmLogging.Stop(); }

        var output = ReadLogs(paths);
        foreach (var operation in new[] { "SteamGameLaunch", "BrowseLoad", "ModDetailCommunityFallback",
                     "ModDetailLoad", "ModDetailDependencyCheck", "ModDetailComments", "DownloadRowAction" })
            Assert.Contains(operation + " failed", output);
        foreach (var secret in new[] { "launch-secret", "browse-secret", "source-secret", "pause-secret" })
            Assert.DoesNotContain(secret, output);
    }

    private sealed class ThrowingApi(WorkshopItem? item) : ISteamWebApiClient
    {
        public Task<Result<WorkshopItem, SteamError>> GetPublishedFileDetailsAsync(PublishedFileId id, CancellationToken ct = default)
            => item is null ? Task.FromException<Result<WorkshopItem, SteamError>>(new IOException("token=source-secret"))
                : Task.FromResult(Result<WorkshopItem, SteamError>.Ok(item));
        public Task<Result<IReadOnlyList<WorkshopItem>, SteamError>> GetPublishedFileDetailsBatchAsync(
            IReadOnlyList<PublishedFileId> ids, CancellationToken ct = default)
            => Task.FromException<Result<IReadOnlyList<WorkshopItem>, SteamError>>(new IOException("token=source-secret"));
        public Task<Result<CollectionDetails, SteamError>> GetCollectionDetailsAsync(PublishedFileId id, CancellationToken ct = default)
            => throw new NotSupportedException();
    }

    private sealed class ThrowingCommunity : ICommunitySource
    {
        public Task<Result<IReadOnlyList<WorkshopItem>, SteamError>> BrowseAsync(AppId id, CancellationToken ct = default)
            => throw new NotSupportedException();
        public Task<Result<WorkshopItem, SteamError>> EnrichDetailAsync(PublishedFileId id, CancellationToken ct = default)
            => Task.FromException<Result<WorkshopItem, SteamError>>(new IOException("token=source-secret"));
    }

    private sealed class ThrowingComments : ICommentSource
    {
        public Task<Result<IReadOnlyList<WorkshopComment>, SteamError>> GetCommentsAsync(PublishedFileId id, CancellationToken ct = default)
            => Task.FromException<Result<IReadOnlyList<WorkshopComment>, SteamError>>(new IOException("token=source-secret"));
    }

    private sealed class FailingProvider : IDownloadProvider
    {
        public Task<bool> ExecuteAsync(DownloadTaskEntry entry, CancellationToken ct) => Task.FromResult(true);
        public Task PauseAsync(DownloadTaskId id) => Task.FromException(new IOException("password=pause-secret"));
        public Task CancelAsync(DownloadTaskId id) => Task.CompletedTask;
    }

    private sealed class OfflineConnectivity : IConnectivityController
    {
        public ProxyMode CurrentProxyMode => ProxyMode.SystemProxy;
        public string? CustomProxyUrl => null;
        public event EventHandler? ProxyModeChanged { add { } remove { } }
        public Task RefreshAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task SwitchProxyModeAsync(ProxyMode mode, string? url, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class NoUpdates : IUpdateManager
    {
        public bool IsVelopackInstalled => false;
        public Version? CurrentVersion => null;
        public Task<UpdateInfo?> CheckForUpdatesAsync(CancellationToken ct = default) => Task.FromResult<UpdateInfo?>(null);
        public Task DownloadUpdatesAsync(UpdateInfo info, IProgress<int>? progress = null, CancellationToken ct = default) => Task.CompletedTask;
        public Task ApplyUpdatesAsync(UpdateInfo info, CancellationToken ct = default) => Task.CompletedTask;
    }
}
