using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Swdm2.App.Ui.Controls.HomeSphere;
using Swdm2.App.Ui.Pages;
using Xunit;

namespace Swdm2.UiTests.Tests.HomeSphere;

public sealed class SphereDetailOcclusionTests
{
    [WpfFact]
    public void Empty_Hint_Sits_Below_The_Card_And_Masks_The_Network()
    {
        var page = new SphereHomePage();
        page.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/Swdm2.App;component/Ui/Themes/Dark.xaml")
        });
        page.DataContext = new { Tiles = Array.Empty<SphereGameTile>(), DefaultGameTitle = "未绑定默认游戏",
            EmptyHintVisibility = Visibility.Visible };
        var card = (Border)page.FindName("LeftTabStrip");
        var scene = (HomeSphereControl)page.FindName("SphereHostControl");
        var hint = (TextBlock)scene.FindName("EmptyHint");
        foreach (var size in new[] { new Size(900, 500), new Size(810, 370) })
        {
            page.Measure(size);
            page.Arrange(new Rect(size));
            page.UpdateLayout();
            var bottom = card.TranslatePoint(new Point(0, card.ActualHeight), page);
            var top = hint.TranslatePoint(new Point(), page);
            Assert.Equal(bottom.X, top.X, 2);
            Assert.Equal(bottom.Y + 12, top.Y, 2);
            Assert.True(top.Y + hint.ActualHeight <= size.Height);
            Assert.Equal(byte.MaxValue, Assert.IsType<SolidColorBrush>(hint.Background).Color.A);
            Assert.False(hint.IsHitTestVisible);
        }
    }

    [WpfFact]
    public void Actual_Page_Detail_Avoids_Measured_Default_Card_And_Stays_Inside_Both_Window_Sizes()
    {
        foreach (var size in new[] { new Size(900,500),new Size(810,370) })
        foreach (var title in new[] { "Garry's Mod","Garry's Mod — a longer bound game title that wraps across lines" })
        {
            var image = BitmapSource.Create(460,215,96,96,PixelFormats.Bgra32,null,new byte[460*215*4],460*4);
            var tile = new SphereGameTile { AppId = 4000,Title = title,Icon = image };
            var page = new SphereHomePage();
            foreach (var dictionary in new[] { "Common.xaml","Controls.xaml","Dark.xaml" })
                page.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Swdm2.App;component/Ui/Themes/{dictionary}",UriKind.Absolute)
                });
            page.DataContext = new { Tiles = new[] { tile },DefaultGameTitle = title,
                DefaultGameIcon = image,EmptyHintVisibility = Visibility.Collapsed };
            page.Measure(size); page.Arrange(new Rect(size)); page.UpdateLayout();
            var scene = (HomeSphereControl)page.FindName("SphereHostControl");
            var card = (Border)page.FindName("LeftTabStrip");
            var cardBounds = card.TransformToVisual(scene).TransformBounds(new Rect(0,0,card.ActualWidth,card.ActualHeight));
            Assert.False(scene.DetailExclusionBounds.IsEmpty);
            Assert.Equal(cardBounds,scene.DetailExclusionBounds);
            typeof(HomeSphereControl).GetMethod("ShowDetails",BindingFlags.Instance|BindingFlags.NonPublic)!
                .Invoke(scene,new object[] { tile });
            page.UpdateLayout();
            var detail = (Border)scene.FindName("GameBubble");
            var detailBounds = detail.TransformToVisual(scene).TransformBounds(new Rect(0,0,detail.ActualWidth,detail.ActualHeight));
            Assert.True(detailBounds.Width > 200 && detailBounds.Height > 100);
            Assert.False(detailBounds.IntersectsWith(cardBounds),$"Detail {detailBounds} must avoid foreground card {cardBounds} at {size}.");
            Assert.True(detailBounds.Left >= 12 && detailBounds.Top >= 12);
            Assert.True(detailBounds.Right <= scene.ActualWidth-12+0.01 && detailBounds.Bottom <= scene.ActualHeight-12+0.01);
            // The scene remains behind the card; its full-size transparent input surface is never raised above it.
            Assert.Equal(0,Panel.GetZIndex(scene));
        }
    }
}
