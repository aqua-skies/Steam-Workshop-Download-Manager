using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Input;
using Swdm2.App.Library;
using Swdm2.Core.Domain;
using Swdm2.Core.Paths;
using Swdm2.Downloads.Queue;
using Swdm2.Steam.Workshop;

namespace Swdm2.App.ViewModels;

/// <summary>
/// 库页 VM(D5.12;P0 旅程 5「下载→库」载体；D6.2 更新检查 t59)。
/// 呈现契约：已下载 mod 列表（分类/扫描结果）+打开目录+更新检查（不阻塞主线程）。
/// 数据源=ILibraryScanner（t51 默认 LocalLibraryScanner 轻扫；D6.1 阶段 6
/// 接入真实库管理扫描/导入导出——依赖时延后，本 VM 不变）。
/// 更新检查=IWorkshopUpdateSource（t59 真实实现走 GetPublishedFileDetails 批量链）;
/// **1.x 学费：检查→通知+入队询问，绝不自动下载**（自动更新检查只刷新角标，
/// 下载须用户点「下载全部更新」；弹窗真实阻塞规则在 FlaUI 层处理）。
/// 空库=诚实空态文案，不造假条目（1.x 学费同族）。
/// </summary>
public sealed class LibraryPageViewModel : ViewModelBase, Swdm2.App.Ui.Pages.IInFlightCancellation
{
    private readonly ILibraryScanner _scanner;
    private readonly IPathService _paths;
    private readonly IWorkshopUpdateSource? _updateSource;
    private readonly IDownloadQueue? _queue;
    private readonly Func<DownloadTask, Task>? _enqueueDownload;
    private readonly Action? _onUpdatesEnqueued;
    private readonly Func<int, Task<bool>>? _confirmUpdates;
    private CancellationTokenSource? _updateRequest;
    private long _updateGeneration;
    private long _scanGeneration;
    private CancellationTokenSource? _scanRequest;
    private string? _lastAutoFingerprint;
    private DateTimeOffset _lastAutoCheck;
    private bool _lastCheckSucceeded;
    private readonly Dictionary<string, string> _unknownUpdates = new();
    private readonly HashSet<string> _checkedItems = new();
    private bool _isEnqueuing;
    private bool _isLoading;
    private bool _isChecking;
    private bool _hasUpdateHint;
    private bool _hasUpdates;
    private int _updateCount;
    private string _updateHint = string.Empty;
    private string _emptyHint = "库为空——下载完成的 mod 会自动出现在这里";
    private LibraryRow? _selectedRow;

    /// <summary>库条目行（标题/AppId/路径/大小/更新标记；分类=按游戏 AppId 分组）。</summary>
    public ObservableCollection<LibraryRow> Rows { get; } = new();

    /// <summary>按游戏分组的分类视图（键=AppId 显示名）。</summary>
    public ObservableCollection<LibraryGroup> Groups { get; } = new();

    /// <summary>更新候选列表（t59;标题+远端时间+差异；深拷贝语义=检查刷新即重建）。</summary>
    public ObservableCollection<ModUpdateCandidate> UpdateCandidates { get; } = new();

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    /// <summary>更新检查中（异步不阻塞主线程；命令期间禁用）。</summary>
    public bool IsChecking
    {
        get => _isChecking;
        private set => SetProperty(ref _isChecking, value);
    }

    /// <summary>可更新 mod 数（角标 Source;0=无角标）。</summary>
    public int UpdateCount
    {
        get => _updateCount;
        private set
        {
            if (SetProperty(ref _updateCount, value))
                HasUpdates = value > 0;
        }
    }

    /// <summary>更新提示文案（非阻塞 Hint;空串=无更新态）。</summary>
    public string UpdateHint
    {
        get => _updateHint;
        private set
        {
            if (SetProperty(ref _updateHint, value))
                HasUpdateHint = !string.IsNullOrEmpty(value);
        }
    }

    /// <summary>更新提示可见性（bool→Visibility 转换器源。</summary>
    public bool HasUpdateHint
    {
        get => _hasUpdateHint;
        private set => SetProperty(ref _hasUpdateHint, value);
    }

    /// <summary>有更新（角标可见源；UpdateCount&gt;0)。</summary>
    public bool HasUpdates
    {
        get => _hasUpdates;
        private set => SetProperty(ref _hasUpdates, value);
    }

    /// <summary>空态提示（无库条目时；诚实文案）。</summary>
    public string EmptyHint
    {
        get => _emptyHint;
        private set => SetProperty(ref _emptyHint, value);
    }

    public LibraryRow? SelectedRow
    {
        get => _selectedRow;
        set => SetProperty(ref _selectedRow, value);
    }

    public LibraryNewsFavoritesViewModel NewsFavorites { get; }
    public ICommand RefreshCommand { get; }
    public ICommand OpenDirectoryCommand { get; }
    public ICommand CheckForUpdatesCommand { get; }
    public ICommand EnqueueAllUpdatesCommand { get; }
    public ICommand EnqueueRowUpdateCommand { get; }

    public LibraryPageViewModel(ILibraryScanner scanner, IPathService paths,
        IWorkshopUpdateSource? updateSource = null, IDownloadQueue? queue = null, Swdm2.App.News.NewsFavoritesService? newsFavorites = null,
        Func<DownloadTask, Task>? enqueueDownload = null, Action? onUpdatesEnqueued = null,
        Func<int, Task<bool>>? confirmUpdates = null)
    {
        _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        _updateSource = updateSource;
        _queue = queue;
        _enqueueDownload = enqueueDownload;
        _onUpdatesEnqueued = onUpdatesEnqueued;
        _confirmUpdates = confirmUpdates;
        NewsFavorites = new LibraryNewsFavoritesViewModel(newsFavorites ?? new Swdm2.App.News.NewsFavoritesService());

        RefreshCommand = new RelayCommand(async () => await LoadAsync(checkForUpdates: true, forceRefresh: true), () => !IsLoading);
        OpenDirectoryCommand = new RelayCommand(OpenDirectory, () => SelectedRow is not null);
        CheckForUpdatesCommand = new RelayCommand(async () => await CheckForUpdatesAsync(),
            () => _updateSource is not null && !IsChecking && !IsLoading && Rows.Count > 0);
        EnqueueAllUpdatesCommand = new RelayCommand(async () => await EnqueueAllUpdatesAsync(),
            () => CanEnqueueUpdates && UpdateCandidates.Count > 0);
        EnqueueRowUpdateCommand = new RelayCommand(async parameter =>
        {
            if (parameter is LibraryRow row) await EnqueueRowUpdateAsync(row);
        }, parameter => parameter is LibraryRow row && CanEnqueueUpdates && CandidateFor(row) is not null);
    }

    private bool CanEnqueueUpdates => (_enqueueDownload is not null || _queue is not null)
        && _confirmUpdates is not null && !IsChecking && !IsLoading && !_isEnqueuing;
    private ModUpdateCandidate? CandidateFor(LibraryRow row) => Rows.Contains(row)
        ? UpdateCandidates.FirstOrDefault(c => c.ItemId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) == row.ItemIdText
            && c.RemoteItem.AppId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) == row.AppIdText) : null;

    /// <summary>
    /// 更新检查（t59;后台线程请求→主线程更新 UI;**不自动下载**——
    /// 仅刷新候选/角标/提示，下载=用户 EnqueueAllUpdates 手势）。
    /// </summary>
    public async Task CheckForUpdatesAsync(AppId? gameId = null, CancellationToken ct = default, bool forceRefresh = true)
    {
        if (_updateSource is null || IsChecking || _isEnqueuing) return;
        if (!Rows.Any(r => gameId is null || r.AppIdText == gameId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)))
        {
            UpdateHint = "该游戏尚无已下载的 Mod 可检查。";
            return;
        }
        using var request = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _updateRequest = request;
        var generation = ++_updateGeneration;
        _lastCheckSucceeded = false;
        IsChecking = true;
        try
        {
            // Compare only explicitly persisted remote baselines. Directory time is not a remote version.
            var snapshots = Rows
                .Where(r => gameId is null || r.AppIdText == gameId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .Select(r => new InstalledModSnapshot(
                    new PublishedFileId(ulong.Parse(r.ItemIdText, System.Globalization.CultureInfo.InvariantCulture)),
                    r.Baseline?.RemoteUpdatedUtc, r.Baseline?.ContentHandle, r.Baseline?.RemoteSize,
                    r.Baseline?.VerifiedInstalledVersion == true, new AppId(int.Parse(r.AppIdText, System.Globalization.CultureInfo.InvariantCulture))))
                .ToList();

            var result = await _updateSource.CheckReportAsync(snapshots, forceRefresh, request.Token).WaitAsync(request.Token)
                .ConfigureAwait(true);
            if (generation != _updateGeneration || request.IsCancellationRequested) return;

            if (!result.IsOk)
            {
                UpdateHint = $"更新检查失败（{result.Error}）——稍后再试";
                return;
            }
            foreach (var old in UpdateCandidates.Where(c => gameId is null || c.RemoteItem.AppId == gameId).ToList())
                UpdateCandidates.Remove(old);
            foreach (var key in _unknownUpdates.Keys.Where(key => gameId is null || key.StartsWith(gameId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":", StringComparison.Ordinal)).ToList())
                _unknownUpdates.Remove(key);
            foreach (var row in Rows.Where(row => gameId is null || row.AppIdText == gameId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)))
            {
                _checkedItems.Add(row.AppIdText + ":" + row.ItemIdText);
                if (result.Value!.Unknown.TryGetValue(new PublishedFileId(ulong.Parse(row.ItemIdText, System.Globalization.CultureInfo.InvariantCulture)), out var unknown))
                    _unknownUpdates[row.AppIdText + ":" + row.ItemIdText] = unknown;
            }
            foreach (var c in result.Value!.Candidates.Where(c => snapshots.Any(s => s.ItemId == c.ItemId)
                && (gameId is null || c.RemoteItem.AppId == gameId)))
            {
                UpdateCandidates.Add(c);

            }
            _lastCheckSucceeded = true;
            RefreshUpdateMarks();
            UpdateHint = UpdateCount > 0
                ? $"{UpdateCount} 个 mod 有更新（远端版本新于本地）" + (_unknownUpdates.Count > 0 ? $"；{_unknownUpdates.Count} 个待核验" : "")
                : _unknownUpdates.Count > 0 ? $"{_unknownUpdates.Count} 个 Mod 待核验，未声称已是最新版本。" : "全部为最新版本";
        }
        catch (OperationCanceledException)
        {
            if (generation == _updateGeneration) UpdateHint = "更新检查已取消，保留此前结果。";
        }
        catch (Exception)
        {
            if (generation != _updateGeneration) return;
            UpdateHint = "更新检查失败（网络或数据异常）——稍后再试";
        }
        finally
        {
            if (generation == _updateGeneration)
            {
                _updateRequest = null;
                IsChecking = false;
            }
            // 命令可用性刷新（CanExecute 依赖 UpdateCandidates/IsChecking)
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();
        }
    }

    public void CancelInFlight()
    {
        ++_updateGeneration;
        ++_scanGeneration;
        _scanRequest?.Cancel();
        _scanRequest = null;
        IsLoading = false;
        _updateRequest?.Cancel();
        _updateRequest = null;
        IsChecking = false;
    }

    private void RefreshUpdateMarks()
    {
        UpdateCount = UpdateCandidates.Count;
        foreach (var row in Rows)
        {
            row.HasUpdate = UpdateCandidates.Any(c => c.ItemId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) == row.ItemIdText
                && c.RemoteItem.AppId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) == row.AppIdText);
            row.UpdateStatus = row.HasUpdate ? "有可用更新" : _unknownUpdates.TryGetValue(row.AppIdText + ":" + row.ItemIdText, out var unknown)
                ? unknown : _checkedItems.Contains(row.AppIdText + ":" + row.ItemIdText) && row.Baseline?.VerifiedInstalledVersion == true
                    ? "未发现内容版本变化" : row.Baseline?.VerifiedInstalledVersion == true ? "尚未检查更新" : "待核验：安装版本基线未知";
        }
    }

    /// <summary>
    /// 入队询问后的下载手势（1.x 学费：询问才入队，不自动下载）。
    /// 候选 RemoteItem→DownloadTask→IDownloadQueue（同 t46 下载链）。
    /// </summary>
    public Task EnqueueAllUpdatesAsync() => EnqueueUpdatesAsync(UpdateCandidates.ToList());

    public Task EnqueueRowUpdateAsync(LibraryRow row) => EnqueueUpdatesAsync(
        CandidateFor(row) is { } candidate ? new[] { candidate } : Array.Empty<ModUpdateCandidate>());

    private async Task EnqueueUpdatesAsync(IReadOnlyList<ModUpdateCandidate> candidates)
    {
        if (!CanEnqueueUpdates || candidates.Count == 0)
            return;
        _isEnqueuing = true;
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
        var enqueued = 0;
        string? failure = null;
        var confirmed = false;
        try
        {
            confirmed = await _confirmUpdates!(candidates.Count);
            if (!confirmed) return;
            foreach (var candidate in candidates)
            {
                if (!UpdateCandidates.Contains(candidate)) continue;
                var dest = Path.Combine(_paths.WorkshopContent(candidate.RemoteItem.AppId),
                    candidate.RemoteItem.Id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
                var task = new DownloadTask(
                    DownloadTaskId.New(),
                    candidate.RemoteItem,
                    candidate.RemoteItem.AppId,
                    dest);
                if (_enqueueDownload is not null) await _enqueueDownload(task);
                else await _queue!.EnqueueAsync(task);
                enqueued++;
                UpdateCandidates.Remove(candidate);
            }
        }
        catch (Exception ex)
        {
            failure = ex.Message;
        }
        finally
        {
            UpdateHint = failure is null
                ? confirmed ? $"{enqueued} 个更新已加入下载队列" : "已取消更新，未加入下载队列。"
                : $"已加入 {enqueued} 个更新，入队失败：{failure}；其余更新保留，可重试。";
            RefreshUpdateMarks();
            _isEnqueuing = false;
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();
        }
        if (enqueued > 0) _onUpdatesEnqueued?.Invoke();
    }

    /// <summary>加载库（扫描；失败=空态提示带错误信息，不抛）。</summary>
    public async Task LoadAsync(bool checkForUpdates = false, bool forceRefresh = false)
    {
        if (_isEnqueuing) return;
        CancelInFlight();
        using var scanRequest = new CancellationTokenSource();
        _scanRequest = scanRequest;
        var scanGeneration = ++_scanGeneration;
        IsLoading = true;
        try
        {
            var entries = await _scanner.ScanAsync(scanRequest.Token).WaitAsync(scanRequest.Token).ConfigureAwait(true);
            if (scanGeneration != _scanGeneration || scanRequest.IsCancellationRequested) return;
            Rows.Clear();
            Groups.Clear();
            foreach (var e in entries)
                Rows.Add(new LibraryRow(e));

            RefreshUpdateMarks();

            // 分类=按游戏 AppId 分组
            foreach (var g in Rows.GroupBy(r => r.AppIdText)
                         .Select(g => new LibraryGroup(g.Key, g.ToList())))
                Groups.Add(g);

            EmptyHint = Rows.Count > 0
                ? $"{Rows.Count} 个条目 · {Groups.Count} 个游戏"
                : "库为空——下载完成的 mod 会自动出现在这里";
            if (checkForUpdates && Rows.Count > 0)
            {
                var fingerprint = string.Join("|", entries.OrderBy(e => e.AppId.Value).ThenBy(e => e.ItemId.Value)
                    .Select(e => $"{e.AppId.Value}:{e.ItemId.Value}:{e.ScanFingerprint}"));
                // Six-hour plan TTL starting point, pending real-service calibration.
                if (forceRefresh || fingerprint != _lastAutoFingerprint || DateTimeOffset.UtcNow - _lastAutoCheck >= TimeSpan.FromHours(6))
                {
                    await CheckForUpdatesAsync(forceRefresh: forceRefresh);
                    if (_lastCheckSucceeded) { _lastAutoFingerprint = fingerprint; _lastAutoCheck = DateTimeOffset.UtcNow; }
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (UnauthorizedAccessException)
        {
            EmptyHint = "库扫描失败（目录不可读）——请检查库目录权限";
        }
        catch (IOException)
        {
            EmptyHint = "库扫描失败：文件读取错误，请确认磁盘和目录可用后刷新";
        }
        catch (Exception ex)
        {
            // Keep programming failures distinguishable from permission failures.
            // Exception messages may contain private paths; expose only the type.
            EmptyHint = $"库扫描失败：程序异常（{ex.GetType().Name}），请重试或反馈问题";
        }
        finally
        {
            if (scanGeneration == _scanGeneration)
            {
                _scanRequest = null;
                IsLoading = false;
            }
        }
    }

    private void OpenDirectory()
    {
        if (SelectedRow is null) return;
        var abs = Path.Combine(_paths.SteamCmdDirectory, "steamapps", "workshop",
            "content", SelectedRow.AppIdText, SelectedRow.ItemIdText);
        if (!Directory.Exists(abs))
        {
            EmptyHint = "目录不存在（可能已被移动或删除）";
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", abs) { UseShellExecute = true });
        }
        catch (Exception)
        {
            // 打开失败=状态文案（不崩）
            EmptyHint = "打开目录失败（explorer 启动失败）";
        }
    }
}

/// <summary>库行 VM（呈现契约：标题/AppId/路径/大小/更新标记）。</summary>
public sealed class LibraryRow : ViewModelBase
{
    public InstalledModBaseline? Baseline { get; }
    private string _updateStatus = "待核验：尚未检查";
    public string UpdateStatus { get => _updateStatus; internal set => SetProperty(ref _updateStatus, value); }
    public string Title { get; }
    public string AppIdText { get; }
    public string ItemIdText { get; }
    public string RelativePath { get; }
    public string SizeText { get; }
    public DateTime InstalledAtUtc { get; }

    /// <summary>物品元数据声明的更新时间（t59 更新检查基线；可空）。</summary>
    public DateTime? ItemLastUpdatedUtc { get; }

    private bool _hasUpdate;

    /// <summary>可更新标记（t59 角标/行标记；检查后刷新）。</summary>
    public bool HasUpdate
    {
        get => _hasUpdate;
        set => SetProperty(ref _hasUpdate, value);
    }

    public LibraryRow(ModLibraryEntry entry)
    {
        Baseline = entry.Baseline;
        Title = string.IsNullOrWhiteSpace(entry.Title) ? entry.ItemId.Value.ToString() : entry.Title;
        AppIdText = entry.AppId.Value.ToString();
        ItemIdText = entry.ItemId.Value.ToString();
        RelativePath = entry.RelativePath;
        SizeText = entry.FileSize is null ? "未知" : HumanBytes(entry.FileSize.Value);
        InstalledAtUtc = entry.InstalledAtUtc;
        ItemLastUpdatedUtc = entry.ItemLastUpdatedUtc;
    }

    private static string HumanBytes(ulong bytes) => bytes switch
    {
        < 1024UL => $"{bytes} B",
        < 1024UL * 1024UL => $"{bytes / 1024.0:F1} KB",
        < 1024UL * 1024UL * 1024UL => $"{bytes / (1024.0 * 1024.0):F1} MB",
        _ => $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} GB",
    };

    public override string ToString() => $"{Title} ({AppIdText}/{ItemIdText})";
}

/// <summary>库分类组（按游戏 AppId)。</summary>
public sealed class LibraryGroup
{
    public string AppIdText { get; }
    public IReadOnlyList<LibraryRow> Rows { get; }

    public LibraryGroup(string appIdText, IReadOnlyList<LibraryRow> rows)
    {
        AppIdText = appIdText;
        Rows = rows;
    }
}
