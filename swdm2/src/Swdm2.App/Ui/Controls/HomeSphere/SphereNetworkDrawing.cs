using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Swdm2.App.Ui.Controls.HomeSphere;

internal sealed record SpherePanelOutline(Point[] Outline, Point[] Links)
{
    internal double Hover { get; set; }
    internal StreamGeometry Shape { get; } = new();
}

/// <summary>One retained visual; decorative geometry never participates in input.</summary>
internal sealed class SphereNetworkDrawing : FrameworkElement
{
    private readonly Point3D[] _samples;
    private readonly Point3D[] _world;
    private readonly Point[] _screen;
    private readonly bool[] _path;
    private readonly Pen[] _pens = new Pen[8];
    private readonly Pen[] _brightPens = new Pen[8];
    private Brush _node = null!;
    private Brush _halo = null!;
    private Pen _rim = null!;
    private SphereSceneLayout _layout;
    private Point _center;
    private readonly RectangleGeometry _bounds = new();
    private readonly GeometryGroup _mask = new() { FillRule = FillRule.EvenOdd };
    internal List<SpherePanelOutline> Panels { get; } = new();
    private Pen _frame = null!;
    private Pen _activeFrame = null!;

    internal static readonly DependencyProperty FrontColorProperty = DependencyProperty.Register(
        "FrontColor", typeof(Color), typeof(SphereNetworkDrawing),
        new PropertyMetadata(Color.FromRgb(91, 215, 255), PaletteChanged));
    internal static readonly DependencyProperty BackColorProperty = DependencyProperty.Register(
        "BackColor", typeof(Color), typeof(SphereNetworkDrawing),
        new PropertyMetadata(Color.FromRgb(91, 156, 196), PaletteChanged));
    internal static readonly DependencyProperty NodeColorProperty = DependencyProperty.Register(
        "NodeColor", typeof(Color), typeof(SphereNetworkDrawing),
        new PropertyMetadata(Color.FromRgb(155, 234, 255), PaletteChanged));

    private static void PaletteChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e)
        => ((SphereNetworkDrawing)owner).RebuildPalette();

    internal SphereNetworkDrawing(SphereGeometry geometry)
    {
        IsHitTestVisible = false;
        _samples = new Point3D[geometry.Edges.Count * 5];
        _world = new Point3D[_samples.Length];
        _screen = new Point[_samples.Length];
        _path = new bool[geometry.Edges.Count];
        // Connected edge walks, rather than unrelated bright dashes.
        var connected = new HashSet<int> { 0 };
        for (var i = 0; i < _path.Length / 10; i++)
        {
            var found = false;
            for (var edge = 0; edge < _path.Length; edge++)
            {
                var (a,b) = geometry.Edges[edge];
                if (_path[edge] || !connected.Contains(a) && !connected.Contains(b)) continue;
                _path[edge] = true; connected.Add(a); connected.Add(b); found = true; break;
            }
            if (!found) break;
        }
        for (var edge = 0; edge < geometry.Edges.Count; edge++)
        {
            var (a, b) = geometry.Edges[edge];
            for (var j = 0; j <= 4; j++)
            {
                var v = (Vector3D)geometry.Positions[a] * (1 - j / 4d) + (Vector3D)geometry.Positions[b] * (j / 4d);
                v.Normalize();
                _samples[edge * 5 + j] = (Point3D)v;
            }
        }
        RebuildPalette();
        SetResourceReference(FrontColorProperty, "swdm-SphereFrontLineColor");
        SetResourceReference(BackColorProperty, "swdm-SphereBackLineColor");
        SetResourceReference(NodeColorProperty, "swdm-SphereNodeColor");
    }

    private void RebuildPalette()
    {
        var front = (Color)GetValue(FrontColorProperty);
        var back = (Color)GetValue(BackColorProperty);
        var node = (Color)GetValue(NodeColorProperty);
        // Palette alpha is deliberately replaced by the eight depth bands.
        // Only a theme change rebuilds these frozen resources, never a frame.
        for (var i = 0; i < 8; i++)
        {
            var depth = i / 7d;
            var color = i < 4 ? back : front;
            _pens[i] = FrozenPen(color, i < 4 ? 0.05 + depth * 0.08 : 0.12 + depth * 0.34, i < 4 ? 0.65 : 0.9);
            _brightPens[i] = FrozenPen(color, i < 4 ? 0.07 : 0.2 + depth * 0.32, i < 4 ? 0.65 : 1);
        }
        _node = FrozenBrush(node, .65);
        _halo = FrozenBrush(node, .12);
        _rim = FrozenPen(front, .20, 1);
        _frame = FrozenPen(front, .42, .8);
        _activeFrame = FrozenPen(front, .85, .8);
        InvalidateVisual();
    }

    internal static int DepthBand(double z) => Math.Clamp((int)Math.Round((z + 1) * 3.5), 0, 7);

    internal void Update(SphereSceneLayout layout, Transform3D transform)
    {
        _layout = layout;
        _center = layout.Project(transform.Transform(new Point3D()));
        for (var i = 0; i < _samples.Length; i++)
        {
            _world[i] = transform.Transform(_samples[i]);
            _screen[i] = layout.Project(_world[i]);
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        _bounds.Rect = new Rect(RenderSize);
        dc.PushClip(_bounds);
        _mask.Children.Clear();
        _mask.Children.Add(_bounds);
        foreach (var panel in Panels)
        {
            using (var context = panel.Shape.Open())
            {
                context.BeginFigure(panel.Outline[0], true, true);
                for (var i = 1; i < panel.Outline.Length; i++) context.LineTo(panel.Outline[i], true, false);
            }
            _mask.Children.Add(panel.Shape);
        }
        dc.PushClip(_mask);
        for (var edge = 0; edge < _path.Length; edge++)
            for (var segment = 0; segment < 4; segment++)
            {
                var i = edge * 5 + segment;
                var depth = (_world[i].Z + _world[i + 1].Z) / 2;
                var pen = (_path[edge] ? _brightPens : _pens)[DepthBand(depth)];
                dc.DrawLine(pen, _screen[i], _screen[i + 1]);
            }
        dc.DrawEllipse(null, _rim, _center, _layout.Radius, _layout.Radius);
        // Fifteen sparse nodes share the exact projected arc endpoints.
        for (var i = 0; i < 15; i++)
        {
            var sample = (i * 31 % _path.Length) * 5;
            if (_world[sample].Z < 0.15) continue;
            dc.DrawEllipse(_halo, null, _screen[sample], 3, 3);
            dc.DrawEllipse(_node, null, _screen[sample], 1.2, 1.2);
        }
        dc.Pop();
        foreach (var panel in Panels)
        {
            var pen = panel.Hover > .35 ? _activeFrame : _frame;
            dc.DrawGeometry(null, pen, panel.Shape);
            dc.DrawLine(pen, panel.Outline[0], panel.Links[0]);
            dc.DrawLine(pen, panel.Outline[6], panel.Links[1]);
            foreach (var corner in (ReadOnlySpan<int>)[0,4,6,10])
            {
                var point = panel.Outline[corner];
                var previous = panel.Outline[(corner + 11) % 12] - point;
                var next = panel.Outline[(corner + 1) % 12] - point;
                if (previous.Length > 0) { previous.Normalize(); dc.DrawLine(_activeFrame, point, point + previous * 6); }
                if (next.Length > 0) { next.Normalize(); dc.DrawLine(_activeFrame, point, point + next * 6); }
            }
        }
        dc.Pop();
    }

    private static Brush FrozenBrush(Color color, double opacity)
    {
        var brush = new SolidColorBrush(Color.FromArgb((byte)(opacity * 255), color.R, color.G, color.B));
        brush.Freeze(); return brush;
    }
    private static Pen FrozenPen(Color color, double opacity, double width)
    {
        var pen = new Pen(FrozenBrush(color, opacity), width); pen.Freeze(); return pen;
    }
}
