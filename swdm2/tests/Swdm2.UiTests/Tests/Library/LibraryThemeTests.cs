using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Swdm2.App.Library;
using Swdm2.App.News;
using Swdm2.App.ViewModels;
using Swdm2.App.Views;
using Swdm2.Core.Domain;
using Swdm2.Core.Paths;
using Swdm2.Core.Results;
using Swdm2.Steam.Workshop;
using Swdm2.UiTests.Tests.Themes;
using Xunit;

namespace Swdm2.UiTests.Tests.Library;

public sealed class LibraryThemeTests
{
    private static readonly AppId Game = new(4000);
    private static readonly PublishedFileId First = new(123);
    private sealed class Scanner : ILibraryScanner
    {
        public Task<IReadOnlyList<ModLibraryEntry>> ScanAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ModLibraryEntry>>(new[]
            {
                new ModLibraryEntry(First, Game, "可更新的 Mod", "4000/123"),
                new ModLibraryEntry(new PublishedFileId(456), Game, "另一个 Mod", "4000/456")
            });
    }
    private sealed class Updates : IWorkshopUpdateSource
    {
        public Task<Result<IReadOnlyList<ModUpdateCandidate>, SteamError>> CheckUpdatesAsync(
            IReadOnlyList<InstalledModSnapshot> installed, CancellationToken ct = default)
            => Task.FromResult(Result<IReadOnlyList<ModUpdateCandidate>, SteamError>.Ok(new[]
            {
                new ModUpdateCandidate(First, new WorkshopItem(First, Game, "可更新的 Mod"), DateTime.UtcNow)
            }));
    }

    [WpfFact]
    public async Task Actual_Library_Window_Uses_Dark_Tab_List_And_Selection_Templates_In_Both_Sections()
    {
        var app = Application.Current ?? new Application();
        var oldResources = app.Resources;
        var oldShutdown = app.ShutdownMode;
        Window? window = null;
        try
        {
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.Resources = new ResourceDictionary();
            foreach (var name in new[] { "Common.xaml", "Controls.xaml", "ScrollBars.xaml", "FormControls.xaml", "Accent.xaml", "Dark.xaml" })
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                { Source = new Uri($"pack://application:,,,/Swdm2.App;component/Ui/Themes/{name}", UriKind.Absolute) });
            // Match App.xaml's application resources as well as its merged dictionaries.
            app.Resources["swdm-BoolToVisibility"] = new Swdm2.App.Ui.Converters.BoolToVisibilityConverter();
            app.Resources["swdm-InverseBoolToVisibility"] = new Swdm2.App.Ui.Converters.InverseBoolToVisibilityConverter();
            app.Resources[typeof(ScrollBar)] = new Style(typeof(ScrollBar), (Style)app.FindResource("swdm-ScrollBarStyle"));
            var favorites = new NewsFavoritesService();
            var vm = new LibraryPageViewModel(new Scanner(), new PathService(PathMode.Portable, AppContext.BaseDirectory),
                new Updates(), newsFavorites: favorites, enqueueDownload: _ => Task.CompletedTask,
                confirmUpdates: _ => Task.FromResult(false));
            var page = new LibraryPage { DataContext = vm };
            window = new Window { Content = page, Width = 1180, Height = 650, ShowInTaskbar = false,
                Background = (Brush)app.FindResource("swdm-SurfaceCanvasBrush") };
            window.Show();
            await window.Dispatcher.InvokeAsync(() => window.UpdateLayout(), DispatcherPriority.ContextIdle);
            var tabs = Descendants(page).OfType<TabControl>().Single();
            tabs.ApplyTemplate();
            var pane = Assert.IsType<Border>(tabs.Template.FindName("LibraryTabPane", tabs));
            AssertBrush(page, "swdm-SurfaceCardBrush", pane.Background);
            var firstTab = (TabItem)tabs.Items[0];
            var newsTab = (TabItem)tabs.Items[1];
            Assert.True(firstTab.Focusable);
            Assert.NotNull(firstTab.FocusVisualStyle);
            firstTab.ApplyTemplate();
            var selectedHeader = Assert.IsType<Border>(firstTab.Template.FindName("LibraryTabHeader", firstTab));
            AssertBrush(page, "swdm-SurfaceSelectedBrush", selectedHeader.Background);
            var modList = Descendants(page).OfType<ListBox>().Single();
            AssertListMaterial(page, modList);
            Assert.Equal(2, modList.Items.Count);
            var updateHint = Descendants(page).OfType<TextBlock>().Single(text =>
                AutomationProperties.GetAutomationId(text) == "LibraryPage_UpdateHint");
            AssertBrush(page, "swdm-Warning500Brush", updateHint.Foreground);
            Assert.True(ThemeResourceDictionaryTests.Contrast(
                ((SolidColorBrush)updateHint.Foreground).Color,
                ((SolidColorBrush)pane.Background).Color) >= 4.5);
            modList.SelectedIndex = 0;
            modList.UpdateLayout();
            var row = Assert.IsType<ListBoxItem>(modList.ItemContainerGenerator.ContainerFromIndex(0));
            row.ApplyTemplate();
            var rowChrome = Assert.IsType<Border>(row.Template.FindName("LibraryRowChrome", row));
            AssertBrush(page, "swdm-SurfaceSelectedBrush", rowChrome.Background);
            var update = Descendants(row).OfType<Button>().Single(button => AutomationProperties.GetAutomationId(button) == "LibraryPage_Item_UpdateButton");
            Assert.Same(vm.EnqueueRowUpdateCommand, update.Command);
            Assert.True(update.IsEnabled);
            Assert.True(update.IsTabStop);
            Assert.True(update.IsVisible);
            Assert.Same(vm.Rows[0], vm.SelectedRow);
            AssertNoWhitePane(page);

            // Keep WPF TabItem/ListBox selection and keyboard handling, while replacing only chrome.
            firstTab.Focus();
            // Directional focus navigation runs in WPF's input manager, after routed handlers.
            // Raising KeyDown alone bypasses that pipeline and never navigates between tabs.
            InputManager.Current.ProcessInput(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, Key.Right)
                { RoutedEvent = Keyboard.KeyDownEvent, Source = firstTab });
            window.UpdateLayout();
            Assert.True(newsTab.IsSelected);
            newsTab.ApplyTemplate();
            var newsHeader = Assert.IsType<Border>(newsTab.Template.FindName("LibraryTabHeader", newsTab));
            AssertBrush(page, "swdm-SurfaceSelectedBrush", newsHeader.Background);
            var gameFilter = Descendants(page).OfType<ComboBox>().Single();
            gameFilter.ApplyTemplate();
            window.UpdateLayout();
            Assert.Contains(Descendants(gameFilter).OfType<TextBlock>(), text => text.Text == "全部游戏");
            Assert.DoesNotContain(Descendants(gameFilter).OfType<TextBlock>(), text => text.Text.Contains("NewsGameFilter"));
            var newsList = Descendants(page).OfType<ListBox>().Single();
            AssertListMaterial(page, newsList);
            Assert.Contains(Descendants(page).OfType<TextBlock>(), text => text.IsVisible && text.Text.Contains("暂无收藏新闻"));
            favorites.Toggle(new NewsItem(new NewsId("theme-news"), Game, "收藏的新闻") { Summary = "蓝黑主题中的可读正文" }, "测试游戏");
            window.UpdateLayout();
            Assert.Single(newsList.Items);
            newsList.SelectedIndex = 0;
            newsList.UpdateLayout();
            var newsRow = Assert.IsType<ListBoxItem>(newsList.ItemContainerGenerator.ContainerFromIndex(0));
            newsRow.ApplyTemplate();
            AssertBrush(page, "swdm-SurfaceSelectedBrush", Assert.IsType<Border>(newsRow.Template.FindName("LibraryRowChrome", newsRow)).Background);
            var title = Descendants(newsRow).OfType<TextBlock>().Single(text => text.Text == "收藏的新闻");
            AssertBrush(page, "swdm-TextPrimaryBrush", title.Foreground);
            var background = ThemeResourceDictionaryTests.Composite(((SolidColorBrush)page.FindResource("swdm-SurfaceSelectedBrush")).Color,
                ((SolidColorBrush)page.FindResource("swdm-SurfaceCanvasBrush")).Color);
            Assert.True(ThemeResourceDictionaryTests.Contrast(((SolidColorBrush)title.Foreground).Color, background) >= 4.5);
            AssertNoWhitePane(page);
        }
        finally
        {
            window?.Close();
            app.Resources = oldResources;
            app.ShutdownMode = oldShutdown;
        }
    }

    private static void AssertListMaterial(FrameworkElement page, ListBox list)
    {
        list.ApplyTemplate();
        AssertBrush(page, "swdm-SurfaceInputBrush", Assert.IsType<Border>(list.Template.FindName("LibraryListChrome", list)).Background);
    }
    private static void AssertBrush(FrameworkElement page, string key, Brush actual)
        => Assert.Equal(((SolidColorBrush)page.FindResource(key)).Color, Assert.IsType<SolidColorBrush>(actual).Color);
    private static void AssertNoWhitePane(DependencyObject root)
    {
        foreach (var border in Descendants(root).OfType<Border>())
            if (border.Background is SolidColorBrush brush && brush.Color.A > 30)
                Assert.False(brush.Color.R > 235 && brush.Color.G > 235 && brush.Color.B > 235,
                    $"Unexpected native white pane: {border.Name}");
    }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }
}
