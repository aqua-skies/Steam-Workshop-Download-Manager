using System.Windows;
using Swdm2.App.Boot;
using Swdm2.App.News;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Steam.News;

namespace Swdm2.App.Ui.Pages;

public partial class NewsSectionPage : PageBase
{
    public AppId GameId { get; }
    public const string SectionName = "新闻";
    private readonly INewsSource? _injectedSource;
    private readonly NewsAutoRefresh _autoRefresh = new();

    public NewsSectionPage(AppId gameId) : this(gameId, null) { }

    public NewsSectionPage(AppId gameId, INewsSource? source)
    {
        ArgumentNullException.ThrowIfNull(gameId);
        GameId = gameId;
        _injectedSource = source;
        InitializeComponent();
        if (source is not null) DataContext = new NewsSectionPageViewModel(gameId, source);
        Loaded += NewsSectionPage_Loaded;
        Unloaded += (_, _) => CancelInFlight();
    }

    private async void NewsSectionPage_Loaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is not NewsSectionPageViewModel)
        {
            try { DataContext = AppHost.Shell.CreateNewsSectionViewModel(GameId, _injectedSource ?? AppHost.NewsSource); }
            catch (InvalidOperationException)
            {
                UnavailableText.Visibility = Visibility.Visible;
                return;
            }
        }
        UnavailableText.Visibility = Visibility.Collapsed;
        await ((NewsSectionPageViewModel)DataContext).EnsureLoadedAsync();
        if (IsLoaded) _autoRefresh.Start((NewsSectionPageViewModel)DataContext);
    }

    public override void CancelInFlight()
    {
        _autoRefresh.Stop();
        base.CancelInFlight();
    }
}
