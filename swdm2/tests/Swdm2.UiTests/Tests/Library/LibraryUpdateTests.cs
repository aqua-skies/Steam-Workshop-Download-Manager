using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Swdm2.App.Library;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Core.Options;
using Swdm2.Core.Paths;
using Swdm2.Core.Results;
using Swdm2.Downloads.Queue;
using Swdm2.Steam.Workshop;
using Xunit;

namespace Swdm2.UiTests.Tests.Library;

/// <summary>
/// t59 D6.2 库页更新检查逻辑层验收：
/// - 检查流（不阻塞主线程的语义=async VM 命令；角标/候选/Hint/行标记）
/// - 失败=错误态诚实降级（不造假候选/角标）
/// - 入队询问才下载（1.x 学费：EnqueueAllUpdates=用户手势；检查本身不入队）
/// - 未知本地时间戳=无候选（checker 诚实规则端到端验证）
/// </summary>
public sealed class LibraryUpdateTests
{
    public LibraryUpdateTests()
    {
        if (Application.Current is null)
            new Application();
    }

    private static readonly PublishedFileId IdA = new(111);
    private static readonly PublishedFileId IdB = new(222);

    private sealed class StubScanner : ILibraryScanner
    {
        private readonly IReadOnlyList<ModLibraryEntry> _entries;
        public StubScanner(IReadOnlyList<ModLibraryEntry> entries) => _entries = entries;
        public Task<IReadOnlyList<ModLibraryEntry>> ScanAsync(CancellationToken ct = default) =>
            Task.FromResult(_entries);
    }

    private sealed class StubUpdateSource : IWorkshopUpdateSource
    {
        private readonly Result<IReadOnlyList<ModUpdateCandidate>, SteamError> _result;
        public int Calls { get; private set; }

        public StubUpdateSource(Result<IReadOnlyList<ModUpdateCandidate>, SteamError> result) => _result = result;

        public Task<Result<IReadOnlyList<ModUpdateCandidate>, SteamError>> CheckUpdatesAsync(
            IReadOnlyList<InstalledModSnapshot> installed, CancellationToken ct = default)
        {
            Calls++;
            // Game identity is explicit; missing remote baseline is not replaced by directory creation time.
            Assert.All(installed, s => Assert.NotNull(s.GameId));
            return Task.FromResult(_result);
        }
    }

    private sealed class StubQueue : IDownloadQueue
    {
        public List<DownloadTask> Enqueued { get; } = new();
        public int PendingCount => Enqueued.Count;
        public ValueTask<DownloadTaskEntry> EnqueueAsync(DownloadTask task, CancellationToken ct = default)
        {
            Enqueued.Add(task);
            return ValueTask.FromResult(new DownloadTaskEntry(task));
        }
        public ValueTask RequeueAsync(DownloadTaskEntry entry, CancellationToken ct = default) => ValueTask.CompletedTask;
        public bool TryDequeue(out DownloadTaskEntry? entry) { entry = null; return false; }
        public IAsyncEnumerable<DownloadTaskEntry> ReadAllAsync(CancellationToken ct = default) =>
            EmptyQueue();
        private static async IAsyncEnumerable<DownloadTaskEntry> EmptyQueue()
        {
            await Task.CompletedTask;
            yield break;
        }
        public DownloadTaskEntry? GetEntry(DownloadTaskId id) => null;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private static ModUpdateCandidate Candidate(PublishedFileId id, AppId appId, string title)
    {
        var item = new WorkshopItem(id, appId, title);
        return new ModUpdateCandidate(id, item, DateTime.UtcNow, null);
    }

    private static LibraryPageViewModel NewVm(
        IReadOnlyList<ModLibraryEntry> entries,
        StubUpdateSource? source = null,
        StubQueue? queue = null)
    {
        var paths = new PathService(PathMode.Portable, AppContext.BaseDirectory);
        return new LibraryPageViewModel(new StubScanner(entries), paths, source, queue, confirmUpdates: _ => Task.FromResult(true));
    }

    private static ModLibraryEntry Entry(PublishedFileId id, AppId app, string title, DateTime? updated = null) =>
        new(id, app, title, $"{app.Value}/{id.Value}")
        { ItemLastUpdatedUtc = updated };

    [WpfFact]
    public async Task Check_Updates_Updates_Badge_Hint_Rows()
    {
        var source = new StubUpdateSource(Result<IReadOnlyList<ModUpdateCandidate>, SteamError>.Ok(new[]
        {
            Candidate(IdA, new AppId(4000), "Mod A"),
        }));
        var queue = new StubQueue();
        var vm = NewVm(new[]
        {
            Entry(IdA, new AppId(4000), "Mod A"),
            Entry(IdB, new AppId(4000), "Mod B"),
        }, source, queue);

        await vm.LoadAsync();
        await vm.CheckForUpdatesAsync();

        Assert.Equal(1, vm.UpdateCount);
        Assert.True(vm.HasUpdates);
        Assert.Contains("1 个 mod 有更新", vm.UpdateHint);
        Assert.True(vm.HasUpdateHint);
        Assert.Single(vm.UpdateCandidates);
        Assert.True(vm.Rows[0].HasUpdate);  // 行标记
        Assert.False(vm.Rows[1].HasUpdate);
        Assert.Equal(1, source.Calls);
        Assert.Empty(queue.Enqueued); // 1.x 学费：检查本身不入队
    }

    [WpfFact]
    public async Task Check_Updates_Failure_Is_Honest_Not_Fake()
    {
        var source = new StubUpdateSource(Result<IReadOnlyList<ModUpdateCandidate>, SteamError>
            .Fail(SteamError.RateLimited));
        var vm = NewVm(new[]
        {
            Entry(IdA, new AppId(4000), "Mod A"),
        }, source);

        await vm.LoadAsync();
        await vm.CheckForUpdatesAsync();

        Assert.Equal(0, vm.UpdateCount);
        Assert.False(vm.HasUpdates);
        Assert.Contains("更新检查失败", vm.UpdateHint);
        Assert.Empty(vm.UpdateCandidates);
        Assert.False(vm.Rows[0].HasUpdate);
    }

    [WpfFact]
    public async Task Check_Updates_Without_Baseline_Remains_Unknown()
    {
        var source = new StubUpdateSource(Result<IReadOnlyList<ModUpdateCandidate>, SteamError>
            .Ok(Array.Empty<ModUpdateCandidate>()));
        var vm = NewVm(new[]
        {
            Entry(IdA, new AppId(4000), "Mod A"),
        }, source);

        await vm.LoadAsync();
        await vm.CheckForUpdatesAsync();

        Assert.Equal(0, vm.UpdateCount);
        Assert.Contains("待核验", vm.UpdateHint);
    }

    [WpfFact]
    public async Task Empty_Library_Check_Makes_No_Call()
    {
        var source = new StubUpdateSource(Result<IReadOnlyList<ModUpdateCandidate>, SteamError>
            .Ok(Array.Empty<ModUpdateCandidate>()));
        var vm = NewVm(Array.Empty<ModLibraryEntry>(), source);

        await vm.LoadAsync();
        Assert.False(vm.CheckForUpdatesCommand.CanExecute(null)); // 空库=命令禁用
    }

    /// <summary>1.x 学费端到端：入队=询问手势（用户点钮），不自动下载。</summary>
    [WpfFact]
    public async Task Enqueue_All_Updates_After_Ask_Gesture()
    {
        var source = new StubUpdateSource(Result<IReadOnlyList<ModUpdateCandidate>, SteamError>.Ok(new[]
        {
            Candidate(IdA, new AppId(4000), "Mod A"),
            Candidate(IdB, new AppId(440), "Mod B"),
        }));
        var queue = new StubQueue();
        var vm = NewVm(new[]
        {
            Entry(IdA, new AppId(4000), "Mod A"),
            Entry(IdB, new AppId(440), "Mod B"),
        }, source, queue);

        await vm.LoadAsync();
        await vm.CheckForUpdatesAsync();
        Assert.Equal(2, vm.UpdateCandidates.Count);

        await vm.EnqueueAllUpdatesAsync();

        Assert.Equal(2, queue.Enqueued.Count);
        Assert.Contains("已加入下载队列", vm.UpdateHint);
        Assert.Equal(0, vm.UpdateCount);
        Assert.Empty(vm.UpdateCandidates);
        Assert.False(vm.Rows[0].HasUpdate); // 角标清零
    }

    /// <summary>未注入更新源/队列时（t51 旧两参构造）=命令禁用，保持开放封闭。</summary>
    [WpfFact]
    public async Task Without_Source_Commands_Disabled()
    {
        var vm = NewVm(new[] { Entry(IdA, new AppId(4000), "Mod A") });
        await vm.LoadAsync();

        Assert.False(vm.CheckForUpdatesCommand.CanExecute(null));
        Assert.False(vm.EnqueueAllUpdatesCommand.CanExecute(null));
    }
    private sealed class ScriptedSource : IWorkshopUpdateSource
    {
        public Func<IReadOnlyList<InstalledModSnapshot>, CancellationToken, Task<Result<IReadOnlyList<ModUpdateCandidate>, SteamError>>> Handler { get; set; }
            = (_, _) => Task.FromResult(Result<IReadOnlyList<ModUpdateCandidate>, SteamError>.Ok(Array.Empty<ModUpdateCandidate>()));
        public Task<Result<IReadOnlyList<ModUpdateCandidate>, SteamError>> CheckUpdatesAsync(
            IReadOnlyList<InstalledModSnapshot> installed, CancellationToken ct = default) => Handler(installed, ct);
    }

    [WpfFact]
    public async Task Scoped_Check_And_Reload_Preserve_Other_Game_Updates_Even_When_Target_Fails()
    {
        var a = new AppId(4000);
        var b = new AppId(440);
        var source = new ScriptedSource();
        source.Handler = (_, _) => Task.FromResult(Result<IReadOnlyList<ModUpdateCandidate>, SteamError>.Ok(
            new[] { Candidate(IdA, a, "A"), Candidate(IdB, b, "B") }));
        var vm = new LibraryPageViewModel(new StubScanner(new[] { Entry(IdA, a, "A"), Entry(IdB, b, "B") }),
            new PathService(PathMode.Portable, AppContext.BaseDirectory), source);
        await vm.LoadAsync();
        await vm.CheckForUpdatesAsync();
        await vm.LoadAsync(); // Real news entry reloads the library before its scoped check.
        Assert.All(vm.Rows, row => Assert.True(row.HasUpdate));
        source.Handler = (installed, _) =>
        {
            Assert.Equal(IdB, Assert.Single(installed).ItemId);
            return Task.FromResult(Result<IReadOnlyList<ModUpdateCandidate>, SteamError>.Ok(Array.Empty<ModUpdateCandidate>()));
        };
        await vm.CheckForUpdatesAsync(b);
        Assert.Equal(IdA, Assert.Single(vm.UpdateCandidates).ItemId);
        Assert.Equal(1, vm.UpdateCount);
        Assert.True(vm.Rows[0].HasUpdate);
        Assert.False(vm.Rows[1].HasUpdate);
        source.Handler = (_, _) => Task.FromResult(Result<IReadOnlyList<ModUpdateCandidate>, SteamError>.Fail(SteamError.RateLimited));
        await vm.CheckForUpdatesAsync(b);
        Assert.Equal(IdA, Assert.Single(vm.UpdateCandidates).ItemId);
        Assert.True(vm.Rows[0].HasUpdate);
        Assert.Contains("失败", vm.UpdateHint);
    }

    [WpfFact]
    public async Task Cancelled_Stale_Check_Cannot_Replace_Newer_Game_Result()
    {
        var a = new AppId(4000);
        var b = new AppId(440);
        var late = new TaskCompletionSource<Result<IReadOnlyList<ModUpdateCandidate>, SteamError>>();
        var source = new ScriptedSource { Handler = (_, _) => late.Task }; // Deliberately ignores cancellation.
        var vm = new LibraryPageViewModel(new StubScanner(new[] { Entry(IdA, a, "A"), Entry(IdB, b, "B") }),
            new PathService(PathMode.Portable, AppContext.BaseDirectory), source);
        await vm.LoadAsync();
        using var cancel = new CancellationTokenSource();
        var oldCheck = vm.CheckForUpdatesAsync(a, cancel.Token);
        cancel.Cancel();
        await oldCheck;
        Assert.False(vm.IsChecking);
        source.Handler = (_, _) => Task.FromResult(Result<IReadOnlyList<ModUpdateCandidate>, SteamError>.Ok(new[] { Candidate(IdB, b, "B") }));
        await vm.CheckForUpdatesAsync(b);
        late.SetResult(Result<IReadOnlyList<ModUpdateCandidate>, SteamError>.Ok(new[] { Candidate(IdA, a, "A") }));
        await Task.Yield();
        Assert.Equal(IdB, Assert.Single(vm.UpdateCandidates).ItemId);
        Assert.False(vm.Rows[0].HasUpdate);
        Assert.True(vm.Rows[1].HasUpdate);
        Assert.Equal(1, vm.UpdateCount);
    }    [WpfFact]
    public async Task Update_Confirmation_Cancel_Enqueues_Nothing_And_Disables_Reentry()
    {
        var app = new AppId(4000);
        var queue = new StubQueue();
        var confirmation = new TaskCompletionSource<bool>();
        var asks = 0;
        var source = new StubUpdateSource(Result<IReadOnlyList<ModUpdateCandidate>, SteamError>.Ok(new[] { Candidate(IdA, app, "A") }));
        var vm = new LibraryPageViewModel(new StubScanner(new[] { Entry(IdA, app, "A") }),
            new PathService(PathMode.Portable, AppContext.BaseDirectory), source, queue,
            confirmUpdates: count => { asks++; Assert.Equal(1, count); return confirmation.Task; });
        await vm.LoadAsync();
        await vm.CheckForUpdatesAsync();
        Assert.True(vm.EnqueueAllUpdatesCommand.CanExecute(null));
        Assert.True(vm.EnqueueRowUpdateCommand.CanExecute(vm.Rows[0]));
        var pending = vm.EnqueueAllUpdatesAsync();
        Assert.False(vm.EnqueueAllUpdatesCommand.CanExecute(null));
        Assert.False(vm.EnqueueRowUpdateCommand.CanExecute(vm.Rows[0]));
        await vm.EnqueueRowUpdateAsync(vm.Rows[0]);
        Assert.Equal(1, asks);
        confirmation.SetResult(false);
        await pending;
        Assert.Empty(queue.Enqueued);
        Assert.Single(vm.UpdateCandidates);
        Assert.True(vm.Rows[0].HasUpdate);
        Assert.True(vm.EnqueueAllUpdatesCommand.CanExecute(null));
        Assert.Contains("取消", vm.UpdateHint);
    }

    [WpfFact]
    public async Task Confirmed_Row_Update_Only_Enqueues_Selected_Candidate_And_Failure_Preserves_Remainder()
    {
        var app = new AppId(4000);
        var source = new StubUpdateSource(Result<IReadOnlyList<ModUpdateCandidate>, SteamError>.Ok(new[]
            { Candidate(IdA, app, "A"), Candidate(IdB, app, "B") }));
        var accepted = new List<DownloadTask>();
        var vm = new LibraryPageViewModel(new StubScanner(new[] { Entry(IdA, app, "A"), Entry(IdB, app, "B") }),
            new PathService(PathMode.Portable, AppContext.BaseDirectory), source,
            enqueueDownload: task => { accepted.Add(task); return Task.CompletedTask; },
            confirmUpdates: _ => Task.FromResult(true));
        await vm.LoadAsync();
        await vm.CheckForUpdatesAsync();
        await vm.EnqueueRowUpdateAsync(vm.Rows[1]);
        Assert.Equal(IdB, Assert.Single(accepted).Item.Id);
        Assert.Equal(IdA, Assert.Single(vm.UpdateCandidates).ItemId);
        Assert.True(vm.Rows[0].HasUpdate);
        Assert.False(vm.Rows[1].HasUpdate);
        Assert.False(vm.EnqueueRowUpdateCommand.CanExecute(vm.Rows[1]));

        var calls = 0;
        var failingVm = new LibraryPageViewModel(new StubScanner(new[] { Entry(IdA, app, "A"), Entry(IdB, app, "B") }),
            new PathService(PathMode.Portable, AppContext.BaseDirectory), source,
            enqueueDownload: _ => ++calls == 1 ? Task.CompletedTask : Task.FromException(new IOException("queue unavailable")),
            confirmUpdates: _ => Task.FromResult(true));
        await failingVm.LoadAsync();
        await failingVm.CheckForUpdatesAsync();
        await failingVm.EnqueueAllUpdatesAsync();
        Assert.Equal(2, calls);
        Assert.Equal(IdB, Assert.Single(failingVm.UpdateCandidates).ItemId);
        Assert.False(failingVm.Rows[0].HasUpdate);
        Assert.True(failingVm.Rows[1].HasUpdate);
        Assert.Contains("入队失败", failingVm.UpdateHint);
        Assert.True(failingVm.EnqueueAllUpdatesCommand.CanExecute(null));
    }
    private sealed class MutableScanner : ILibraryScanner
    {
        public string Fingerprint { get; set; } = "first";
        public Task<IReadOnlyList<ModLibraryEntry>> ScanAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ModLibraryEntry>>(new[] { Entry(IdA, new AppId(4000), "A") with { ScanFingerprint = Fingerprint } });
    }
    private sealed class ReportSource : IWorkshopUpdateSource
    {
        public List<bool> ForceRefreshes { get; } = new();
        public Task<Result<IReadOnlyList<ModUpdateCandidate>, SteamError>> CheckUpdatesAsync(IReadOnlyList<InstalledModSnapshot> installed, CancellationToken ct = default)
            => Task.FromResult(Result<IReadOnlyList<ModUpdateCandidate>, SteamError>.Ok(Array.Empty<ModUpdateCandidate>()));
        public Task<Result<WorkshopUpdateReport, SteamError>> CheckReportAsync(IReadOnlyList<InstalledModSnapshot> installed, bool forceRefresh = false, CancellationToken ct = default)
        {
            ForceRefreshes.Add(forceRefresh);
            Assert.Null(Assert.Single(installed).LocalLastUpdatedUtc); // No directory-ctime substitute.
            return Task.FromResult(Result<WorkshopUpdateReport, SteamError>.Ok(new WorkshopUpdateReport(
                Array.Empty<ModUpdateCandidate>(), new Dictionary<PublishedFileId, string> { [IdA] = "待核验：缺少安装基线" })));
        }
    }

    [WpfFact]
    public async Task Enter_Library_Deduplicates_Scan_Changes_But_Manual_Check_Forces_Refresh_And_Unknown_Is_Visible()
    {
        var scanner = new MutableScanner();
        var source = new ReportSource();
        var vm = new LibraryPageViewModel(scanner, new PathService(PathMode.Portable, AppContext.BaseDirectory), source);
        await vm.LoadAsync(checkForUpdates: true);
        Assert.Equal(new[] { false }, source.ForceRefreshes);
        Assert.Contains("待核验", vm.Rows[0].UpdateStatus);
        Assert.Contains("未声称", vm.UpdateHint);
        Assert.Equal(0, vm.UpdateCount);
        await vm.LoadAsync(checkForUpdates: true);
        Assert.Single(source.ForceRefreshes);
        scanner.Fingerprint = "changed";
        await vm.LoadAsync(checkForUpdates: true);
        Assert.Equal(2, source.ForceRefreshes.Count);
        await vm.CheckForUpdatesAsync();
        Assert.True(source.ForceRefreshes.Last());
        Assert.Equal(3, source.ForceRefreshes.Count);
    }
}
