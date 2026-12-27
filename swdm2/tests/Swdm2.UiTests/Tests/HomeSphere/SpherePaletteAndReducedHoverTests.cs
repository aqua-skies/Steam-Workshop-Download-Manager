using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Swdm2.App.Ui.Controls;
using Swdm2.App.Ui.Controls.HomeSphere;
using Xunit;

namespace Swdm2.UiTests.Tests.HomeSphere;

public sealed class SpherePaletteAndReducedHoverTests
{
    private static T Field<T>(object owner, string name) => (T)owner.GetType()
        .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner)!;
    private static void Set(object owner, string name, object value) => owner.GetType()
        .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(owner, value);
    private static void Frame(HomeSphereControl control) => typeof(HomeSphereControl)
        .GetMethod("AdvanceFrame", BindingFlags.Instance | BindingFlags.NonPublic)!
        .Invoke(control, new object[] { 1d, .05d });

    [WpfFact]
    public void Existing_Network_Tracks_Palette_Replacement_And_Keeps_Depth_Bands()
    {
        var drawing = new SphereNetworkDrawing(IcosahedronGeometry.Generate(2));
        byte[]? originalAlpha = null;
        foreach (var theme in new[] { "Dark", "Light", "Dark" })
        {
            var palette = new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/Swdm2.App;component/Ui/Themes/{theme}.xaml")
            };
            drawing.Resources = palette;
            // Resolve the same resource expressions used by rendering; no control recreation.
            Assert.Equal(palette["swdm-SphereFrontLineColor"], drawing.GetValue(SphereNetworkDrawing.FrontColorProperty));
            Assert.Equal(palette["swdm-SphereBackLineColor"], drawing.GetValue(SphereNetworkDrawing.BackColorProperty));
            Assert.Equal(palette["swdm-SphereNodeColor"], drawing.GetValue(SphereNetworkDrawing.NodeColorProperty));
            var pens = Field<Pen[]>(drawing, "_pens");
            Assert.Equal(8, pens.Length);
            var alpha = pens.Select(pen => ((SolidColorBrush)pen.Brush).Color.A).ToArray();
            var rim = Field<Pen>(drawing, "_rim");
            Assert.Equal(1d, rim.Thickness);
            Assert.Equal((byte)51, ((SolidColorBrush)rim.Brush).Color.A);
            Assert.Equal((byte)117, alpha[7]);
            for (var i = 0; i < 4; i++)
                Assert.Equal((byte)((.05 + i / 7d * .08) * 255), alpha[i]);
            if (originalAlpha is null) originalAlpha = alpha;
            else Assert.Equal(originalAlpha, alpha);
            for (var band = 0; band < pens.Length; band++)
            {
                var expected = (Color)palette[band < 4 ? "swdm-SphereBackLineColor" : "swdm-SphereFrontLineColor"];
                var actual = ((SolidColorBrush)pens[band].Brush).Color;
                Assert.Equal((expected.R, expected.G, expected.B), (actual.R, actual.G, actual.B));
                Assert.True(pens[band].IsFrozen);
            }
            var node = ((SolidColorBrush)Field<Brush>(drawing, "_node")).Color;
            var expectedNode = (Color)palette["swdm-SphereNodeColor"];
            Assert.Equal((expectedNode.R, expectedNode.G, expectedNode.B), (node.R, node.G, node.B));
        }
    }

    [WpfFact]
    public void Reduced_Hover_Keeps_Highlight_But_Removes_Lift_Immediately_And_On_Later_Frames()
    {
        var old = MotionPreferences.UserReducedMotion;
        var tile = new SphereGameTile { AppId = 4000, Title = "Garry's Mod" };
        var control = new HomeSphereControl { GameTiles = new[] { tile } };
        control.Measure(new Size(900, 500));
        control.Arrange(new Rect(0, 0, 900, 500));
        control.SuspendAnimation();
        control.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        try
        {
            MotionPreferences.UserReducedMotion = false;
            Set(control, "_hoveredTile", tile);
            Set(control, "_hoverSince", 1d);
            Frame(control);
            var lift = Field<Dictionary<SphereGameTile, TranslateTransform3D>>(control, "_tileLift")[tile];
            if (!MotionPreferences.ReduceMotion)
                Assert.True(new Vector3D(lift.OffsetX, lift.OffsetY, lift.OffsetZ).Length > 0);

            // Include an in-progress lift even on a host whose system already reduces motion.
            lift.OffsetX = .01;
            MotionPreferences.UserReducedMotion = true;
            Assert.Equal(new Vector3D(), new Vector3D(lift.OffsetX, lift.OffsetY, lift.OffsetZ));
            Frame(control);
            Assert.Equal(new Vector3D(), new Vector3D(lift.OffsetX, lift.OffsetY, lift.OffsetZ));
            Assert.Equal(1d, Field<Dictionary<SphereGameTile, double>>(control, "_tileHover")[tile]);
            Set(control, "_hoveredTile", null!);
            Frame(control);
            Assert.Equal(new Vector3D(), new Vector3D(lift.OffsetX, lift.OffsetY, lift.OffsetZ));
            Assert.Equal(0d, Field<Dictionary<SphereGameTile, double>>(control, "_tileHover")[tile]);
        }
        finally
        {
            control.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            MotionPreferences.UserReducedMotion = old;
        }
    }
}
