using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using Swdm2.App.Navigation;
using Swdm2.App.Ui.Controls;
using Swdm2.App.Ui.Pages;

namespace Swdm2.UiTests.Tests.ZZNavigation;

public sealed class TransitionPresenterTests
{
    [WpfFact]
    public async Task Interrupted_3D_Blend_Captures_Current_Frame_Once_Within_Pixel_Budget()
    {
        var previous = MotionPreferences.UserReducedMotion;
        MotionPreferences.UserReducedMotion = false;
        var host = new TransitionPresenter();
        var window = new Window { Content = host, Width = 560, Height = 340, ShowInTaskbar = false };
        var nav = new PageNavigationService(); nav.Attach(host);
        try
        {
            nav.Initialize<ScenePage>(); window.Show(); window.UpdateLayout();
            await Task.Delay(360);
            nav.Navigate<TransparentPage>();
            await Task.Delay(60);
            var latest = new FinalPage(); nav.Navigate(() => latest);
            Assert.Same(latest, nav.Current);
            Assert.Equal(2, host.VisualLayerCount);
            Assert.True(host.LastCaptureSucceeded, "Desktop retained-mode capture must include Viewport3D.");
            var outgoing = host.VisualLayers.First();
            var image = Assert.IsType<Image>(Assert.IsType<ContentPresenter>(outgoing.Child).Content);
            var bitmap = Assert.IsAssignableFrom<BitmapSource>(image.Source);
            Assert.True((long)bitmap.PixelWidth * bitmap.PixelHeight <= 2_000_000);
            var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
            bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
            var greenPixels = 0;
            for (var i = 0; i < pixels.Length; i += 4)
                if (pixels[i + 1] > 25 && pixels[i + 1] > pixels[i] * 1.5 && pixels[i + 1] > pixels[i + 2] * 1.5) greenPixels++;
            Assert.True(greenPixels > 100, "Captured blend must contain the green 3D model, not an empty viewport.");
            await Task.Delay(360);
            Assert.Equal(1, host.VisualLayerCount);
            Assert.Same(latest, nav.Current);
        }
        finally { window.Close(); MotionPreferences.UserReducedMotion = previous; }
    }

    [WpfFact]
    public async Task Changing_Motion_Preference_During_Enter_Immediately_Settles_The_Accepted_Route()
    {
        var previous = MotionPreferences.UserReducedMotion;
        MotionPreferences.UserReducedMotion = false;
        var host = new TransitionPresenter();
        var window = new Window { Content = host, Width = 400, Height = 240, ShowInTaskbar = false };
        var nav = new PageNavigationService(); nav.Attach(host);
        try
        {
            nav.Initialize<TransparentPage>(); window.Show(); window.UpdateLayout();
            nav.Navigate<FinalPage>();
            MotionPreferences.UserReducedMotion = true;
            Assert.IsType<FinalPage>(nav.Current);
            Assert.Equal(1, host.VisualLayerCount);
            var layer = host.CurrentVisualLayer!;
            Assert.Equal(1, layer.Opacity); Assert.False(layer.HasAnimatedProperties);
            var transforms = (TransformGroup)layer.RenderTransform;
            Assert.Equal(1, ((ScaleTransform)transforms.Children[0]).ScaleX);
            Assert.Equal(0, ((TranslateTransform)transforms.Children[1]).X);
            Assert.Equal(0, ((TranslateTransform)transforms.Children[1]).Y);
            await Task.Delay(360);
            Assert.IsType<FinalPage>(nav.Current); Assert.Equal(1, host.VisualLayerCount);
            Assert.True(nav.GoBack()); Assert.IsType<TransparentPage>(nav.Current);
        }
        finally { window.Close(); MotionPreferences.UserReducedMotion = previous; }
    }

    [WpfFact]
    public void Page_Activity_Changes_At_Commit_Without_Waiting_For_Exit()
    {
        var nav = new PageNavigationService(); nav.Attach(new ContentControl());
        var a = new ActivePage(); var b = new ActiveDestinationPage();
        nav.Initialize(() => a);
        Assert.True(a.Active);
        nav.Navigate(() => b);
        Assert.False(a.Active); Assert.Equal(1, a.Cancellations); Assert.True(b.Active);
        Assert.True(nav.GoBack());
        Assert.True(a.Active); Assert.False(b.Active); Assert.Equal(1, b.Cancellations);
    }

    private sealed class ScenePage : PageBase
    {
        public ScenePage()
        {
            var mesh = new MeshGeometry3D
            {
                Positions = new Point3DCollection { new(-2, -2, 0), new(2, -2, 0), new(2, 2, 0), new(-2, 2, 0) },
                TriangleIndices = new Int32Collection { 0, 1, 2, 0, 2, 3 },
            };
            var viewport = new Viewport3D { Camera = new OrthographicCamera(new Point3D(0, 0, 5), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 5) };
            viewport.Children.Add(new ModelVisual3D { Content = new GeometryModel3D(mesh, new EmissiveMaterial(Brushes.Lime)) });
            Content = viewport;
        }
    }
    private sealed class TransparentPage : PageBase { public TransparentPage() => Content = new Grid(); }
    private sealed class FinalPage : PageBase { public FinalPage() => Content = new Border { Background = Brushes.Navy }; }
    private class ActivePage : PageBase
    {
        public ActivePage() { }
        public bool Active { get; private set; }
        public int Cancellations { get; private set; }
        public override void SetNavigationActive(bool active) => Active = active;
        public override void CancelInFlight() => Cancellations++;
    }
    private sealed class ActiveDestinationPage : ActivePage { public ActiveDestinationPage() { } }
}
