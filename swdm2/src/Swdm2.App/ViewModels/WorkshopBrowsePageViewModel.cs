using System.Collections.ObjectModel;
using Swdm2.App.Games;
using System.Globalization;
using System.Threading;
using Swdm2.Core.Domain;
using Swdm2.Steam.Workshop;
using System.ComponentModel;
using System.Windows.Input;
using Swdm2.Core.Results;
using Swdm2.Downloads.Providers;
using Swdm2.Downloads.Queue;
using Swdm2.App.Ui.Pages;

namespace Swdm2.App.ViewModels;

/// <summary>
/// 工坊浏览页 VM(D5.5):
/// - 筛选链：搜索（标题子串）+标签（精确含）+作者（子串）→排序→分页
/// - 每次筛选变更=**重建集合**（C1:不原地改；1.x clear/rebuild 闪烁教训=绑定新引用而非换内容）
/// - 分页：PageSize=50/100/200/0（0=不分页全部交给虚拟化）；分页+虚拟化正交（分页省源、虚拟化省 DOM)
/// - 千项流畅性：源 1000→单页最多 PageSize 或全部；ScrollRenderFrames 由页面代码层计（帧计数）
/// </summary>
public sealed class WorkshopBrowsePageViewModel : ViewModelBase, IInFlightCancellation
{
    private IReadOnlyList<WorkshopBrowseItem> _source;
    private string? _errorMessage;

    /// <summary>分页后条目（ListBox 绑定源；重建=重新引用）。</summary>
    public ObservableCollection<WorkshopBrowseItem> PageItems { get; } = new();

    public ObservableCollection<string> TagOptions { get; }

    private string _searchText = string.Empty;
    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) Rebuild(); }
    }

    private string? _tagFilter;
    /// <summary>标签筛选（null=全部）。</summary>
    public string? TagFilter
    {
        get => _tagFilter;
        set { if (SetProperty(ref _tagFilter, value)) Rebuild(); }
    }

    private string _authorFilter = string.Empty;
    public string AuthorFilter
    {
        get => _authorFilter;
        set { if (SetProperty(ref _authorFilter, value)) Rebuild(); }
    }

    private BrowseSortKey _sortKey = BrowseSortKey.Subscribers;
    public BrowseSortKey SortKey
    {
        get => _sortKey;
        set
        {
            if (SetProperty(ref _sortKey, value))
            {
                RaisePropertyChanged(nameof(SortKeyAsIndex));
                Rebuild();
            }
        }
    }

    private bool _sortDescending = true;
    public bool SortDescending
    {
        get => _sortDescending;
        set { if (SetProperty(ref _sortDescending, value)) Rebuild(); }
    }

    private int _pageSize = 100;
    /// <summary>页大小：50/100/200/0（0=全部，交给虚拟化）。</summary>
    public int PageSize
    {
        get => _pageSize;
        set
        {
            if (SetProperty(ref _pageSize, value))
            {
                RaisePropertyChanged(nameof(PageSizeAsIndex));
                Rebuild();
            }
        }
    }


    /// <summary>排序组合框索引桥（TwoWay:0=Title/1=Subscribers/2=UpdatedAt)。</summary>
    public int SortKeyAsIndex
    {
        get => (int)SortKey;
        set
        {
            if (value >= 0 && value <= 2 && (BrowseSortKey)value != SortKey)
                SortKey = (BrowseSortKey)value;
        }
    }

    /// <summary>每页组合框索引桥（0=50/1=100/2=200/3=全部）。</summary>
    public int PageSizeAsIndex
    {
        get => PageSize switch { 50 => 0, 100 => 1, 200 => 2, 0 => 3, _ => 1 };
        set
        {
            var size = value switch { 0 => 50, 1 => 100, 2 => 200, 3 => 0, _ => 100 };
            if (size != PageSize) PageSize = size;
        }
    }

    /// <summary>标签筛选桥（组合框=“全部”→null)。</summary>
    public string? SelectedTag
    {
        get => TagFilter ?? "全部";
        set
        {
            var v = value == "全部" ? null : value;
            if (v != TagFilter) TagFilter = v;
        }
    }

    /// <summary>计数标签文本（筛选后/源）。</summary>
    public string ItemCountText => $"筛选 {FilteredCount:N0} / 共 {SourceCount:N0} 项";

    /// <summary>分页标签文本。</summary>
    public string PageLabelText => PageSize > 0 ? $"第 {CurrentPage} / {TotalPages} 页" : "全部条目";
    private int _currentPage = 1;
    public int CurrentPage
    {
        get => _currentPage;
        private set { SetProperty(ref _currentPage, value); }
    }

    private int _totalPages = 1;
    public int TotalPages
    {
        get => _totalPages;
        private set { SetProperty(ref _totalPages, value); }
    }

    private int _filteredCount;
    /// <summary>筛选后总数（分页前）。</summary>
    public int FilteredCount
    {
        get => _filteredCount;
        private set { SetProperty(ref _filteredCount, value); }
    }

    private int _sourceCount;
    public int SourceCount
    {
        get => _sourceCount;
        private set { SetProperty(ref _sourceCount, value); }
    }

    public ICommand NextPageCommand { get; }
    public ICommand PrevPageCommand { get; }
    public ICommand ResetFiltersCommand { get; }

    // ---- D5.20b:条目级动作（详情跳转+下载入队；缺省=命令禁用，非死钮） ----
    private readonly Action<WorkshopBrowseItem>? _openDetail;
    private readonly Func<WorkshopBrowseItem, DownloadTask>? _downloadTaskFactory;
    private readonly IDownloadQueue? _queue;
    private readonly DownloadsPageViewModel? _downloads;
    private readonly IDownloadProvider? _provider;
    private readonly DownloadScheduler? _scheduler;
    private readonly Action? _navigateToDownloads;

    /// <summary>条目「详情」命令（Browse→Detail 传真实 id;PartDetail=本自身）。</summary>
    public ICommand OpenItemDetailCommand { get; }

    /// <summary>条目「下载」命令（点击入队；IDownloadQueue 契约不变）。</summary>
    public ICommand DownloadItemCommand { get; }

    /// <summary>D9.2:错误态显隐（错误横幅 Visibility 绑定源）。
    /// 计算属性=随 ErrorMessage 变化显式通知（否则 WPF 绑定不更新=t68 实测横幅不现的根因）。</summary>
    public bool HasError => !string.IsNullOrEmpty(_errorMessage);

    /// <summary>D9.2:加载/失败状态文案（失败=明确原因中文，不静默；空=已加载或未加载）。</summary>
    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
                RaisePropertyChanged(nameof(HasError));
        }
    }

    /// <summary>D9.2:是否加载中（防重复并发加载；UI 菊花/禁用提示）。</summary>
    private bool _isLoading;
    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    // ---- G-IA M-IA3 §2.2/§2.4：分区缓存失效守卫 ----
    private AppId? _sectionGameId;

    // ---- G-IA M-IA4 §2.3：在途请求取消 ----
    /// <summary>当前在途加载的 CTS（持有者=最近一次 LoadFromSourceAsync）。</summary>
    private CancellationTokenSource? _loadCts;
    private bool _reloadRequired;
    private IWorkshopBrowseSource? _lastSource;
    private string? _sectionGameName;

    public ICommand RetryCommand { get; }

    /// <summary>当前在途加载的游戏（同游戏二次加载=幂等不重发的比对源）。</summary>
    private AppId? _loadGameId;

    /// <summary>
    /// 本分区参数化的 GameId（§2.4 NoSecondCurrentGame：GameId 只作参数传递，
    /// VM 不自持"当前游戏"状态；此字段=缓存守卫比对持有值，非会话当前游戏）。
    /// </summary>
    public AppId? SectionGameId => _sectionGameId;

    /// <summary>
    /// G-IA §2.2 分区缓存失效守卫：分区 VM 进入时持有 GameId ≠ 会话 GameId
    /// ⇒ 丢弃缓存重载（PCL2 切实例即刷新语义；DefaultGameService 隐式读取的旧
    /// 缓存被显式 GameId 覆盖）。返回 true=缓存已失效需重载（调用方触发
    /// LoadFromSourceAsync）；false=同游戏重入缓存有效（不重复请求，M-IA2
    /// 「重复 Enter 同一游戏=幂等不重发」同族）。在途取消（§2.3）属 M-IA4；
    /// 本方法只做持有比对+失效清理。
    /// </summary>
    public bool EnsureSectionGame(AppId gameId, string? gameName = null)
    {
        ArgumentNullException.ThrowIfNull(gameId);
        var sameGame = _sectionGameId == gameId;
        if (!sameGame || !string.IsNullOrWhiteSpace(gameName))
            _sectionGameName = gameName;
        _sectionGameId = gameId;
        RefreshCurrentGameText();
        // AppId=sealed record（值语义 ==）⇒ 持有比对安全
        if (sameGame && !_reloadRequired)
            return false;
        _reloadRequired = false;
        if (sameGame)
            return true; // A failed refresh must not erase previously displayed results.
        _lastSource = null;
        // 丢弃缓存：集合/计数/错误态回空（Rebuild 由 LoadFromSourceAsync 重做）
        PageItems.Clear();
        _source = Array.Empty<WorkshopBrowseItem>();
        SourceCount = 0;
        FilteredCount = 0;
        CurrentPage = 1;
        TotalPages = 1;
        TagOptions.Clear();
        TagOptions.Add("全部");
        ErrorMessage = null;
        return true;
    }

    /// <summary>Retry the explicitly parameterized section without creating another current-game owner.</summary>
    public Task RetryAsync()
        => !IsLoading && _lastSource is { } source && _sectionGameId is { } gameId
            ? LoadFromSourceAsync(source, gameId)
            : Task.CompletedTask;

    /// <summary>Cancel only the active request; completed content remains available when returning.</summary>
    public void CancelInFlight()
    {
        if (_loadCts is not { } cts)
            return;
        _reloadRequired = true;
        cts.Cancel();
        IsLoading = false;
    }

    /// <summary>
    /// D9.2:从真实工坊源加载条目（失败=ErrorMessage 中文原因+保留旧数据不静默）。
    /// <para>G-IA M-IA4 §2.3 在途请求取消（g_ia_plan §2.3）：
    /// 旧的 <c>if (IsLoading) return</c> 由 token 机制取代消除（不是保留再打补丁）——</para>
    /// <list type="bullet">
    /// <item>同游戏在途二次加载=幂等 return（Fetch 不重发，D9.2 语义保留，
    /// GameSelect 同族防抖语义）。</item>
    /// <item>切游戏进入=入口 Cancel 旧在途请求并新建 CTS（A 的迟到结果不写入
    /// B 的 UI=过期结果不落 UI）。</item>
    /// <item>await 后双守卫（token.IsCancellationRequested||_sectionGameId!=appId）
    /// 丢弃迟到结果；finally 仅当前 token 持有者置 IsLoading=false。</item>
    /// </list>
    /// </summary>
    public async Task LoadFromSourceAsync(
        IWorkshopBrowseSource source, AppId appId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(appId);
        // 同游戏在途二次加载=幂等 return（不重发）；签名不变
        if (_loadCts is { } prior && !prior.IsCancellationRequested && _loadGameId == appId)
            return;
        // 切游戏：取消旧在途请求（A 的迟到结果不落 UI）
        CancelInFlight();
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _loadCts = cts;
        _loadGameId = appId;
        _lastSource = source;
        _reloadRequired = false;
        var token = cts.Token;

        IsLoading = true;
        ErrorMessage = null;
        // G-IA M-IA3 §2.2：加载即记录分区持有 GameId（EnsureSectionGame 比对源）
        if (_sectionGameId != appId)
            _sectionGameName = null;
        _sectionGameId = appId;
        RefreshCurrentGameText();
        try
        {
            var query = new WorkshopBrowseQuery(
                SearchText: appId.Value.ToString(CultureInfo.InvariantCulture),
                Tag: null, Author: null,
                SortKey: (WorkshopBrowseSortKey)SortKey, SortDescending: SortDescending,
                Page: 1, PageSize: 50);
            // Preserve the WPF synchronization context before touching bound collections.
            var result = await source.FetchAsync(query, token);
            // await 后双守卫：被取消（新游戏加载已取代本请求）或分区游戏已变⇒丢弃迟到结果
            if (token.IsCancellationRequested || _sectionGameId != appId)
                return;
            if (result is { IsOk: true, Value: not null })
            {
                var items = WorkshopBrowseItem.FromEntries(result.Value, appId);
                _source = items;
                SourceCount = items.Count;
                UpdateTagOptions(items);
                Rebuild();
                if (items.Count == 0)
                    ErrorMessage = $"工坊条目为 0（appid {appId.Value} 可能无条目或页面结构变化）";
            }
            else
            {
                ErrorMessage = MapErrorMessage(result.Error ?? SteamError.None);
            }
        }
        catch (OperationCanceledException)
        {
            // 被新加载取代（内部 token 取消）=静默不回写（新加载拥有 UI/加载态）；
            // 外部取消=保留"加载已取消"文案（D9.2 语义保留）
            if (ct.IsCancellationRequested && ReferenceEquals(_loadCts, cts))
                ErrorMessage = "加载已取消";
        }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested && ReferenceEquals(_loadCts, cts)
                && _sectionGameId == appId)
                ErrorMessage = $"加载失败：{ex.GetType().Name}（{ex.Message}）";
        }
        finally
        {
            // 仅当前 token 持有者置 IsLoading=false（被取代的旧加载不回写加载态）
            if (ReferenceEquals(_loadCts, cts))
            {
                IsLoading = false;
                _reloadRequired |= token.IsCancellationRequested || HasError;
                _loadCts = null;
                _loadGameId = null;
            }
            cts.Dispose();
        }
    }

    private void UpdateTagOptions(IReadOnlyList<WorkshopBrowseItem> items)
    {
        var options = new[] { "全部" }.Concat(items.SelectMany(item => item.Tags)
            .Where(tag => tag != "全部").Distinct().OrderBy(tag => tag)).ToArray();
        var available = new HashSet<string>(options, StringComparer.Ordinal);
        // Select the surviving fallback before removing a selected obsolete tag.
        // Doing this inside CollectionChanged lets ComboBox retain a stale empty display.
        if (TagFilter is not null && !available.Contains(TagFilter)) TagFilter = null;
        // Retain surviving items (especially the selected "全部") so WPF does not lose
        // its SelectionBoxItem while a two-way binding re-enters a collection reset.
        for (var i = TagOptions.Count - 1; i >= 0; i--)
            if (!available.Contains(TagOptions[i])) TagOptions.RemoveAt(i);
        for (var i = 0; i < options.Length; i++)
        {
            var existing = TagOptions.IndexOf(options[i]);
            if (existing < 0) TagOptions.Insert(i, options[i]);
            else if (existing != i) TagOptions.Move(existing, i);
        }
    }

    /// <summary>SteamError→中文失败原因（1.x"明确不装"纪律）。</summary>
    private static string MapErrorMessage(SteamError err) => err switch
    {
        SteamError.Network => "网络不可达（steamcommunity.com 连接失败；检查代理/网络）",
        SteamError.Timeout => "请求超时（steamcommunity.com 响应过慢）",
        SteamError.RateLimited => "被限流（Steam 429/熔断开态；稍后重试）",
        SteamError.Blocked => "被屏蔽（403;IP/区域限制）",
        SteamError.NotFound => "工坊页 404（appid 无效）",
        SteamError.CircuitOpen => "熔断开（近期多次失败；稍后重试）",
        SteamError.Deserialization => "页面解析失败（Steam 页面结构变更；需适配）",
        SteamError.InvalidConfiguration => "查询配置无效（缺 appid）",
        _ => $"加载失败：{err}",
    };

    // ---- D9.1(t67):当前游戏快切+示例数据显式标注 ----
    private readonly DefaultGameService? _defaultGame;
    private string _currentGameText = "当前游戏：未绑定";

    /// <summary>Current parameterized section label; default binding is only a pre-navigation fallback.</summary>
    public string CurrentGameText
    {
        get => _currentGameText;
        private set => SetProperty(ref _currentGameText, value);
    }

    /// <summary>切换游戏命令（顶栏钮→GameSelect 搜索选择，用户"免点出去切换"）。</summary>
    public ICommand SwitchGameCommand { get; }

    /// <summary>示例数据态（列表为合成样本=醒目标注 banner;真实源接入后 false)。</summary>
    public bool IsSampleData { get; }

    public WorkshopBrowsePageViewModel(IReadOnlyList<WorkshopBrowseItem> source)
        : this(source, null, null, null, null, null, null, null,
               defaultGame: null, switchGame: null, isSampleData: true)
    {
    }

    /// <param name="openDetail">条目→详情页导航（传真实物品 id)。</param>
    /// <param name="downloadTaskFactory">条目→DownloadTask 构建（AppId/标题来自条目）。</param>
    /// <param name="queue">下载队列（入队）。</param>
    /// <param name="downloads">下载页 VM（行注册，与详情页入队同模式）。</param>
    /// <param name="provider">下载 provider（行注册需要）。</param>
    /// <param name="scheduler">调度器（行注册需要）。</param>
    /// <param name="navigateToDownloads">入队后跳下载页（同详情页旅程）。</param>
    /// <param name="defaultGame">D9.1:默认游戏服务（顶栏当前游戏名即时响应）。</param>
    /// <param name="switchGame">D9.1:切换游戏导航（→GameSelect)。</param>
    /// <param name="isSampleData">D9.1:示例数据态（banner 醒目标注）。</param>
    public WorkshopBrowsePageViewModel(
        IReadOnlyList<WorkshopBrowseItem> source,
        Action<WorkshopBrowseItem>? openDetail,
        Func<WorkshopBrowseItem, DownloadTask>? downloadTaskFactory,
        IDownloadQueue? queue,
        DownloadsPageViewModel? downloads,
        IDownloadProvider? provider,
        DownloadScheduler? scheduler,
        Action? navigateToDownloads,
        DefaultGameService? defaultGame = null,
        Action? switchGame = null,
        bool isSampleData = false)
    {
        ArgumentNullException.ThrowIfNull(source);
        _source = source;
        SourceCount = source.Count;
        TagOptions = new ObservableCollection<string>(new[] { "全部" }
            .Concat(source.SelectMany(i => i.Tags).Distinct().OrderBy(t => t)));
        NextPageCommand = new RelayCommand(_ => GoPage(+1), _ => CurrentPage < TotalPages);
        PrevPageCommand = new RelayCommand(_ => GoPage(-1), _ => CurrentPage > 1);
        ResetFiltersCommand = new RelayCommand(_ =>
        {
            SearchText = string.Empty;
            TagFilter = null;
            AuthorFilter = string.Empty;
            SortKey = BrowseSortKey.Subscribers;
            SortDescending = true;
            PageSize = 100;
        });
        RetryCommand = new RelayCommand(async () => await RetryAsync(),
            () => !IsLoading && _lastSource is not null && _sectionGameId is not null);

        // D5.20b
        _openDetail = openDetail;
        _downloadTaskFactory = downloadTaskFactory;
        _queue = queue;
        _downloads = downloads;
        _provider = provider;
        _scheduler = scheduler;
        _navigateToDownloads = navigateToDownloads;
        OpenItemDetailCommand = new RelayCommand(
            param => OpenDetail((WorkshopBrowseItem)param!),
            _ => _openDetail is not null);
        DownloadItemCommand = new RelayCommand(
            async param => await DownloadItemAsync(param as WorkshopBrowseItem),
            param => CanDownloadItem(param as WorkshopBrowseItem));

        // D9.1(t67):当前游戏快切+样本标注
        _defaultGame = defaultGame;
        IsSampleData = isSampleData;
        // 注：0 参 execute 绑 (Action, Func<bool>) 重载→canExecute 亦 0 参（_ => 会 CS1593)
        SwitchGameCommand = new RelayCommand(
            () => switchGame?.Invoke(),
            () => switchGame is not null);
        if (_defaultGame is not null)
        {
            RefreshCurrentGameText();
            _defaultGame.PropertyChanged += OnDefaultGameChanged;
        }

        Rebuild();
    }

    private void OnDefaultGameChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DefaultGameService.Current))
            RefreshCurrentGameText();
    }

    private void RefreshCurrentGameText()
    {
        CurrentGameText = _sectionGameId is { } id
            ? $"当前游戏：{(!string.IsNullOrWhiteSpace(_sectionGameName) ? _sectionGameName : GameAliasTable.KnownGames.FirstOrDefault(g => g.Id == id)?.Name ?? $"AppId {id.Value}")}"
            : _defaultGame?.Current is { } g
            ? $"当前游戏：{g.Title}"
            : "当前游戏：未绑定";
    }

    /// <summary>D5.20b:条目→详情（传真实 id;MainShellVM.NavigateToModDetail(id))。</summary>
    private void OpenDetail(WorkshopBrowseItem item)
        => _openDetail?.Invoke(item);

    /// <summary>
    /// D5.20b:条目下载入队（同详情页 DownloadAsync 模式：入队+行注册+跳下载页）。
    /// **1.x 学费：真实队列契约不变；条目来源样本 AppId=4000（演示默认游戏）。
    /// </summary>
    private bool CanDownloadItem(WorkshopBrowseItem? item)
        => !IsSampleData && _downloadTaskFactory is not null && _queue is not null
           && item is { Id: > 0, AppId: not null }
           && _source.Any(candidate => candidate.Id == item.Id && candidate.AppId == item.AppId);

    public async Task DownloadItemAsync(WorkshopBrowseItem? item)
    {
        if (!CanDownloadItem(item))
        {
            ErrorMessage = "无法下载：请选择已加载且包含物品 ID、所属游戏 AppId 的真实工坊条目。";
            return;
        }
        try
        {
            var task = _downloadTaskFactory!(item!);
            if (task.Item.Id.Value != (ulong)item!.Id || task.AppId != item.AppId || task.Item.AppId != item.AppId)
                throw new InvalidOperationException("下载任务与所选工坊物品或所属游戏不一致。");
            await _queue!.EnqueueAsync(task);
            if (_downloads is not null && _provider is not null && _scheduler is not null)
                _downloads.RegisterRow(new DownloadTaskRowViewModel(task, _provider, _scheduler));
            ErrorMessage = null;
            _navigateToDownloads?.Invoke();
        }
        catch (OperationCanceledException)
        {
            ErrorMessage = "加入下载队列已取消。";
        }
        catch (Exception ex)
        {
            ErrorMessage = $"无法加入下载队列：{ex.GetType().Name}（{ex.Message}）";
        }
    }

    private void GoPage(int delta)
    {
        var page = Math.Clamp(CurrentPage + delta, 1, Math.Max(1, TotalPages));
        if (page != CurrentPage)
        {
            CurrentPage = page;
            Rebuild();
        }
    }

    /// <summary>筛选→排序→分页→重建集合（UI 线程同步；无异步=即时反馈 A9)。</summary>
    public void Rebuild()
    {
        var q = _source.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(SearchText))
            q = q.Where(i => i.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(TagFilter))
            q = q.Where(i => i.Tags.Contains(TagFilter, StringComparer.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(AuthorFilter))
            q = q.Where(i => i.Author.Contains(AuthorFilter, StringComparison.OrdinalIgnoreCase));

        q = SortKey switch
        {
            BrowseSortKey.Title => SortDescending
                ? q.OrderByDescending(i => i.Title, StringComparer.OrdinalIgnoreCase)
                : q.OrderBy(i => i.Title, StringComparer.OrdinalIgnoreCase),
            BrowseSortKey.Subscribers => SortDescending
                ? q.OrderByDescending(i => i.Subscribers)
                : q.OrderBy(i => i.Subscribers),
            _ => SortDescending ? q.OrderByDescending(i => i.UpdatedAt) : q.OrderBy(i => i.UpdatedAt),
        };

        var filtered = q.ToList();
        FilteredCount = filtered.Count;
        TotalPages = PageSize > 0
            ? Math.Max(1, (int)Math.Ceiling(filtered.Count / (double)PageSize))
            : 1;
        if (CurrentPage > TotalPages) CurrentPage = TotalPages;

        var page = PageSize > 0
            ? filtered.Skip((CurrentPage - 1) * PageSize).Take(PageSize)
            : filtered;

        PageItems.Clear();
        foreach (var item in page) PageItems.Add(item);
        RaisePropertyChanged(nameof(ItemCountText));
        RaisePropertyChanged(nameof(PageLabelText));
        RaisePropertyChanged(nameof(SelectedTag));
    }

    /// <summary>筛选谓词等价检查（测试用：确认不重建则不变）。</summary>
    public bool Matches(WorkshopBrowseItem item)
    {
        if (!string.IsNullOrWhiteSpace(SearchText)
            && !item.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.IsNullOrWhiteSpace(TagFilter)
            && !item.Tags.Contains(TagFilter, StringComparer.OrdinalIgnoreCase)) return false;
        if (!string.IsNullOrWhiteSpace(AuthorFilter)
            && !item.Author.Contains(AuthorFilter, StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }
}
