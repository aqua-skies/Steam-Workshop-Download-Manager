using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Media3D;
using Swdm2.App.Ui.Controls.HomeSphere;
using Swdm2.App.Ui.Controls;
using Xunit;

namespace Swdm2.UiTests.Tests.HomeSphere;

public sealed class SphereNetworkInteractionTests
{
    private static T Field<T>(HomeSphereControl c,string name) => (T)typeof(HomeSphereControl)
        .GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(c)!;
    private static void Set(HomeSphereControl c,string name,object value) => typeof(HomeSphereControl)
        .GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(c,value);
    private static void Frame(HomeSphereControl c,double now,double dt) => typeof(HomeSphereControl)
        .GetMethod("AdvanceFrame",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(c,new object[] { now,dt });

    [WpfFact]
    public void Network_Contains_Thin_Edge_Meshes_Not_A_Filled_Sphere_Within_Budget()
    {
        var geometry = IcosahedronGeometry.Generate(2);
        Assert.InRange(geometry.Positions.Count,160,200);
        Assert.InRange(geometry.Edges.Count,480,600);
        var front = SphereSceneGeometry.Lines(geometry,true,600);
        var back = SphereSceneGeometry.Lines(geometry,false,600);
        Assert.Equal(geometry.Edges.Count*8,(front.TriangleIndices.Count+back.TriangleIndices.Count)/3);
        Assert.True((front.TriangleIndices.Count+back.TriangleIndices.Count+SphereSceneGeometry.Nodes(geometry,600).TriangleIndices.Count)/3 < 8000);
        Assert.True(front.IsFrozen && back.IsFrozen);
        var c = new HomeSphereControl();
        var network = Field<Model3DGroup>(c,"_networkModels");
        Assert.Empty(network.Children);
        Assert.False(Field<SphereNetworkDrawing>(c,"_networkDrawing").IsHitTestVisible);
        Assert.All(network.Children.Cast<GeometryModel3D>(),model => Assert.IsType<EmissiveMaterial>(model.Material));
        // Tubes use eight independent ring vertices per edge, not the unit sphere's indexed triangular faces.
        Assert.Equal(0,front.Positions.Count%8);
    }
    [WpfFact]
    public void Hover_Delays_Details_Allows_Entering_Card_And_Clamps_To_Scene()
    {
        var tile = new SphereGameTile { AppId = 4000,Title = "Garry's Mod" };
        var c = new HomeSphereControl { GameTiles = new[] { tile } };
        c.Measure(new Size(810,370)); c.Arrange(new Rect(0,0,810,370)); c.UpdateLayout();
        Set(c,"_hoveredTile",tile); Set(c,"_hoverSince",0.0);
        var bubble = (Border)c.FindName("GameBubble");
        Frame(c,0.159,0.016);
        Assert.Equal(Visibility.Collapsed,bubble.Visibility);
        Frame(c,0.161,0.016);
        Assert.Equal(Visibility.Visible,bubble.Visibility);
        Assert.Equal("Garry's Mod",((TextBlock)c.FindName("GameBubbleText")).Text);
        Assert.Equal("AppId 4000",((TextBlock)c.FindName("GameBubbleAppId")).Text);
        Set(c,"_hoveredTile",null!); Set(c,"_closeAt",0.3); Set(c,"_bubbleEntered",true);
        Frame(c,0.5,0.05);
        Assert.True(Field<bool>(c,"_bubbleWanted"));
        Assert.True(Canvas.GetLeft(bubble)>=12 && Canvas.GetTop(bubble)>=12);
        Set(c,"_bubbleEntered",false);
        Frame(c,0.6,0.05); Frame(c,0.7,0.05);
        Assert.False(Field<bool>(c,"_bubbleWanted"));
        Assert.Equal(Visibility.Collapsed,bubble.Visibility);
        var point = HomeSphereControl.ClampDetail(new Point(1000,-50),new Size(260,240),new Size(810,370));
        Assert.InRange(point.X,12,810-260-12); Assert.InRange(point.Y,12,370-240-12);
    }
    [WpfFact]
    public void Exact_Viewport_Coordinates_Hit_Front_Game_Through_Decoration_And_Reject_Back()
    {
        var tile = new SphereGameTile { AppId = 4000,Title = "Garry's Mod" };
        var c = new HomeSphereControl { GameTiles = new[] { tile } };
        c.Measure(new Size(900,500)); c.Arrange(new Rect(0,0,900,500)); c.UpdateLayout();
        var viewport = (Viewport3D)c.FindName("SphereHost");
        var anchor = Field<Dictionary<SphereGameTile,Vector3D>>(c,"_anchors")[tile];
        var root = Field<ModelVisual3D>(c,"_sphereRoot");
        var world = root.Transform.Transform(new Point3D(anchor.X*1.02,anchor.Y*1.02,anchor.Z*1.02));
        var point = new Point((world.X+1)*viewport.Width/2,(1-world.Y)*viewport.Height/2);
        var method = typeof(HomeSphereControl).GetMethod("HitTestTile",BindingFlags.Instance|BindingFlags.NonPublic)!;
        Assert.Same(tile,method.Invoke(c,new object[] { point }));
        root.Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0,1,0),180));
        world = root.Transform.Transform(new Point3D(anchor.X*1.02,anchor.Y*1.02,anchor.Z*1.02));
        point = new Point((world.X+1)*viewport.Width/2,(1-world.Y)*viewport.Height/2);
        Assert.Null(method.Invoke(c,new object[] { point }));
    }
    [WpfFact]
    public void Parallax_Remains_Bounded_And_Reduced_Motion_Stops_Idle_And_Parallax()
    {
        var c = new HomeSphereControl();
        c.Measure(new Size(900,500)); c.Arrange(new Rect(0,0,900,500));
        Set(c,"_parallaxTarget",new Vector(4,0));
        for (var i=0;i<30;i++) Frame(c,i/60.0,1/60.0);
        Assert.InRange(Field<Vector>(c,"_parallaxCurrent").Length,0,4);
        var old = MotionPreferences.UserReducedMotion;
        try
        {
            MotionPreferences.UserReducedMotion = true;
            var idle = c.IdleTime;
            Frame(c,1,0.05);
            Assert.Equal(idle,c.IdleTime);
            Assert.Equal(0,Field<Vector>(c,"_parallaxCurrent").Length);
            Assert.Equal(0,Field<TranslateTransform3D>(c,"_parallax").OffsetX);
        }
        finally { MotionPreferences.UserReducedMotion = old; }
    }
    [WpfFact]
    public void Repeated_Start_Offscreen_Does_Not_Create_Clock_And_Unload_Detaches_Collection()
    {
        var tiles = new System.Collections.ObjectModel.ObservableCollection<SphereGameTile> { new() { AppId = 4000 } };
        var c = new HomeSphereControl { GameTiles = tiles };
        c.StartAnimation(); c.StartAnimation();
        Assert.False(Field<bool>(c,"_clockRunning"));
        Assert.Null(Field<object?>(c,"_softwareClock"));
        c.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
        var models = Field<Model3DGroup>(c,"_tileModels");
        Assert.Equal(2,models.Children.Count);
        var model = models.Children[1];
        tiles.Add(new SphereGameTile { AppId = 730 });
        Assert.Equal(2,models.Children.Count);
        Assert.Same(model,models.Children[1]);
    }
}
