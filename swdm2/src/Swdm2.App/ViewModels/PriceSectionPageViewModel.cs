using System.Globalization;
using Swdm2.App.Ui.Pages;
using Swdm2.Core.Domain;
using Swdm2.Steam.Prices;

namespace Swdm2.App.ViewModels;

/// <summary>Game-scoped prices. AI references never fill the verified price fields.</summary>
public sealed class PriceSectionPageViewModel : ViewModelBase, IInFlightCancellation
{
    private IPriceChannelRouter _router;
    private readonly string? _title;
    private readonly TimeSpan _requestTimeout;
    private readonly Func<DateTimeOffset> _utcNow;
    private CancellationTokenSource? _request;
    private long _generation;
    private bool _isLoading;
    private string _status = "尚未加载价格";
    private PriceBundle? _bundle;

    public PriceSectionPageViewModel(AppId gameId, IPriceChannelRouter router, string? title = null, TimeSpan? requestTimeout = null,
        Func<DateTimeOffset>? utcNow = null)
    {
        ArgumentNullException.ThrowIfNull(gameId);
        ArgumentNullException.ThrowIfNull(router);
        GameId = gameId;
        _router = router;
        _title = title;
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        _requestTimeout = requestTimeout ?? TimeSpan.FromSeconds(45);
        if (_requestTimeout <= TimeSpan.Zero || _requestTimeout.TotalMilliseconds > uint.MaxValue - 1)
            throw new ArgumentOutOfRangeException(nameof(requestTimeout));
    }

    public AppId GameId { get; }
    public string Heading => $"{_title ?? GameId.ToString()} · 价格";
    public bool IsLoading { get => _isLoading; private set => SetProperty(ref _isLoading, value); }
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    // Reject unexpected LLM/unknown main snapshots as verified evidence.
    private PriceSnapshot? Verified => _bundle?.Snapshot is { Source: PriceSource.Itad, IsAuthoritative: true } snapshot ? snapshot : null;
    private LlmPriceCandidate? Candidate => _bundle?.LlmSupplement;
    private PriceSnapshot? AiSnapshot => Candidate?.Snapshot ?? (_bundle?.Snapshot.Source == PriceSource.LLM ? _bundle.Snapshot : null);
    public void SetRouter(IPriceChannelRouter router) { ArgumentNullException.ThrowIfNull(router); _router = router; }
    public string CurrentPrice => Format(Verified?.Current);
    public string RegularPrice => Format(Verified is not null ? _bundle?.ItadContext?.RegularPrice : null);
    public bool HasRegularPrice => Verified is not null && _bundle?.ItadContext?.RegularPrice is not null;
    // Official API obj.deal-flag: H=Historical Low, N=New Historical Low, S=Store low.
    public string DealBadge => (Verified is not null ? _bundle?.ItadContext?.DealFlag : null) switch
    {
        "H" => "H · 历史最低价",
        "N" => "N · 新历史最低价",
        "S" => "S · 该商店最低价",
        null or "" => "API 未提供标记",
        _ => "API 返回未知标记"
    };
    public static Uri AttributionUrl { get; } = new("https://isthereanydeal.com/");
    public string HistoricalLow => Format(Verified?.HistoricalLow);
    public string Change => Verified?.Change switch
    {
        PriceChange.Increased => "↑ 较上次上涨",
        PriceChange.Decreased => "↓ 较上次下跌",
        PriceChange.Steady => "较上次持平",
        _ => "涨跌未知（尚无可比较的快照）"
    };
    public string Discount => Verified is not null && _bundle?.ItadContext?.CutPercent is { } cut && cut is >= 0 and <= 100 ? $"优惠 {cut}%（ITAD 原始记录）" : "折扣未知";
    public bool CandidateIsLow => Candidate?.Confidence is null or LlmConfidence.Low or LlmConfidence.None;
    public double CandidateOpacity => AiSnapshot is not null && _utcNow() - AiSnapshot.FetchedAt > TimeSpan.FromHours(24) ? 0.55 : 1;
    public string CandidateFreshness => CandidateOpacity < 1 ? "AI 参考已超过 24 小时，请刷新并自行核验" : "AI 信息可能不准确，打开来源核验后再决定";
    public string Source => Verified is null ? "尚无经核验的 ITAD 报价" : "IsThereAnyDeal · 实证报价";
    public string UpdatedAt => Verified is null ? "更新时间未知"
        : _bundle?.ItadContext?.CurrentAsOf is { } asOf ? $"报价记录于 {Utc(asOf)}"
        : $"抓取于 {Utc(Verified.FetchedAt)}；报价时点未知";
    public bool IsStale => Verified is not null && _utcNow() - Verified.FetchedAt > TimeSpan.FromHours(24);
    public double QuoteOpacity => IsStale ? 0.55 : 1;
    public string Freshness => IsStale ? "报价已超过 24 小时，请刷新并以商店页面为准" : "请以商店页面为准";
    public string Shop => _bundle?.ItadContext?.ShopName ?? "商店未知";
    public string Currency => Verified is null ? "实际币种未知" : $"实际币种：{string.Join(" / ", new[] { Verified.Current?.Currency, Verified.HistoricalLow?.Currency }.Where(x => x is not null).Distinct())}"
        + (_bundle?.ItadContext is { } c
            ? $" · 请求区服：{c.RequestedCountry} · 实际区服：{c.EffectiveCountry} · 偏好币种：{c.PreferredCurrency}"
                + (c.CurrencyFallback ? " · 已回退区服" : "")
                + (new[] { Verified?.Current?.Currency, Verified?.HistoricalLow?.Currency }.Any(currency => currency is not null && currency != c.PreferredCurrency)
                    ? " · 与偏好币种不同，未换算" : "")
            : "");
    public Uri? StoreUrl => SafeUri(_bundle?.ItadContext?.Url?.OriginalString);
    public bool HasStoreUrl => StoreUrl is not null;
    public bool HasCandidate => AiSnapshot is not null;
    public string CandidateTitle => $"AI 检索·待核验 · {AiSnapshot?.ModelName ?? "模型未注明"}";
    public string CandidatePrices => AiSnapshot is null ? "暂无 AI 补充参考" : $"参考现价约 {Format(AiSnapshot.Current)}；参考历史价格约 {Format(AiSnapshot.HistoricalLow)}。请以商店页面为准。";
    public string CandidateMetadata => AiSnapshot is null ? "" : $"检索于 {Utc(AiSnapshot.FetchedAt)}（非价格生效时间） · 模型自陈置信度：{Candidate?.Confidence.ToString() ?? "未提供"} · 知识截止：{Candidate?.KnowledgeCutoff ?? "未知"}";
    public IReadOnlyList<PriceSourceLink> CandidateLinks => Candidate?.Sources
        .Select(SafeUri).Where(uri => uri is not null).Select(uri => new PriceSourceLink(uri!.AbsoluteUri, uri!)).ToArray() ?? Array.Empty<PriceSourceLink>();

    public async Task RefreshAsync(CancellationToken ct = default)
    {
        CancelInFlight();
        var generation = ++_generation;
        using var deadline = new CancellationTokenSource(_requestTimeout);
        using var request = CancellationTokenSource.CreateLinkedTokenSource(ct, deadline.Token);
        _request = request;
        IsLoading = true;
        Status = "正在加载价格…";
        try
        {
            request.Token.ThrowIfCancellationRequested();
            // The body reader or a channel may ignore cancellation. Bound our wait as well as
            // passing the token down, so leaving the page or timing out always ends this task.
            var router = _router;
            var query = router is IPriceFailureDetailsRouter detailed
                ? await detailed.GetSnapshotWithDetailsAsync(GameId, _title, request.Token).WaitAsync(request.Token)
                : new PriceQueryResult(await router.GetSnapshotAsync(GameId, _title, request.Token).WaitAsync(request.Token), null);
            var result = query.Result;
            if (generation != _generation) return;
            request.Token.ThrowIfCancellationRequested();
            if (result.IsOk && result.Value is { } bundle)
            {
                _bundle = bundle;
                NotifyQuote();
                Status = Verified?.Current is null && Verified?.HistoricalLow is null
                    ? "暂无可核验价格；可查看独立 AI 参考或刷新重试" : "价格已更新";
            }
            else Status = query.Failure is { } failure ? FailureText(failure) : ErrorText(result.Error);
        }
        catch (OperationCanceledException)
        {
            if (generation == _generation)
                Status = deadline.IsCancellationRequested && !ct.IsCancellationRequested
                    ? "价格请求超时，请检查网络后刷新重试"
                    : "价格加载已取消";
        }
        catch (Exception) { if (generation == _generation) Status = "价格加载失败，请检查网络或配置后刷新重试"; }
        finally
        {
            if (ReferenceEquals(_request, request)) _request = null;
            if (generation == _generation) IsLoading = false;
        }
    }

    public void CancelInFlight()
    {
        ++_generation;
        _request?.Cancel();
        _request = null;
        if (IsLoading) Status = "价格加载已取消";
        IsLoading = false;
    }

    private void NotifyQuote()
    {
        foreach (var property in new[] { nameof(RegularPrice), nameof(HasRegularPrice), nameof(DealBadge), nameof(Discount), nameof(CandidateIsLow), nameof(CandidateOpacity), nameof(CandidateFreshness), nameof(CurrentPrice), nameof(HistoricalLow), nameof(Change), nameof(Source), nameof(UpdatedAt), nameof(IsStale), nameof(QuoteOpacity), nameof(Freshness), nameof(Shop), nameof(Currency), nameof(StoreUrl), nameof(HasStoreUrl), nameof(HasCandidate), nameof(CandidateTitle), nameof(CandidatePrices), nameof(CandidateMetadata), nameof(CandidateLinks) }) RaisePropertyChanged(property);
    }

    internal void RefreshFreshness()
    {
        // Display-only notification: never request a channel or change snapshot facts.
        foreach (var property in new[] { nameof(IsStale), nameof(QuoteOpacity), nameof(Freshness),
                     nameof(CandidateOpacity), nameof(CandidateFreshness) }) RaisePropertyChanged(property);
    }
    private static string FailureText(PriceFailureDetails failure)
    {
        // Legacy ITAD maps HTTP 403 to KeyNotConfigured. A request was sent, so do
        // not claim that the configured key is missing or definitely invalid.
        var itad = failure.ItadWasRequested && failure.ItadError == PriceError.KeyNotConfigured
            ? "请求未获授权，请在设置检查密钥及 API 权限（尚不能确定原因）"
            : ChannelReason(failure.ItadError);
        return $"暂无新报价。ITAD：{itad}；AI：{ChannelReason(failure.AiError)}";
    }
    private static string ChannelReason(PriceError error) => error switch
    {
        PriceError.KeyNotConfigured => "密钥未配置，请前往设置填写",
        PriceError.LlmNotConfigured => "渠道未配置，请前往设置填写",
        PriceError.InvalidConfiguration => "配置无效，请前往设置检查地址、模型及授权配置",
        PriceError.NotFound => "未找到该游戏的报价",
        PriceError.Network => "网络或服务异常，请稍后刷新重试",
        PriceError.Timeout => "请求超时，请检查网络后刷新",
        PriceError.RateLimited => "暂时限流，请稍后刷新",
        PriceError.Deserialization => "响应格式异常，请稍后刷新",
        PriceError.LlmRefused => "未返回可用参考，请稍后重试或检查模型",
        PriceError.LlmOutlierDiscarded => "参考价格偏离基准，已丢弃，请自行核验",
        PriceError.Cancelled => "请求已取消",
        _ => "请求失败，请检查渠道配置后刷新"
    };
    private static string ErrorText(PriceError? error) => error switch
    {
        PriceError.KeyNotConfigured => "ITAD 密钥未配置或请求未获授权，请前往设置检查密钥后刷新",
        PriceError.LlmNotConfigured => "AI 价格渠道未配置，请前往设置填写渠道后刷新",
        PriceError.NotFound => "未找到该游戏的价格，请稍后刷新重试",
        PriceError.Cancelled => "价格加载已取消",
        PriceError.RateLimited => "价格渠道暂时限流，请稍后刷新",
        PriceError.InvalidConfiguration => "价格配置无效，请前往设置检查后刷新",
        _ => "价格请求失败，请检查网络和渠道配置后刷新重试"
    };
    private static string Format(Money? money) => money?.ToString() ?? "未知";
    private static string Utc(DateTimeOffset time) => time.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);
    private static Uri? SafeUri(string? value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? uri : null;
}

public sealed record PriceSourceLink(string Label, Uri Url);
