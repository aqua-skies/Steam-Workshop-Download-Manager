using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Input;
using System.Windows;
using Swdm2.App.Ui.Pages;
using Swdm2.App.News;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.News;

namespace Swdm2.App.ViewModels;

public sealed class NewsSectionPageViewModel : ViewModelBase, IInFlightCancellation
{
    private readonly INewsSource _source;
    private readonly Action<Uri> _open;
    private readonly NewsFavoritesService _favorites;
    private readonly string _gameName;
    private NewsCardViewModel? _selectedArticle;
    private bool _showFavorites;
    private CancellationTokenSource? _request;
    private bool _loaded;
    private bool _needsNetworkRefresh;
    private const int PageSize = 20;
    private uint? _endDate;
    private bool _retryMore;
    private string? _contentHash;
    private DateTimeOffset? _cacheFetchedAt;
    private IReadOnlyList<NewsCardViewModel> _items = Array.Empty<NewsCardViewModel>();
    private bool _isLoading;
    private string? _errorMessage;
    private readonly Func<PublishedFileId, CancellationToken, Task<Result<WorkshopItem, SteamError>>>? _loadRelatedMod;
    private readonly Func<WorkshopItem, Task>? _enqueueRelatedMod;
    private readonly Action? _onRelatedModEnqueued;
    private CancellationTokenSource? _relatedRequest;
    private NewsRelatedModViewModel? _activeRelatedMod;

    public AppId GameId { get; }
    public IReadOnlyList<NewsCardViewModel> Items
    {
        get => _items;
        private set { if (SetProperty(ref _items, value)) { RaisePropertyChanged(nameof(IsEmpty)); RefreshGroups(); } }
    }
    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (!SetProperty(ref _isLoading, value)) return;
            RaisePropertyChanged(nameof(IsEmpty));
            CommandManager.InvalidateRequerySuggested();
        }
    }
    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (!SetProperty(ref _errorMessage, value)) return;
            RaisePropertyChanged(nameof(HasError));
            RaisePropertyChanged(nameof(IsEmpty));
        }
    }
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    public bool IsEmpty => (_loaded || ShowFavorites) && !IsLoading && !HasError && Groups.Count == 0;
    public bool CanLoadMore { get; private set; }
    public ICommand RefreshCommand { get; }
    public ICommand RetryCommand { get; }
    public ICommand LoadMoreCommand { get; }
    public ICommand OpenOriginalCommand { get; }
    public ICommand OpenDetailCommand { get; }
    public ICommand CheckModUpdatesCommand { get; }
    private string? _updateHint;
    public string? UpdateHint { get => _updateHint; private set => SetProperty(ref _updateHint, value); }
    public ICommand BackToListCommand { get; }
    public ICommand ToggleFavoriteCommand { get; }
    public ICommand DownloadRelatedModCommand { get; }
    public NewsCardViewModel? SelectedArticle
    {
        get => _selectedArticle;
        private set
        {
            if (ReferenceEquals(_selectedArticle, value)) return;
            CancelRelatedMod();
            if (SetProperty(ref _selectedArticle, value)) RaisePropertyChanged(nameof(IsDetailOpen));
        }
    }
    public bool IsDetailOpen => SelectedArticle is not null;
    public bool ShowFavorites
    {
        get => _showFavorites;
        set { if (SetProperty(ref _showFavorites, value)) RefreshGroups(); }
    }
    public IReadOnlyList<NewsDateGroup> Groups { get; private set; } = Array.Empty<NewsDateGroup>();

    public NewsSectionPageViewModel(AppId gameId, INewsSource source, Action<Uri>? openOriginal = null,
        NewsFavoritesService? favorites = null, string? gameName = null, Func<AppId, Task>? checkModUpdates = null,
        Func<PublishedFileId, CancellationToken, Task<Result<WorkshopItem, SteamError>>>? loadRelatedMod = null,
        Func<WorkshopItem, Task>? enqueueRelatedMod = null, Action? onRelatedModEnqueued = null)
    {
        ArgumentNullException.ThrowIfNull(gameId);
        ArgumentNullException.ThrowIfNull(source);
        GameId = gameId;
        _source = source;
        _loadRelatedMod = loadRelatedMod;
        _enqueueRelatedMod = enqueueRelatedMod;
        _onRelatedModEnqueued = onRelatedModEnqueued;
        _favorites = favorites ?? new NewsFavoritesService();
        WeakEventManager<NewsFavoritesService, EventArgs>.AddHandler(_favorites,
            nameof(NewsFavoritesService.Changed), FavoritesChanged);
        _gameName = gameName ?? GameAliasTable.KnownGames.FirstOrDefault(g => g.Id == gameId)?.Name ?? $"AppId {gameId.Value}";
        ErrorMessage = _favorites.ErrorMessage;
        _open = openOriginal ?? (uri => Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }));
        RefreshCommand = new RelayCommand(async () => await LoadAsync(forceRefresh: true));
        RetryCommand = new RelayCommand(async () =>
        {
            if (_retryMore) await LoadMoreAsync();
            else await LoadAsync(forceRefresh: true);
        }, () => !IsLoading);
        LoadMoreCommand = new RelayCommand(async () => await LoadMoreAsync(), () => !IsLoading && CanLoadMore);
        OpenOriginalCommand = new RelayCommand(parameter =>
        {
            if (parameter is not NewsCardViewModel { OriginalUri: { } uri }) return;
            try { _open(uri); }
            catch (Exception) { ErrorMessage = "无法打开原文，请检查默认浏览器设置后重试。"; }
        }, parameter => parameter is NewsCardViewModel { OriginalUri: not null });
        CheckModUpdatesCommand = new RelayCommand(async parameter =>
        {
            if (parameter is not NewsCardViewModel { IsPatchNotes: true } card || checkModUpdates is null) return;
            try { await checkModUpdates(card.Item.AppId); UpdateHint = "该游戏的 Mod 更新检查结果请到库查看。"; }
            catch (Exception) { UpdateHint = "Mod 更新检查失败，请到库重试。"; }
        }, parameter => checkModUpdates is not null && parameter is NewsCardViewModel { IsPatchNotes: true });
        OpenDetailCommand = new RelayCommand(parameter =>
        {
            SelectedArticle = parameter as NewsCardViewModel;
            if (SelectedArticle is { } card)
            {
                if (!_favorites.MarkRead(card.Item)) ErrorMessage = _favorites.ErrorMessage;
                card.IsRead = _favorites.IsRead(card.Item.AppId, card.Item.Id);
            }
        },
            parameter => parameter is NewsCardViewModel);
        BackToListCommand = new RelayCommand(() => SelectedArticle = null, () => IsDetailOpen);
        DownloadRelatedModCommand = new RelayCommand(async parameter =>
        {
            if (parameter is NewsRelatedModViewModel row) await DownloadRelatedModAsync(row);
        }, parameter => parameter is NewsRelatedModViewModel row && CanDownloadRelatedMod(row));
        ToggleFavoriteCommand = new RelayCommand(parameter =>
        {
            if (parameter is not NewsCardViewModel card) return;
            if (!_favorites.Toggle(card.Item, card.GameName)) { ErrorMessage = _favorites.ErrorMessage; return; }
            foreach (var row in Items.Append(card)) row.IsFavorite = _favorites.Contains(row.Item.AppId, row.Item.Id);
            RefreshGroups();
        }, parameter => parameter is NewsCardViewModel);
        RefreshGroups();
    }

    public Task EnsureLoadedAsync() => _loaded && !_needsNetworkRefresh && !HasError ? Task.CompletedTask : LoadAsync();

    public async Task LoadAsync(CancellationToken cancellationToken = default, bool forceRefresh = false)
    {
        if (IsLoading && !forceRefresh) return;
        if (forceRefresh) CancelInFlight();
        _endDate = null;
        _retryMore = false;
        SetCanLoadMore(false);
        CancelRelatedMod();
        var request = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _request = request;
        var token = request.Token;
        IsLoading = true;
        ErrorMessage = null;
        try
        {
            // Capture the caller's WPF context before changing bound properties.
            var query = new NewsQuery { AppId = GameId, Count = PageSize };
            var firstLoad = !_loaded || _needsNetworkRefresh;
            if (firstLoad && _source is IOfflineNewsSource offline)
            {
                var cached = await offline.ReadCachedAsync(query, token);
                if (token.IsCancellationRequested || !ReferenceEquals(_request, request)) return;
                if (cached is not null)
                {
                    _cacheFetchedAt = cached.FetchedAt;
                    _needsNetworkRefresh = true;
                    ApplyItems(cached.Items);
                    UpdateHint = $"显示{(cached.IsStale ? "已过期的" : string.Empty)}离线缓存（{cached.FetchedAt.LocalDateTime:yyyy-MM-dd HH:mm} 抓取），正在刷新。";
                }
                else if (offline.CacheError is { } warning) UpdateHint = warning;
            }
            var refreshFirstCache = firstLoad && _source is IOfflineNewsSource;
            var result = await ((forceRefresh || refreshFirstCache) && _source is IRefreshableNewsSource refreshable
                ? refreshable.RefreshAsync(query, token) : _source.FetchAsync(query, token)).WaitAsync(token);
            if (token.IsCancellationRequested || !ReferenceEquals(_request, request)) return;
            if (!result.IsOk)
            {
                ErrorMessage = Describe(result.Error ?? NewsError.Network);
                if (_loaded) UpdateHint = _cacheFetchedAt is { } fetched
                    ? $"刷新失败，继续显示离线缓存（{fetched.LocalDateTime:yyyy-MM-dd HH:mm} 抓取），尚未获得最新新闻。"
                    : "刷新失败，保留先前加载的新闻，尚未获得最新新闻。";
                return;
            }
            var previousHash = _contentHash;
            ApplyItems(result.Value ?? Array.Empty<NewsItem>());
            UpdatePagination(result.Value ?? Array.Empty<NewsItem>(), PageSize);
            _needsNetworkRefresh = false;
            if (_source is IOfflineNewsSource cachedSource && (forceRefresh || refreshFirstCache))
            {
                var current = await cachedSource.ReadCachedAsync(query, token);
                if (token.IsCancellationRequested || !ReferenceEquals(_request, request)) return;
                _cacheFetchedAt = current?.FetchedAt;
                UpdateHint = cachedSource.CacheError ?? (previousHash is not null && previousHash != _contentHash
                    ? "新闻有更新，列表已刷新。" : "新闻已连接网络并完成刷新。");
            }
            if (_favorites.ErrorMessage is not null) ErrorMessage = _favorites.ErrorMessage;
        }
        catch (OperationCanceledException)
        {
            if (!token.IsCancellationRequested && ReferenceEquals(_request, request))
                ErrorMessage = "新闻请求已取消，请重试。";
        }
        catch (Exception)
        {
            if (!token.IsCancellationRequested && ReferenceEquals(_request, request))
                ErrorMessage = "新闻加载失败，请稍后重试。";
        }
        finally
        {
            if (ReferenceEquals(_request, request))
            {
                _request = null;
                IsLoading = false;
                RaisePropertyChanged(nameof(IsEmpty));
            }
            request.Dispose();
        }
    }

    private void ApplyItems(IReadOnlyList<NewsItem> items, bool append = false)
    {
            var existing = append ? Items.ToDictionary(card => card.Item.Id.Value) : null;
            var cards = items
                .Where(item => item.AppId == GameId)
                .GroupBy(item => item.Id.Value).Select(group => group.First())
                .OrderByDescending(item => item.PublishedUtc)
                .Select(item => existing is not null && existing.TryGetValue(item.Id.Value, out var old) ? old : new NewsCardViewModel(item, _gameName)
                { IsFavorite = _favorites.Contains(item.AppId, item.Id), IsRead = _favorites.IsRead(item.AppId, item.Id) }).ToArray();
            var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(cards.Select(c => c.Item))));
            if (!string.Equals(_contentHash, hash, StringComparison.Ordinal))
            {
                if (_loaded) UpdateHint = "新闻有更新，列表已刷新。";
                Items = cards;
                _contentHash = hash;
            }
            _loaded = true;
    }

    private void SetCanLoadMore(bool value)
    {
        CanLoadMore = value;
        RaisePropertyChanged(nameof(CanLoadMore));
        CommandManager.InvalidateRequerySuggested();
    }

    private void UpdatePagination(IReadOnlyList<NewsItem> page, int requestedCount)
    {
        var valid = page.Where(item => item.AppId == GameId).ToArray();
        if (valid.Length == 0) { SetCanLoadMore(false); return; }
        if (valid.Any(item => item.Source == NewsSource.StoreRss))
        {
            SetCanLoadMore(false);
            UpdateHint = "当前显示 RSS 最新新闻；该来源不支持历史续页。";
            return;
        }
        if (valid.Any(item => item.PublishedUtc is null))
        {
            SetCanLoadMore(false);
            UpdateHint = "部分新闻缺少发布时间，无法可靠继续加载更早新闻。";
            return;
        }
        var oldest = valid.Min(item => new DateTimeOffset(DateTime.SpecifyKind(item.PublishedUtc!.Value, DateTimeKind.Utc)).ToUnixTimeSeconds());
        if (oldest < 0 || oldest >= uint.MaxValue) { SetCanLoadMore(false); return; }
        // Overlap the oldest second instead of subtracting one: all same-second gids
        // remain eligible. Deduplication and one bounded widening handle overlap.
        _endDate = checked((uint)(oldest + 1));
        SetCanLoadMore(valid.Length >= requestedCount);
    }

    public async Task LoadMoreAsync(CancellationToken cancellationToken = default)
    {
        if (IsLoading || !CanLoadMore || _endDate is not { } cursor) return;
        using var request = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _request = request;
        var token = request.Token;
        IsLoading = true;
        ErrorMessage = null;
        _retryMore = false;
        try
        {
            var known = Items.Select(card => card.Item.Id.Value).ToHashSet();
            for (var attempt = 0; attempt < 2; attempt++)
            {
                var count = attempt == 0 ? PageSize : 50;
                var query = new NewsQuery { AppId = GameId, Count = count, EndDateUnixSeconds = cursor };
                var result = await _source.FetchAsync(query, token).WaitAsync(token);
                if (token.IsCancellationRequested || !ReferenceEquals(_request, request)) return;
                if (!result.IsOk)
                {
                    _retryMore = true;
                    ErrorMessage = "更早新闻加载失败：" + Describe(result.Error ?? NewsError.Network);
                    UpdateHint = "已保留当前列表。可重试续页；RSS 不支持历史续页。";
                    return;
                }
                var page = (result.Value ?? Array.Empty<NewsItem>()).Where(item => item.AppId == GameId).ToArray();
                if (page.Any(item => item.Source == NewsSource.StoreRss))
                {
                    SetCanLoadMore(false);
                    UpdateHint = "RSS 只提供最新新闻，未将它作为更早新闻追加。请刷新后重试主源。";
                    return;
                }
                var unseen = page.Where(item => !known.Contains(item.Id.Value)).ToArray();
                if (unseen.Length == 0 && page.Length >= count && attempt == 0) continue;
                if (unseen.Length > 0)
                {
                    ApplyItems(Items.Select(card => card.Item).Concat(unseen).ToArray(), append: true);
                    UpdatePagination(page, count);
                    if (page.All(item => item.PublishedUtc is not null))
                        UpdateHint = CanLoadMore ? $"已加载 {Items.Count} 条新闻。" : "已加载到该来源当前可提供的末尾。";
                    return;
                }
                SetCanLoadMore(false);
                UpdateHint = page.Length >= count
                    ? "同一秒的新闻达到接口单页边界，无法保证完整继续；已停止续页，可打开来源查看。"
                    : "已加载到该来源当前可提供的末尾。";
                return;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception)
        {
            if (!token.IsCancellationRequested && ReferenceEquals(_request, request))
            {
                _retryMore = true;
                ErrorMessage = "更早新闻加载失败，已保留当前列表，请重试。";
            }
        }
        finally
        {
            if (ReferenceEquals(_request, request)) { _request = null; IsLoading = false; }
        }
    }

    public void CancelInFlight()
    {
        CancelRelatedMod();
        if (_request is not { } request) return;
        _request = null;
        request.Cancel();
        IsLoading = false;
    }

    private bool CanDownloadRelatedMod(NewsRelatedModViewModel row) => _relatedRequest is null
        && _loadRelatedMod is not null && _enqueueRelatedMod is not null && !row.IsEnqueued && !row.IsBusy
        && SelectedArticle?.RelatedMods.Contains(row) == true;

    public async Task DownloadRelatedModAsync(NewsRelatedModViewModel row)
    {
        if (!CanDownloadRelatedMod(row) || SelectedArticle is not { } article) return;
        using var request = new CancellationTokenSource();
        var token = request.Token;
        _relatedRequest = request;
        _activeRelatedMod = row;
        row.IsBusy = true;
        row.Status = "正在验证物品与所属游戏…";
        var enqueueStarted = false;
        CommandManager.InvalidateRequerySuggested();
        bool IsCurrent() => !token.IsCancellationRequested && ReferenceEquals(_relatedRequest, request)
            && ReferenceEquals(SelectedArticle, article);
        try
        {
            var result = await _loadRelatedMod!(row.Id, token);
            if (!IsCurrent()) return;
            if (!result.IsOk || result.Value is not { } item)
            {
                row.Status = $"物品加载失败（{result.Error}），请点击重试。";
                return;
            }
            if (item.Id != row.Id || item.AppId != article.Item.AppId)
            {
                row.Status = "物品 ID 或所属游戏不匹配，未加入下载。可点击重试。";
                return;
            }
            if (item.IsCollection != false)
            {
                row.Status = item.IsCollection == true ? "关联链接为合集，无法作为单个 Mod 下载。"
                    : "来源未确认物品类型，未加入下载。可点击重试。";
                return;
            }
            row.Status = "正在加入下载队列…";
            if (!IsCurrent()) return;
            enqueueStarted = row.IsEnqueuing = true;
            await _enqueueRelatedMod!(item);
            // Enqueue has committed even if navigation cancelled while the queue was accepting it.
            row.IsEnqueued = true;
            row.Status = "已加入下载队列。";
            if (!IsCurrent()) return;
            _onRelatedModEnqueued?.Invoke();
        }
        catch (OperationCanceledException)
        {
            if (IsCurrent() || enqueueStarted) row.Status = "物品请求已取消，请点击重试。";
        }
        catch (Exception)
        {
            if (IsCurrent() || enqueueStarted) row.Status = row.IsEnqueued ? "已加入队列，请前往下载页查看。"
                : "无法加载物品或加入下载队列，请点击重试。";
        }
        finally
        {
            if (enqueueStarted)
            {
                row.IsEnqueuing = false;
                row.IsBusy = false;
                CommandManager.InvalidateRequerySuggested();
            }
            if (ReferenceEquals(_relatedRequest, request))
            {
                _relatedRequest = null;
                _activeRelatedMod = null;
                row.IsBusy = false;
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    private void CancelRelatedMod()
    {
        var request = _relatedRequest;
        _relatedRequest = null;
        if (_activeRelatedMod is { } row)
        {
            if (!row.IsEnqueuing)
            {
                row.IsBusy = false;
                if (!row.IsEnqueued) row.Status = "请求已取消，可点击重试。";
            }
        }
        _activeRelatedMod = null;
        request?.Cancel();
        CommandManager.InvalidateRequerySuggested();
    }

    private void RefreshGroups()
    {
        var rows = ShowFavorites
            ? _favorites.Items.Select(f => new NewsCardViewModel(f.Item, f.GameName) { IsFavorite = true, IsRead = _favorites.IsRead(f.Item.AppId, f.Item.Id) })
            : Items;
        Groups = rows.OrderByDescending(c => c.Item.PublishedUtc).GroupBy(c => c.DateGroup)
            .Select(g => new NewsDateGroup(g.Key, g.ToArray())).ToArray();
        RaisePropertyChanged(nameof(Groups));
        RaisePropertyChanged(nameof(IsEmpty));
    }

    private void FavoritesChanged(object? sender, EventArgs e)
    {
        foreach (var row in Items)
        {
            row.IsFavorite = _favorites.Contains(row.Item.AppId, row.Item.Id);
            row.IsRead = _favorites.IsRead(row.Item.AppId, row.Item.Id);
        }
        if (SelectedArticle is { } selected)
            selected.IsFavorite = _favorites.Contains(selected.Item.AppId, selected.Item.Id);
        RefreshGroups();
    }

    private static string Describe(NewsError error) => error switch
    {
        NewsError.BothSourcesFailed => "Steam 新闻主源与 RSS 备用源均加载失败，请检查网络后重试。",
        NewsError.Timeout => "新闻请求超时，请稍后重试。",
        NewsError.RateLimited or NewsError.CircuitOpen => "新闻请求暂时受限，请稍后重试。",
        NewsError.Blocked => "新闻服务暂不可访问，请检查网络或代理后重试。",
        NewsError.NotFound => "未找到该游戏的新闻源，请稍后重试。",
        NewsError.Deserialization => "新闻内容解析失败，请稍后重试。",
        NewsError.InvalidConfiguration => "新闻请求配置无效。",
        NewsError.Cancelled => "新闻请求已取消，请重试。",
        _ => "新闻连接失败，请检查网络或代理后重试。"
    };
}

public sealed record NewsDateGroup(string Date, IReadOnlyList<NewsCardViewModel> Cards);

public sealed class NewsRelatedModViewModel(PublishedFileId id) : ViewModelBase
{
    internal bool IsEnqueuing { get; set; }
    public PublishedFileId Id { get; } = id;
    public string Label => $"工坊物品 {Id.Value}";
    private bool _isBusy;
    public bool IsBusy { get => _isBusy; internal set { if (SetProperty(ref _isBusy, value)) RaisePropertyChanged(nameof(ActionText)); } }
    private bool _isEnqueued;
    public bool IsEnqueued { get => _isEnqueued; internal set { if (SetProperty(ref _isEnqueued, value)) RaisePropertyChanged(nameof(ActionText)); } }
    public string ActionText => IsBusy ? "处理中…" : IsEnqueued ? "已加入下载" : "下载 / 重试";
    private string _status = "来源中的关联链接，点击下载后验证所属游戏与物品类型。";
    public string Status { get => _status; internal set => SetProperty(ref _status, value); }
}

public sealed class NewsCardViewModel : ViewModelBase
{
    public NewsItem Item { get; }
    public IReadOnlyList<NewsRelatedModViewModel> RelatedMods { get; }
    public bool HasRelatedMods => RelatedMods.Count > 0;
    public string GameName { get; }
    public string Id { get; }
    public string Title { get; }
    public string Summary { get; }
    public string DetailText { get; }
    public string DetailNotice => string.IsNullOrWhiteSpace(Item.Body)
        ? "来源仅提供摘要，完整文章请打开原文。"
        : "以下为来源提供的正文；外部来源可能仅提供节选，完整内容以原文为准。";
    public string DateText { get; }
    public string SourceText { get; }
    public Uri? OriginalUri { get; }
    public Uri? CoverUri { get; }
    public bool HasCover => CoverUri is not null;
    public string DateGroup { get; }
    private bool _isFavorite;
    public bool IsFavorite
    {
        get => _isFavorite;
        set { if (SetProperty(ref _isFavorite, value)) RaisePropertyChanged(nameof(FavoriteText)); }
    }
    private bool _isRead;
    public bool IsRead { get => _isRead; set { if (SetProperty(ref _isRead, value)) RaisePropertyChanged(nameof(ReadText)); } }
    public string ReadText => IsRead ? "已读" : "未读";
    public bool IsPatchNotes => Item.Tags.Any(t => string.Equals(t, "patchnotes", StringComparison.OrdinalIgnoreCase));
    public string FavoriteText => IsFavorite ? "★ 已收藏" : "☆ 收藏";

    public NewsCardViewModel(NewsItem item, string? gameName = null, Func<AppId, Task>? checkModUpdates = null)
    {
        Item = item;
        RelatedMods = item.RelatedModIds.Select(id => new NewsRelatedModViewModel(id)).ToArray();
        GameName = gameName ?? $"AppId {item.AppId.Value}";
        Id = item.Id.ToString();
        Title = PlainText(item.Title);
        Summary = PlainText(item.Summary);
        DetailText = BodyPlainText(item.Body) is { Length: > 0 } body ? body : Summary;
        DateText = item.PublishedUtc is { } date ? date.ToLocalTime().ToString("yyyy-MM-dd HH:mm") : "日期未提供";
        DateGroup = item.PublishedUtc?.ToLocalTime().ToString("yyyy-MM-dd") ?? "日期未提供";
        var channel = item.Source == NewsSource.StoreRss ? "Steam 商店 RSS" : "Steam 新闻";
        SourceText = string.IsNullOrWhiteSpace(item.FeedLabel) ? channel : $"{PlainText(item.FeedLabel)} · {channel}";
        if (Uri.TryCreate(item.Url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            OriginalUri = uri;
        var image = Regex.Match(WebUtility.HtmlDecode(item.Summary ?? string.Empty),
            "<img\\b[^>]*?src\\s*=\\s*[\"'](?<url>[^\"']+)[\"']|\\[img\\](?<url>.*?)\\[/img\\]",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);
        if (image.Success && Uri.TryCreate(image.Groups["url"].Value, UriKind.Absolute, out var cover)
            && cover.Scheme is "http" or "https") CoverUri = cover;
    }

    public static string BodyPlainText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var text = WebUtility.HtmlDecode(value);
        text = Regex.Replace(text, @"<(script|style)\b[^>]*>.*?</\1\s*>", " ", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        text = Regex.Replace(text, @"<br\b[^>]*>|</?(?:p|div|h[1-6]|li)\b[^>]*>|\[/?(?:p|h[1-6]|list|olist)\]", "\n\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"<[^>]*>|\[/?[a-zA-Z][^\]]*\]", " ");
        text = Regex.Replace(text, @"[^\S\n]+", " ");
        return Regex.Replace(text, @"\n\s*\n(?:\s*\n)*", "\n\n").Trim();
    }

    public static string PlainText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        // Decode before stripping so encoded markup cannot leak through to the card.
        var text = WebUtility.HtmlDecode(value);
        text = Regex.Replace(text, @"<(script|style)\b[^>]*>.*?</\1\s*>", " ", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        text = Regex.Replace(text, @"<[^>]*>|\[/?[a-zA-Z][^\]]*\]", " ");
        return Regex.Replace(text, @"\s+", " ").Trim();
    }
}
