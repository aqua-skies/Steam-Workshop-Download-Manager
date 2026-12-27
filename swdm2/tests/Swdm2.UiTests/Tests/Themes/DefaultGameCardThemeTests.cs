using Swdm2.App.Ui.Pages;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;

namespace Swdm2.UiTests.Tests.Themes;

public sealed class DefaultGameCardThemeTests
{
    [WpfFact]
    public void Default_Card_Renders_Readable_Buttons_And_Keyboard_Empty_Actions_In_Both_Themes()
    {
        foreach (var theme in new[] { "Light.xaml", "Dark.xaml" })
        foreach (var emptyVisibility in new[] { Visibility.Visible, Visibility.Collapsed })
        {
            var page = new SphereHomePage();
            var card = (Border)page.FindName("LeftTabStrip");
            foreach (var name in new[] { "Common.xaml", "Controls.xaml", theme })
                page.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Swdm2.App;component/Ui/Themes/{name}", UriKind.Absolute)
                });
            page.DataContext = new { DefaultGameTitle = "测试游戏", EmptyHintVisibility = emptyVisibility };
            page.Measure(new Size(810, 370));
            page.Arrange(new Rect(0, 0, 810, 370));
            page.UpdateLayout();

            var buttons = Descendants(card).OfType<Button>().ToDictionary(AutomationProperties.GetAutomationId);
            Assert.Equal(4, buttons.Count);
            foreach (var (id, button) in buttons)
            {
                var primary = id == (emptyVisibility == Visibility.Visible
                    ? "DefaultGameCard_ChooseGameLink" : "DefaultGameCard_StartButton");
                Assert.Same(card.FindResource(primary ? "swdm-PrimaryButtonStyle" : "swdm-ButtonStyle"), button.Style);
                var controlHeight = (double)card.FindResource("swdm-ControlHeight");
                Assert.Equal(controlHeight, button.MinHeight);
                Assert.True(button.Focusable);
                Assert.True(button.IsTabStop);
                Assert.NotNull(button.FocusVisualStyle);
                if (!button.IsVisible && emptyVisibility == Visibility.Collapsed
                    && id is "DefaultGameCard_ChooseGameLink" or "DefaultGameCard_EmptyHint") continue;
                Assert.True(button.ActualHeight >= controlHeight);
                Assert.IsType<Border>(button.Template.FindName("Chrome", button));
                var presenter = Assert.IsType<ContentPresenter>(button.Template.FindName("Label", button));
                var glyphs = Descendants(presenter).Where(e => e is TextBlock or AccessText).ToList();
                Assert.NotEmpty(glyphs);
                foreach (var glyph in glyphs)
                    Assert.True(ThemeResourceDictionaryTests.Contrast(
                        ((SolidColorBrush)TextElement.GetForeground(glyph)).Color,
                        ThemeResourceDictionaryTests.Composite(((SolidColorBrush)button.Background).Color,
                            ((SolidColorBrush)card.FindResource("swdm-SurfaceCanvasBrush")).Color)) >= 4.5,
                        $"{theme} {id} glyph contrast on composited material");
                button.IsEnabled = false;
                card.UpdateLayout();
                foreach (var glyph in glyphs)
                    Assert.Equal(((SolidColorBrush)card.FindResource("swdm-TextSecondaryBrush")).Color,
                        ((SolidColorBrush)TextElement.GetForeground(glyph)).Color);
            }
            Assert.Equal("StartGameCommand", BindingOperations.GetBinding(buttons["DefaultGameCard_StartButton"], Button.CommandProperty)!.Path.Path);
            Assert.Equal("DownloadModCommand", BindingOperations.GetBinding(buttons["DefaultGameCard_DownloadModButton"], Button.CommandProperty)!.Path.Path);
            if (emptyVisibility == Visibility.Visible)
            {
                var choose = buttons["DefaultGameCard_ChooseGameLink"];
                var settings = buttons["DefaultGameCard_EmptyHint"];
                Assert.True(choose.TranslatePoint(new Point(), card).X < settings.TranslatePoint(new Point(), card).X);
                Assert.True(settings.TranslatePoint(new Point(settings.ActualWidth, 0), card).X <= card.ActualWidth);
            }
        }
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
