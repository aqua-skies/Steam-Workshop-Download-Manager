using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using WorkshopBrowsePage = Swdm2.App.Ui.Pages.WorkshopBrowsePage;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Workshop;
using Xunit;

namespace Swdm2.UiTests.Tests.Browse;

public sealed class WorkshopTagSelectionTests
{
    private sealed class Source(string[]? tags = null) : IWorkshopBrowseSource
    {
        public Task<Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError>> FetchAsync(
            WorkshopBrowseQuery query, CancellationToken ct = default)
            => Task.FromResult(Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError>.Ok(new[]
            {
                new WorkshopBrowseEntry("135509255", "Prop Hunt", tags ?? Array.Empty<string>())
            }));
    }

    [WpfFact]
    public async Task All_Tag_Remains_Selected_After_Real_Page_Replaces_And_Refreshes_Its_Items()
    {
        var app = Application.Current;
        var previous = app.Resources;
        Window? window = null;
        try
        {
            app.Resources = new ResourceDictionary();
            foreach (var theme in new[] { "Common", "Controls", "ScrollBars", "FormControls", "Accent", "Dark" })
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                { Source = new Uri($"pack://application:,,,/Swdm2.App;component/Ui/Themes/{theme}.xaml") });
            app.Resources["swdm-BoolToVisibility"] = new Swdm2.App.Ui.Converters.BoolToVisibilityConverter();
            app.Resources["swdm-InverseBoolToVisibility"] = new Swdm2.App.Ui.Converters.InverseBoolToVisibilityConverter();
            var vm = new WorkshopBrowsePageViewModel(Array.Empty<WorkshopBrowseItem>());
            var page = new WorkshopBrowsePage { DataContext = vm };
            var tags = (ComboBox)page.FindName("TagCombo");
            window = new Window { Content = page, Width = 900, Height = 600, ShowActivated = false, ShowInTaskbar = false };
            window.Show();
            for (var refresh = 0; refresh < 3; refresh++)
            {
                await vm.LoadFromSourceAsync(new Source(refresh == 0 ? new[] { "模型" } : null), new AppId(4000));
                await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ApplicationIdle);
                Assert.Equal("全部", tags.SelectedItem);
                Assert.True(Descendants(tags).OfType<TextBlock>().Any(text => text.Text == "全部"),
                    $"Selected={tags.SelectedItem}; selectionBox={tags.SelectionBoxItem}; text={tags.Text}");
                Assert.Single(vm.PageItems);
                if (refresh == 0)
                {
                    tags.SelectedItem = "模型";
                    Assert.Equal("模型", tags.SelectedItem);
                }
            }
        }
        finally
        {
            window?.Close();
            app.Resources = previous;
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }
}
