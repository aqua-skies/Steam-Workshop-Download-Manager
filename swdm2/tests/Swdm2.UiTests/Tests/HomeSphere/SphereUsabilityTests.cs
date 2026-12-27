using System.Collections.ObjectModel;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Media3D;
using Swdm2.App.Ui.Controls.HomeSphere;
using Xunit;

namespace Swdm2.UiTests.Tests.HomeSphere;

public sealed class SphereUsabilityTests
{
    private static T Field<T>(HomeSphereControl control, string name) =>
        (T)typeof(HomeSphereControl).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(control)!;

    [WpfFact]
    public void Same_Collection_Binding_Rebuilds_Complete_Image_And_Preserves_Identity()
    {
        var tiles = new ObservableCollection<SphereGameTile>();
        var control = new HomeSphereControl { GameTiles = tiles };
        var tile = new SphereGameTile { AppId = 4000, Title = "Garry's Mod" };
        tiles.Add(tile);
        var map = Field<Dictionary<MeshGeometry3D, SphereGameTile>>(control, "_meshTiles");
        var entry = Assert.Single(map);
        Assert.Same(tile, entry.Value);
        var mesh = entry.Key;
        Assert.Equal(15, mesh.Positions.Count);
        Assert.Equal(mesh.Positions.Count, mesh.TextureCoordinates.Count);
        Assert.Equal(new Point(0, 0), mesh.TextureCoordinates[0]);
        Assert.Equal(new Point(1, 1), mesh.TextureCoordinates[14]);
        Assert.Equal(new Point(1, 0), mesh.TextureCoordinates[4]);
        Assert.Equal(new Point(0, 1), mesh.TextureCoordinates[10]);
        Assert.True(mesh.Positions[0].Y > mesh.Positions[10].Y, "The top image UV remains above its bottom edge.");
        foreach (var index in mesh.TriangleIndices) Assert.InRange(index, 0, mesh.Positions.Count - 1);
        var a = mesh.Positions[mesh.TriangleIndices[0]];
        var b = mesh.Positions[mesh.TriangleIndices[1]];
        var c = mesh.Positions[mesh.TriangleIndices[2]];
        var normal = Vector3D.CrossProduct(b-a,c-a); normal.Normalize();
        Assert.True(normal.Z > 0, "The first real image faces the camera on the exposed sphere surface.");
        foreach (var point in mesh.Positions)
            Assert.Equal(1.012, ((Vector3D)point).Length,6);
        tiles.Clear();
        Assert.Empty(map);
        Assert.Equal(Visibility.Visible, ((System.Windows.Controls.TextBlock)control.FindName("EmptyHint")).Visibility);
    }

    [WpfFact]
    public void Each_Image_Mesh_Maps_To_Its_Own_Real_Game_And_Command_Receives_Tile()
    {
        var first = new SphereGameTile { AppId = 4000, Title = "Garry's Mod" };
        var second = new SphereGameTile { AppId = 730, Title = "Counter-Strike 2" };
        object? executed = null;
        var command = new TileCommand(p => executed = p);
        var control = new HomeSphereControl { GameTiles = new[] { first, second }, GameTileClicked = command };
        var map = Field<Dictionary<MeshGeometry3D, SphereGameTile>>(control, "_meshTiles");
        Assert.Equal(2, map.Count);
        foreach (var entry in map)
        {
            Assert.True(command.CanExecute(entry.Value));
            var buttons = Field<Dictionary<SphereGameTile,Button>>(control,"_focusButtons");
            Assert.True(buttons[entry.Value].Focusable);
            Assert.True(buttons[entry.Value].IsTabStop);
            buttons[entry.Value].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Same(entry.Value, executed);
        }
    }

    [WpfFact]
    public void Replacing_Collection_Detaches_Old_Notifications()
    {
        var oldTiles = new ObservableCollection<SphereGameTile>();
        var current = new ObservableCollection<SphereGameTile> { new() { AppId = 4000 } };
        var control = new HomeSphereControl { GameTiles = oldTiles };
        control.GameTiles = current;
        var models = Field<Model3DGroup>(control, "_tileModels");
        Assert.Equal(2,models.Children.Count);
        var model = models.Children[1];
        oldTiles.Add(new SphereGameTile { AppId = 730 });
        Assert.Equal(2,models.Children.Count);
        Assert.Same(model, models.Children[1]);
    }

    private sealed class TileCommand(Action<object?> execute) : ICommand
    {
        public bool CanExecute(object? parameter) => parameter is SphereGameTile { AppId: > 0 };
        public void Execute(object? parameter) => execute(parameter);
        public event EventHandler? CanExecuteChanged { add { } remove { } }
    }
}
