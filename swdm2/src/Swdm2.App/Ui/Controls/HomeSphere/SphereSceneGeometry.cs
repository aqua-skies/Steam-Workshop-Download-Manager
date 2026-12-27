using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Swdm2.App.Ui.Controls.HomeSphere;

/// <summary>Screen framing and batched geometry shared by rendering and geometric regression tests.</summary>
internal readonly record struct SphereSceneLayout(double Radius, Point Center)
{
    public Rect Viewport => new(Center.X - Radius, Center.Y - Radius, Radius * 2, Radius * 2);
    public static SphereSceneLayout ForSize(double width, double height)
    {
        var r = Math.Max(0.62 * width, 1.05 * height);
        return new SphereSceneLayout(r, new Point(width + 0.10 * r, -0.10 * r));
    }
    public Point Project(Point3D point) => new(Center.X + point.X * Radius, Center.Y - point.Y * Radius);
}

internal static class SphereSceneGeometry
{
    public static MeshGeometry3D Lines(SphereGeometry geometry, bool front, double radius)
    {
        var mesh = new MeshGeometry3D();
        var thickness = (front ? 0.50 : 0.35) / Math.Max(1, radius);
        foreach (var (a, b) in geometry.Edges)
        {
            var start = geometry.Positions[a];
            var end = geometry.Positions[b];
            if ((start.Z + end.Z >= 0) != front) continue;
            var direction = end - start; direction.Normalize();
            var side = Vector3D.CrossProduct(direction, new Vector3D(0, 0, 1));
            if (side.LengthSquared < 0.001) side = Vector3D.CrossProduct(direction, new Vector3D(0, 1, 0));
            side.Normalize(); side *= thickness;
            var up = Vector3D.CrossProduct(direction, side); up.Normalize(); up *= thickness;
            var ring = new[] { side, up, -side, -up };
            var offset = mesh.Positions.Count;
            foreach (var vector in ring) mesh.Positions.Add(start + vector);
            foreach (var vector in ring) mesh.Positions.Add(end + vector);
            for (var j = 0; j < 4; j++)
            {
                var k = (j + 1) % 4;
                foreach (var index in new[] { j, k, j + 4, k, k + 4, j + 4 }) mesh.TriangleIndices.Add(offset + index);
            }
        }
        mesh.Freeze();
        return mesh;
    }
    public static MeshGeometry3D Nodes(SphereGeometry geometry, double radius)
    {
        var mesh = new MeshGeometry3D();
        var s = 1.8 / Math.Max(1, radius);
        for (var i = 0; i < geometry.Positions.Count; i += 7)
        {
            var center = geometry.Positions[i];
            var offset = mesh.Positions.Count;
            foreach (var v in new[] { new Vector3D(s,0,0), new Vector3D(-s,0,0), new Vector3D(0,s,0),
                new Vector3D(0,-s,0), new Vector3D(0,0,s), new Vector3D(0,0,-s) }) mesh.Positions.Add(center + v);
            foreach (var index in new[] { 0,2,4, 2,1,4, 1,3,4, 3,0,4, 2,0,5, 1,2,5, 3,1,5, 0,3,5 })
                mesh.TriangleIndices.Add(offset + index);
        }
        mesh.Freeze();
        return mesh;
    }
    public static Vector3D Anchor(int index)
    {
        // Six distinct front anchors lie on the exposed lower-left surface. Others remain real back-side entries.
        var anchors = new[] { (-0.58,-0.48), (-0.30,-0.62), (-0.83,-0.28),
            (-0.53,-0.18), (-0.20,-0.22), (-0.82,-0.47) };
        var (x,y) = anchors[index % anchors.Length];
        return new Vector3D(x, y, Math.Sqrt(1 - x*x - y*y) * (index < 6 ? 1 : -1));
    }
    public static MeshGeometry3D Tile(Vector3D normal, double width, double aspect, double radius = 1.012)
    {
        var right = Vector3D.CrossProduct(new Vector3D(0,1,0), normal); right.Normalize();
        var up = Vector3D.CrossProduct(normal, right); up.Normalize();
        var mesh = new MeshGeometry3D();
        for (var y = 0; y <= 2; y++)
            for (var x = 0; x <= 4; x++)
            {
                var u = x / 4d; var v = y / 2d;
                var point = normal + right * ((u - .5) * width) + up * ((.5 - v) * width * aspect);
                point.Normalize(); point *= radius;
                mesh.Positions.Add((Point3D)point);
                mesh.TextureCoordinates.Add(new Point(u,v));
            }
        for (var y = 0; y < 2; y++)
            for (var x = 0; x < 4; x++)
            {
                var i = y * 5 + x;
                foreach (var index in new[] { i,i+5,i+6,i,i+6,i+1 }) mesh.TriangleIndices.Add(index);
            }
        mesh.Freeze();
        return mesh;
    }
}
