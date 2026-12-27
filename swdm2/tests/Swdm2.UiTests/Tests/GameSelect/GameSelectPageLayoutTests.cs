using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Swdm2.App.ViewModels;
using Swdm2.App.Views;
using Xunit;

namespace Swdm2.UiTests.Tests.GameSelect;

public sealed class GameSelectPageLayoutTests
{
    private sealed class LayoutFixture
    {
        public string SearchTerm { get; set; } = "gmod";
        public string StatusHint { get; set; } = "选择一个游戏";
        public Candidate[] Suggestions { get; } = Enumerable.Range(0, 30)
            .Select(i => new Candidate("Garry's Mod", 4000 + i)).ToArray();
        public RelayCommand ConfirmCommand { get; } = new(() => { });
    }

    private sealed record Candidate(string Name, int Id);

    [WpfTheory]
    [InlineData("Dark", 760, 330)]
    [InlineData("Light", 760, 330)]
    [InlineData("Dark", 950, 480)]
    [InlineData("Light", 950, 480)]
    public void Real_Page_Keeps_Confirmation_Inside_Viewport_And_Theme_Readable(string theme, double width, double height)
    {
        var page = new GameSelectPage();
        foreach (var dictionary in new[] { "Common", "Controls", "ScrollBars", "FormControls", "Accent", theme })
            page.Resources.MergedDictionaries.Add(new ResourceDictionary
            { Source = new Uri($"pack://application:,,,/Swdm2.App;component/Ui/Themes/{dictionary}.xaml") });
        page.DataContext = new LayoutFixture();
        page.Measure(new Size(width, height));
        page.Arrange(new Rect(0, 0, width, height));
        page.UpdateLayout();
        T Element<T>(string id) where T : FrameworkElement
            => Assert.Single(Descendants(page).OfType<T>().Where(e => AutomationProperties.GetAutomationId(e) == id));
        var confirm = Element<Button>("GameSelectPage_ConfirmButton");
        var list = Element<ListBox>("GameSelectPage_SuggestionList");
        var input = Element<TextBox>("GameSelectPage_SearchBox");
        var confirmBounds = confirm.TransformToAncestor(page).TransformBounds(new Rect(confirm.RenderSize));
        var listBounds = list.TransformToAncestor(page).TransformBounds(new Rect(list.RenderSize));
        Assert.True(confirmBounds.Bottom <= height && confirmBounds.Top >= 0);
        Assert.True(confirm.ActualHeight > 0 && list.ActualHeight > 0);
        Assert.True(listBounds.Bottom <= confirmBounds.Top);
        Assert.True(Descendants(list).OfType<ScrollViewer>().Any(viewer => viewer.ScrollableHeight > 0), "Long candidate lists must scroll within the page.");
        AssertReadable(input.Foreground, input.Background);
        AssertReadable(list.Foreground, list.Background);
        var item = Assert.IsType<ListBoxItem>(list.ItemContainerGenerator.ContainerFromIndex(0));
        item.IsSelected = true;
        page.UpdateLayout();
        var chrome = (Border)item.Template.FindName("ItemChrome", item);
        Assert.Equal(((SolidColorBrush)page.FindResource("swdm-SurfaceSelectedBrush")).Color, ((SolidColorBrush)chrome.Background).Color);
        var nameText = Assert.Single(Descendants(item).OfType<TextBlock>().Where(text => text.Text == "Garry's Mod"));
        AssertReadable(nameText.Foreground, chrome.Background);
        AssertReadable(nameText.Foreground, (Brush)page.FindResource("swdm-SurfaceCardHoverBrush"));
    }

    private static void AssertReadable(Brush foreground, Brush background)
    {
        static double Luminance(Color color)
        {
            static double Channel(byte value) { var v = value / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
            return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
        }
        var a = Luminance(Assert.IsType<SolidColorBrush>(foreground).Color);
        var b = Luminance(Assert.IsType<SolidColorBrush>(background).Color);
        Assert.True((Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05) >= 4.5, "Input and candidate text must contrast with the actual themed surface.");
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
