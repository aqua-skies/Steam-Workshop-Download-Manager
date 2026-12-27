using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;
using System.Windows.Threading;
using Swdm2.App.Boot;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Steam.Prices;

namespace Swdm2.App.Ui.Pages;

public partial class PriceSectionPage : PageBase
{
    private readonly IPriceChannelRouter? _injectedRouter;
    private readonly string? _title;
    private CancellationTokenSource? _initialization;
    private long _generation;
    private DispatcherTimer? _freshnessTimer;
    internal bool IsFreshnessRefreshActive => _freshnessTimer?.IsEnabled == true;
    public AppId GameId { get; }
    public const string SectionName = "价格";
    public PriceSectionPageViewModel? ViewModel => DataContext as PriceSectionPageViewModel;

    public PriceSectionPage(AppId gameId) : this(gameId, null, null) { }
    public PriceSectionPage(AppId gameId, IPriceChannelRouter? router, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(gameId);
        GameId = gameId;
        _injectedRouter = router;
        _title = title;
        InitializeComponent();
        SectionTitleText.Text = $"{title ?? gameId.ToString()} · 价格";
        StatusText.Text = "准备价格渠道…";
        if (router is not null)
        {
            RestoreBindings();
            DataContext = new PriceSectionPageViewModel(gameId, router, title);
        }
        Loaded += OnLoaded;
        Unloaded += (_, _) =>
        {
            SetFreshnessRefreshActive(false);
            CancelInFlight();
        };
        IsVisibleChanged += (_, _) => SetFreshnessRefreshActive(IsLoaded && IsVisible);
    }
    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        SetFreshnessRefreshActive(IsVisible);
        await LoadAsync();
    }
    internal void SetFreshnessRefreshActive(bool active)
    {
        if (!active)
        {
            if (_freshnessTimer is { } timer)
            {
                timer.Stop();
                timer.Tick -= FreshnessTick;
                _freshnessTimer = null;
            }
            return;
        }
        if (_freshnessTimer is not null) return;
        _freshnessTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
            { Interval = TimeSpan.FromMinutes(1) };
        _freshnessTimer.Tick += FreshnessTick;
        _freshnessTimer.Start();
        RefreshVisibleFreshness();
    }
    private void FreshnessTick(object? sender, EventArgs e) => RefreshVisibleFreshness();
    internal void RefreshVisibleFreshness()
    {
        if (IsFreshnessRefreshActive) ViewModel?.RefreshFreshness();
    }
    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadAsync(forceRefresh: true);
    private async Task LoadAsync(bool forceRefresh = false)
    {
        // A second load replaces initialization as well as the router request.
        _initialization?.Cancel();
        ViewModel?.CancelInFlight();
        RestoreBindings();
        var generation = ++_generation;
        using var initialization = new CancellationTokenSource();
        _initialization = initialization;
        try
        {
            if (ViewModel is null) StatusText.Text = "正在初始化价格渠道…";
            if (_injectedRouter is null)
            {
                var config = await PriceServices.LoadSettingsAsync(initialization.Token);
                if (generation != _generation || initialization.IsCancellationRequested) return;
                var aiConfigured = config.LlmKeyConfigured && !string.IsNullOrWhiteSpace(config.Settings.BaseUrl) && !string.IsNullOrWhiteSpace(config.Settings.ModelId);
                ConfigurationText.Text = $"ITAD：{(config.ItadConfigured ? "已配置" : "未配置")} · AI：{(aiConfigured ? "已配置，结果仍须核验" : "未配置")}"
                    + (!config.ItadConfigured || !aiConfigured ? "。可前往价格设置填写渠道配置。" : "");
            }
            else ConfigurationText.Text = "使用注入的价格渠道；价格来源和可信度分别标注";
            var router = _injectedRouter ?? await PriceServices.CreateRouterAsync(initialization.Token, forceRefresh);
            if (generation != _generation || initialization.IsCancellationRequested) return;
            if (ViewModel is null)
            {
                RestoreBindings();
                DataContext = new PriceSectionPageViewModel(GameId, router, _title);
            }
            else ViewModel.SetRouter(router);
            await ViewModel!.RefreshAsync(initialization.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception) { if (generation == _generation) StatusText.Text = "价格渠道初始化失败，请前往设置检查后刷新重试"; }
        finally { if (generation == _generation) _initialization = null; }
    }
    private void RestoreBindings()
    {
        StatusText.SetBinding(System.Windows.Controls.TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(PriceSectionPageViewModel.Status)));
        SectionTitleText.SetBinding(System.Windows.Controls.TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(PriceSectionPageViewModel.Heading)));
    }
    public override void CancelInFlight()
    {
        ++_generation;
        _initialization?.Cancel();
        _initialization = null;
        if (ViewModel is null) StatusText.Text = "价格加载已取消";
        base.CancelInFlight();
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) => CancelInFlight();
    private void Settings_Click(object sender, RoutedEventArgs e) => AppHost.Navigation.Navigate<Settings.SettingsPage>(
        () => new Settings.SettingsPage { DataContext = AppHost.Shell.Settings });
    private void Attribution_Click(object sender, RoutedEventArgs e) => OpenLink(PriceSectionPageViewModel.AttributionUrl);
    private void Store_Click(object sender, RoutedEventArgs e) { if (ViewModel?.StoreUrl is { } uri) OpenLink(uri); }
    private void Source_RequestNavigate(object sender, RequestNavigateEventArgs e) { OpenLink(e.Uri); e.Handled = true; }
    internal static void OpenLink(Uri uri)
    {
        if (!uri.IsAbsoluteUri || uri.Scheme is not ("https" or "http")) return;
        try { Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); }
        catch (Exception) { MessageBox.Show("无法打开链接，请检查系统默认浏览器。", "打开价格来源"); }
    }
}
