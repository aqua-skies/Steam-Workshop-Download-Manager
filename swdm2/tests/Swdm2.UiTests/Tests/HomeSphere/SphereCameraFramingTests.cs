using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Media3D;
using Swdm2.App.Ui.Controls.HomeSphere;
using Xunit;

namespace Swdm2.UiTests.Tests.HomeSphere;

public sealed class SphereCameraFramingTests
{
    [WpfFact]
    public void Actual_Viewport_Shows_Only_Lower_Left_Of_Offscreen_Globe_At_All_Target_Sizes()
    {
        foreach (var size in new[] { new Size(900,500), new Size(810,370), new Size(1920,950) })
        {
            var tile = new SphereGameTile { AppId = 4000, Title = "Garry's Mod" };
            var control = new HomeSphereControl { GameTiles = new[] { tile } };
            control.Measure(size); control.Arrange(new Rect(size)); control.UpdateLayout();
            var viewport = (Viewport3D)control.FindName("SphereHost");
            var camera = Assert.IsType<OrthographicCamera>(viewport.Camera);
            Assert.Equal(2, camera.Width);
            var center = new Point(Canvas.GetLeft(viewport)+viewport.Width/2, Canvas.GetTop(viewport)+viewport.Height/2);
            Assert.True(center.X > size.Width && center.Y < 0, "The sphere center must be beyond the top-right, not merely a centered sphere crop.");
            Assert.True(center.X - viewport.Width/2 < size.Width);
            Assert.True(center.Y + viewport.Height/2 > size.Height/2);
            var buttons = (Canvas)control.FindName("TileFocusLayer");
            var button = Assert.IsType<Button>(Assert.Single(buttons.Children.Cast<UIElement>()));
            Assert.Equal(Visibility.Visible, button.Visibility);
            var tileCenter = new Point(Canvas.GetLeft(button)+button.Width/2, Canvas.GetTop(button)+button.Height/2);
            Assert.InRange(tileCenter.X, 304, size.Width-12);
            Assert.InRange(tileCenter.Y, 12, size.Height-12);
            typeof(HomeSphereControl).GetMethod("AdvanceFrame",BindingFlags.Instance|BindingFlags.NonPublic)!
                .Invoke(control,new object[] { 1.0,0.016 });
            Assert.Same(camera,viewport.Camera);
            Assert.Equal(center,new Point(Canvas.GetLeft(viewport)+viewport.Width/2,Canvas.GetTop(viewport)+viewport.Height/2));
        }
    }
}
