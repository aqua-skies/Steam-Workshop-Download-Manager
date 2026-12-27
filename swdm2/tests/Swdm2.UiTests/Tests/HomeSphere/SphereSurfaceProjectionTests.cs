using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using Swdm2.App.Ui.Controls.HomeSphere;
using Xunit;

namespace Swdm2.UiTests.Tests.HomeSphere;

public sealed class SphereSurfaceProjectionTests
{
    private sealed class PendingHeader : BitmapSource
    {
        private bool _done;
        private bool _failed;
        public override bool IsDownloading => !_done;
        public override int PixelWidth => _failed ? 1 : 460;
        public override int PixelHeight => _failed ? 1 : 215;
        protected override Freezable CreateInstanceCore() => new PendingHeader();
        public override event EventHandler? DownloadCompleted;
        public override event EventHandler<ExceptionEventArgs>? DownloadFailed;
        public override event EventHandler<ExceptionEventArgs>? DecodeFailed;
        public int Listeners => (DownloadCompleted?.GetInvocationList().Length ?? 0)
            + (DownloadFailed?.GetInvocationList().Length ?? 0) + (DecodeFailed?.GetInvocationList().Length ?? 0);
        public void Finish(bool failed)
        {
            _done = true;
            _failed = failed;
            if (failed) DownloadFailed?.Invoke(this, null!);
            else DownloadCompleted?.Invoke(this, EventArgs.Empty);
        }
    }

    private static GeometryModel3D TileModel(HomeSphereControl control)
    {
        var models = (Model3DGroup)typeof(HomeSphereControl)
            .GetField("_tileModels", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(control)!;
        return Assert.IsType<GeometryModel3D>(models.Children.Last());
    }

    private static EmissiveMaterial Emission(GeometryModel3D model)
    {
        var material = Assert.IsType<MaterialGroup>(model.Material);
        Assert.Same(Brushes.Black, Assert.IsType<DiffuseMaterial>(material.Children[0]).Brush);
        return Assert.IsType<EmissiveMaterial>(material.Children[1]);
    }

    [WpfFact]
    public void Cached_Header_And_One_Pixel_Local_Image_Use_Their_Own_Aspect_Rules()
    {
        var cached = BitmapSource.Create(460, 215, 96, 96, PixelFormats.Bgra32, null, new byte[460 * 215 * 4], 460 * 4);
        cached.Freeze();
        var tile = new SphereGameTile { AppId = 730, Icon = cached, IsSteamHeader = true };
        var control = new HomeSphereControl { GameTiles = new[] { tile } };
        Assert.Same(cached, Assert.IsType<ImageBrush>(Emission(TileModel(control)).Brush).ImageSource);
        var normal = SphereSceneGeometry.Anchor(0);
        var right = Vector3D.CrossProduct(new Vector3D(0,1,0), normal);
        right.Normalize();
        Assert.InRange(tile.SurfaceAspect(normal, right) / SphereGameTile.HeaderAspect, .85, .87);
        var pixel = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[4], 4);
        var placeholder = tile with { Icon = pixel };
        Assert.False(placeholder.HasUsableImage);
        var local = placeholder with { IsSteamHeader = false };
        Assert.True(local.HasUsableImage);
        Assert.Equal(1d, local.SurfaceAspect(normal, right));
    }

    [WpfFact]
    public void Pending_Header_Reserves_Projected_Size_And_Only_Replaces_Emission_Brush()
    {
        var bitmap = new PendingHeader();
        var tile = new SphereGameTile { AppId = 730, Title = "Game", Icon = bitmap, IsSteamHeader = true };
        var control = new HomeSphereControl { GameTiles = new[] { tile } };
        control.SuspendAnimation();
        // A detached element has no dispatcher-driven layout pass. Supply the final
        // render size before Loaded builds the scene, just as a real WPF host does.
        control.Measure(new Size(900, 500));
        control.Arrange(new Rect(0, 0, 900, 500));
        control.UpdateLayout();
        control.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        try
        {
            Assert.Equal(new Size(900, 500), control.RenderSize);
            Assert.Equal(2 * SphereSceneLayout.ForSize(900, 500).Radius, control.SphereHost.Width);
            Assert.Equal(3, bitmap.Listeners);
            var model = TileModel(control);
            var mesh = Assert.IsType<MeshGeometry3D>(model.Geometry);
            var emission = Emission(model);
            Assert.Equal("Game", Assert.IsType<TextBlock>(Assert.IsType<VisualBrush>(emission.Brush).Visual).Text);
            var focus = control.TileFocusLayer.Children[0];
            var radius = SphereSceneLayout.ForSize(900, 500).Radius;
            Assert.InRange((mesh.Positions[9].X - mesh.Positions[5].X) * radius, 139d, 144d);
            Assert.InRange((mesh.Positions[2].Y - mesh.Positions[12].Y) * radius, 64d, 69d);
            bitmap.Finish(false);
            Assert.Equal(0, bitmap.Listeners);
            Assert.Same(model, TileModel(control));
            Assert.Same(mesh, model.Geometry);
            Assert.Same(focus, control.TileFocusLayer.Children[0]);
            Assert.Same(bitmap, Assert.IsType<ImageBrush>(emission.Brush).ImageSource);
        }
        finally { control.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent)); }
    }

    [WpfFact]
    public void Replacing_And_Unloading_Detach_Downloads_And_Failed_Header_Stays_A_Title_On_Reload()
    {
        var old = new PendingHeader();
        var current = new PendingHeader();
        var tile = new SphereGameTile { AppId = 730, Title = "Game", Icon = old, IsSteamHeader = true };
        var control = new HomeSphereControl { GameTiles = new[] { tile } };
        control.SuspendAnimation();
        control.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        control.GameTiles = new[] { tile with { Icon = current, AppId = 4000 } };
        Assert.Equal(0, old.Listeners);
        Assert.Equal(3, current.Listeners);
        control.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
        Assert.Equal(0, current.Listeners);
        control.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        current.Finish(true);
        Assert.Equal(0, current.Listeners);
        Assert.IsType<VisualBrush>(Emission(TileModel(control)).Brush);
        control.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
        control.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        Assert.IsType<VisualBrush>(Emission(TileModel(control)).Brush);
        control.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
    }

    [WpfFact]
    public void Real_Curved_Tile_Preserves_Red_Green_Pixels_Over_Dark_And_Light_And_Ray_Hits()
    {
        // Use an opaque source image and the actual model/material produced by AssignTiles.
        byte[] sourcePixels = [0,0,255,255, 0,0,255,255, 0,255,0,255, 0,255,0,255,
                              0,0,255,255, 0,0,255,255, 0,255,0,255, 0,255,0,255];
        var icon = BitmapSource.Create(4, 2, 96, 96, PixelFormats.Bgra32, null, sourcePixels, 16);
        var tile = new SphereGameTile { AppId = 730, Title = "Red green pixel fixture", Icon = icon };
        var control = new HomeSphereControl { GameTiles = new[] { tile } };
        control.Measure(new Size(900, 500));
        control.Arrange(new Rect(0, 0, 900, 500));
        control.SuspendAnimation();
        var models = (Model3DGroup)typeof(HomeSphereControl)
            .GetField("_tileModels", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(control)!;
        var model = Assert.IsType<GeometryModel3D>(models.Children.Last());
        var mesh = Assert.IsType<MeshGeometry3D>(model.Geometry);
        Assert.Equal(15, mesh.Positions.Count);
        Assert.Equal(16, mesh.TriangleIndices.Count / 3);
        foreach (var uv in new[] { new Point(0,0), new Point(1,0), new Point(0,1), new Point(1,1) })
            Assert.Contains(uv, mesh.TextureCoordinates);

        var normal = SphereSceneGeometry.Anchor(0);
        var viewport = new Viewport3D
        {
            Camera = new OrthographicCamera((Point3D)(normal * 3), -normal, new Vector3D(0,1,0), .8)
        };
        viewport.Children.Add(new ModelVisual3D { Content = model });
        var host = new Grid { Width = 200, Height = 200 };
        host.Children.Add(viewport);
        foreach (var background in new[] { Brushes.Black, Brushes.White })
        {
            host.Background = background;
            host.Measure(new Size(200, 200));
            host.Arrange(new Rect(0, 0, 200, 200));
            host.UpdateLayout();
            var bitmap = new RenderTargetBitmap(200, 200, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(host);
            var pixels = new byte[200 * 200 * 4];
            bitmap.CopyPixels(pixels, 200 * 4, 0);
            var reds = 0; var greens = 0;
            for (var i = 0; i < pixels.Length; i += 4)
            {
                if (pixels[i+2] > 200 && pixels[i+1] < 40 && pixels[i] < 40) reds++;
                if (pixels[i+1] > 200 && pixels[i+2] < 40 && pixels[i] < 40) greens++;
            }
            Assert.True(reds > 100 && greens > 100,
                $"Actual WPF tile pixels must retain both image colors over {background}: red={reds}, green={greens}.");
            RayMeshGeometry3DHitTestResult? hit = null;
            VisualTreeHelper.HitTest(viewport, null, result =>
            {
                if (result is RayMeshGeometry3DHitTestResult ray) hit = ray;
                return HitTestResultBehavior.Stop;
            }, new PointHitTestParameters(new Point(100,100)));
            Assert.NotNull(hit);
            Assert.Same(mesh, hit!.MeshHit);
        }
    }

    [WpfFact]
    public void Curved_Image_Preserves_All_Uv_Corners_And_Outward_Faces()
    {
        var normal = SphereSceneGeometry.Anchor(0);
        var mesh = SphereSceneGeometry.Tile(normal,.28,.467);
        Assert.Equal(15,mesh.Positions.Count);
        Assert.Equal(16,mesh.TriangleIndices.Count / 3);
        Assert.Contains(new System.Windows.Point(0,0),mesh.TextureCoordinates);
        Assert.Contains(new System.Windows.Point(1,1),mesh.TextureCoordinates);
        foreach (var p in mesh.Positions) Assert.InRange(((Vector3D)p).Length,1.011999,1.012001);
        for (var i=0;i<mesh.TriangleIndices.Count;i+=3)
        {
            var a=mesh.Positions[mesh.TriangleIndices[i]];
            var b=mesh.Positions[mesh.TriangleIndices[i+1]];
            var c=mesh.Positions[mesh.TriangleIndices[i+2]];
            Assert.True(Vector3D.DotProduct(Vector3D.CrossProduct(b-a,c-a),(Vector3D)a)>0);
        }
        // Curvature must be real geometry, not a flat rectangle with subdivided UVs.
        var center=mesh.Positions[7];
        var chord=(Vector3D)(mesh.Positions[5]+(mesh.Positions[9]-mesh.Positions[5])*.5);
        Assert.True(((Vector3D)center).Length > chord.Length);
    }

    [WpfFact]
    public void Rotating_A_Near_Node_Behind_The_Globe_Reverses_Its_Luminance_Band()
    {
        var rotation=new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0,1,0),180));
        var point=new Point3D(.3,.1,.94);
        Assert.True(SphereNetworkDrawing.DepthBand(point.Z)>SphereNetworkDrawing.DepthBand(rotation.Transform(point).Z));
        var layout=SphereSceneLayout.ForSize(900,500);
        var projected=layout.Project(rotation.Transform(point));
        Assert.True(projected.X < layout.Center.X);
    }
}
