using System.Collections.Specialized;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

namespace Swdm2.App.Ui.Controls.HomeSphere;

/// <summary>Clipped network globe: batched edges, real spherical image anchors and a separate interactive glass layer.</summary>
public partial class HomeSphereControl : UserControl
{
    private readonly SphereGeometry _geometry = IcosahedronGeometry.Generate(2);
    private readonly SphereNetworkDrawing _networkDrawing;
    private readonly Dictionary<SphereGameTile, TranslateTransform3D> _tileLift = new();
    private readonly List<Action> _detachTileDownloads = new();
    private readonly ConditionalWeakTable<BitmapSource, object> _failedDownloads = new();
    private bool _watchTileDownloads;
    private readonly Dictionary<SphereGameTile, double> _tileHover = new();
    private readonly Dictionary<SphereGameTile, SpherePanelOutline> _outlines = new();
    private bool _sceneSuspended;
    private readonly ModelVisual3D _sphereRoot = new();
    private readonly Model3DGroup _networkModels = new();
    private readonly Model3DGroup _tileModels = new();
    private readonly Dictionary<MeshGeometry3D, SphereGameTile> _meshTiles = new();
    private readonly Dictionary<SphereGameTile, Vector3D> _anchors = new();
    private readonly Dictionary<SphereGameTile, Button> _focusButtons = new();
    private readonly AxisAngleRotation3D _yawRotation = new(new Vector3D(0,1,0), 0);
    private readonly AxisAngleRotation3D _pitchRotation = new(new Vector3D(1,0,0), 0);
    private readonly Stopwatch _watch = Stopwatch.StartNew();
    private readonly TranslateTransform3D _parallax = new();
    private Vector _parallaxTarget;
    private Vector _parallaxCurrent;
    private SphereSceneLayout _layout;
    private INotifyCollectionChanged? _observedTiles;
    private DispatcherTimer? _softwareClock;
    private Window? _window;
    private bool _clockRunning;
    private bool _isDragging;
    private bool _dragged;
    private bool _bubbleEntered;
    private Point _pressedMouse;
    private Point _lastMouse;
    private double _orbitYaw;
    private double _orbitPitch;
    private double _idleTime;
    private double _lastFrame;
    private double _hoverSince;
    private double _closeAt = double.PositiveInfinity;
    private double _resumeAt;
    private double _motionGain = 1;
    private double _bubbleAlpha;
    private bool _bubbleWanted;
    private SphereGameTile? _hoveredTile;
    private SphereGameTile? _detailTile;
    public long FrameCount { get; private set; }
    public event EventHandler? FrameRendered;
    public double IdleTime => _idleTime;
    public double FrameDelta { get; private set; }
    public bool InteractionPaused => _isDragging || _hoveredTile is not null || _bubbleEntered || GameBubble.IsKeyboardFocusWithin;

    public static readonly DependencyProperty GameTilesProperty = DependencyProperty.Register(
        nameof(GameTiles), typeof(IReadOnlyList<SphereGameTile>), typeof(HomeSphereControl), new PropertyMetadata(null, OnGameTilesChanged));
    public IReadOnlyList<SphereGameTile>? GameTiles
    {
        get => (IReadOnlyList<SphereGameTile>?)GetValue(GameTilesProperty);
        set => SetValue(GameTilesProperty, value);
    }
    public static readonly DependencyProperty GameTileClickedProperty = DependencyProperty.Register(
        nameof(GameTileClicked), typeof(ICommand), typeof(HomeSphereControl), new PropertyMetadata(null));
    public ICommand? GameTileClicked
    {
        get => (ICommand?)GetValue(GameTileClickedProperty);
        set => SetValue(GameTileClickedProperty, value);
    }

    /// <summary>Measured bounds of foreground page chrome, in this control's coordinates.</summary>
    public static readonly DependencyProperty DetailExclusionBoundsProperty = DependencyProperty.Register(
        nameof(DetailExclusionBounds),typeof(Rect),typeof(HomeSphereControl),
        new PropertyMetadata(Rect.Empty,(d,_) => ((HomeSphereControl)d).PlaceBubble()));
    public Rect DetailExclusionBounds
    {
        get => (Rect)GetValue(DetailExclusionBoundsProperty);
        set => SetValue(DetailExclusionBoundsProperty,value);
    }

    public HomeSphereControl()
    {
        InitializeComponent();
        _networkDrawing = new SphereNetworkDrawing(_geometry);
        SceneRoot.Children.Insert(0, _networkDrawing);
        SphereHost.Camera = new OrthographicCamera(new Point3D(0,0,3), new Vector3D(0,0,-3), new Vector3D(0,1,0), 2);
        var transform = new Transform3DGroup();
        transform.Children.Add(new RotateTransform3D(_yawRotation));
        transform.Children.Add(new RotateTransform3D(_pitchRotation));
        transform.Children.Add(_parallax);
        _sphereRoot.Transform = transform;
        var scene = new Model3DGroup();
        scene.Children.Add(_networkModels);
        scene.Children.Add(_tileModels);
        _sphereRoot.Content = scene;
        SphereHost.Children.Add(_sphereRoot);
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        IsVisibleChanged += (_, _) => SynchronizeClock();
        SizeChanged += (_, _) => LayoutScene();
        LayoutScene();
    }
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _watchTileDownloads = true;
        ObserveTiles();
        LayoutScene();
        _window = Window.GetWindow(this);
        if (_window is not null) _window.StateChanged += WindowStateChanged;
        MotionPreferences.Changed += MotionChanged;
        SynchronizeClock();
    }
    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _watchTileDownloads = false;
        DetachTileDownloads();
        StopClock();
        if (_observedTiles is not null) _observedTiles.CollectionChanged -= TilesChanged;
        _observedTiles = null;
        if (_window is not null) _window.StateChanged -= WindowStateChanged;
        _window = null;
        MotionPreferences.Changed -= MotionChanged;
        _isDragging = false;
        _parallaxTarget = _parallaxCurrent = new Vector();
        _parallax.OffsetX = _parallax.OffsetY = 0;
        if (IsMouseCaptured) ReleaseMouseCapture();
        HideDetailsImmediately();
    }
    private void WindowStateChanged(object? sender, EventArgs e) => SynchronizeClock();
    private void MotionChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(() => MotionChanged(sender, e))); return; }
        if (MotionPreferences.ReduceMotion)
        {
            _yawRotation.Angle = _orbitYaw;
            _pitchRotation.Angle = _orbitPitch;
            BubbleOffset.Y = 0;
            _parallaxCurrent = _parallaxTarget = new Vector();
            _parallax.OffsetX = _parallax.OffsetY = 0;
            foreach (var lift in _tileLift.Values)
                lift.OffsetX = lift.OffsetY = lift.OffsetZ = 0;
            UpdateNetworkDrawing();
            UpdateTileFocusBounds();
        }
    }
    /// <summary>Idempotent; Rendering and the software clock are mutually exclusive.</summary>
    public void StartAnimation() { _sceneSuspended = false; SynchronizeClock(); }
    public void SuspendAnimation() { _sceneSuspended = true; StopClock(); HideDetailsImmediately(); }
    private void SynchronizeClock()
    {
        var active = !_sceneSuspended && IsLoaded && IsVisible && _window?.WindowState != WindowState.Minimized;
        if (!active) { StopClock(); return; }
        if (_clockRunning) return;
        _clockRunning = true;
        _lastFrame = _watch.Elapsed.TotalSeconds;
        if ((RenderCapability.Tier >> 16) == 0)
        {
            _softwareClock = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(1000.0/30) };
            _softwareClock.Tick += OnRender;
            _softwareClock.Start();
        }
        else CompositionTarget.Rendering += OnRender;
    }
    private void StopClock()
    {
        CompositionTarget.Rendering -= OnRender;
        if (_softwareClock is not null)
        {
            _softwareClock.Stop(); _softwareClock.Tick -= OnRender; _softwareClock = null;
        }
        _clockRunning = false;
    }
    private static void OnGameTilesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (HomeSphereControl)d;
        control.ObserveTiles();
        control.AssignTiles();
    }
    private void ObserveTiles()
    {
        if (_observedTiles is not null) _observedTiles.CollectionChanged -= TilesChanged;
        _observedTiles = GameTiles as INotifyCollectionChanged;
        if (_observedTiles is not null) _observedTiles.CollectionChanged += TilesChanged;
    }
    private void TilesChanged(object? sender, NotifyCollectionChangedEventArgs e) => AssignTiles();
    private void LayoutScene()
    {
        if (SphereHost is null) return;
        _layout = SphereSceneLayout.ForSize(Math.Max(1, ActualWidth), Math.Max(1, ActualHeight));
        var rect = _layout.Viewport;
        SphereHost.Width = rect.Width; SphereHost.Height = rect.Height;
        Canvas.SetLeft(SphereHost, rect.X); Canvas.SetTop(SphereHost, rect.Y);
        _networkModels.Children.Clear();
        MaterialResources.Children.Clear();
        _networkDrawing.Update(_layout, _sphereRoot.Transform);
        AssignTiles();
        PlaceBubble();
    }
    private GeometryModel3D NetworkModel(MeshGeometry3D geometry, string resource)
    {
        // A retained resource host gives materials live DynamicResource updates when the theme changes.
        var resourceHost = new Border();
        resourceHost.SetResourceReference(Border.BackgroundProperty, resource);
        MaterialResources.Children.Add(resourceHost);
        var material = new EmissiveMaterial();
        BindingOperations.SetBinding(material, EmissiveMaterial.BrushProperty, new Binding("Background") { Source = resourceHost });
        return new GeometryModel3D(geometry, material) { BackMaterial = material };
    }
    private void AssignTiles()
    {
        if (GameBubble is null) return;
        DetachTileDownloads();
        HideDetailsImmediately();
        _tileModels.Children.Clear(); _tileLift.Clear(); _tileHover.Clear(); _outlines.Clear(); _meshTiles.Clear(); _anchors.Clear(); _focusButtons.Clear();
        TileFocusLayer.Children.Clear();
        var tiles = GameTiles?.Where(t => t.AppId > 0).DistinctBy(t => t.AppId).Take(12).ToArray() ?? Array.Empty<SphereGameTile>();
        EmptyHint.Visibility = tiles.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        for (var i = 0; i < tiles.Length; i++)
        {
            var tile = tiles[i];
            var normal = SphereSceneGeometry.Anchor(i);
            var right = Vector3D.CrossProduct(new Vector3D(0,1,0), normal); right.Normalize();
            var aspect = tile.SurfaceAspect(normal, right);
            // Before first measure (or during a transient zero-size layout), pixel width
            // must not turn into a hemisphere-wide curved panel.
            var width = Math.Min(.5, 156 / Math.Max(1, _layout.Radius) * Math.Min(1.2, 1 / Math.Max(0.01, Math.Abs(right.X))));
            var mesh = SphereSceneGeometry.Tile(normal, width, aspect);
            var failed = tile.Icon is BitmapSource source && _failedDownloads.TryGetValue(source, out _);
            var brush = !failed && tile.HasUsableImage ? new ImageBrush(tile.Icon!) { Stretch = Stretch.Fill } : CreateTitleBrush(tile.Title);
            var lift = new TranslateTransform3D();
            _tileLift[tile] = lift; _tileHover[tile] = 0;
            _outlines[tile] = new SpherePanelOutline(new Point[12], new Point[2]);
            var baseMesh = SphereSceneGeometry.Tile(normal, width * 1.025, aspect * 1.025, 1.009);
            var baseBrush = new SolidColorBrush(Color.FromRgb(8, 28, 48)); baseBrush.Freeze();
            _tileModels.Children.Add(new GeometryModel3D(baseMesh, CreateOpaqueTileMaterial(baseBrush)) { Transform = lift });
            var material = CreateOpaqueTileMaterial(brush);
            _tileModels.Children.Add(new GeometryModel3D(mesh, material) { Transform = lift });
            if (!failed && _watchTileDownloads && tile.Icon is BitmapSource { IsDownloading: true } bitmap)
                WatchTileDownload(tile, bitmap, (EmissiveMaterial)material.Children[1]);
            _meshTiles.Add(mesh, tile); _anchors.Add(tile, normal);
            var button = new Button { Style = (Style)SceneRoot.FindResource("TileFocusStyle"), Tag = tile, Focusable = true };
            AutomationProperties.SetAutomationId(button, $"SphereHome_GameTile_{tile.AppId}");
            AutomationProperties.SetName(button, $"{tile.Title}，进入游戏主页");
            button.Click += TileButton_Click;
            button.MouseEnter += TileButton_MouseEnter;
            button.MouseLeave += TileButton_MouseLeave;
            button.GotKeyboardFocus += TileButton_GotKeyboardFocus;
            button.LostKeyboardFocus += TileButton_LostKeyboardFocus;
            // Pointer input uses exact 3D mesh hits; this overlay only supplies keyboard access and focus indication.
            button.IsHitTestVisible = false;
            TileFocusLayer.Children.Add(button); _focusButtons.Add(tile, button);
        }
        UpdateNetworkDrawing();
        UpdateTileFocusBounds();
    }
    private void DetachTileDownloads()
    {
        while (_detachTileDownloads.Count > 0) _detachTileDownloads[^1]();
    }

    private void WatchTileDownload(SphereGameTile tile, BitmapSource bitmap, EmissiveMaterial emission)
    {
        void Detach()
        {
            bitmap.DownloadCompleted -= Completed;
            bitmap.DownloadFailed -= Failed;
            bitmap.DecodeFailed -= Failed;
            _detachTileDownloads.Remove(Detach);
        }
        void Completed(object? sender, EventArgs args)
        {
            Detach();
            if (tile.HasUsableImage)
                emission.Brush = new ImageBrush(bitmap) { Stretch = Stretch.Fill };
        }
        void Failed(object? sender, ExceptionEventArgs args)
        {
            Detach();
            _failedDownloads.GetOrCreateValue(bitmap);
        }

        _detachTileDownloads.Add(Detach);
        bitmap.DownloadCompleted += Completed;
        bitmap.DownloadFailed += Failed;
        bitmap.DecodeFailed += Failed;
    }

    private static MaterialGroup CreateOpaqueTileMaterial(Brush brush)
    {
        // Emission alone adds to the scene behind it, washing images out over Light backgrounds.
        // Black diffuse establishes an opaque surface without adding lighting to the original image.
        var material = new MaterialGroup();
        material.Children.Add(new DiffuseMaterial(Brushes.Black));
        material.Children.Add(new EmissiveMaterial(brush));
        return material;
    }
    private static Brush CreateTitleBrush(string title)
    {
        var label = new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center,
            Width = 240, Padding = new Thickness(12), FontSize = 22 };
        label.SetResourceReference(TextBlock.ForegroundProperty, "swdm-TextPrimaryBrush");
        label.SetResourceReference(TextBlock.BackgroundProperty, "swdm-GlassReadingBrush");
        return new VisualBrush(label);
    }
    private Point3D World(Point3D point) => _sphereRoot.Transform.Transform(point);
    private bool FrontFacing(SphereGameTile tile)
    {
        if (!_anchors.TryGetValue(tile, out var normal)) return false;
        return _sphereRoot.Transform.Transform(normal).Z > 0.08;
    }
    private Rect TileBounds(MeshGeometry3D mesh)
    {
        var result = Rect.Empty;
        foreach (var p in mesh.Positions) result.Union(_layout.Project(World(TilePoint(mesh, p))));
        return result;
    }
    private Point3D TilePoint(MeshGeometry3D mesh, Point3D point)
    {
        if (_meshTiles.TryGetValue(mesh, out var tile) && _tileLift.TryGetValue(tile, out var lift)) return lift.Transform(point);
        return point;
    }
    private void UpdateTileFocusBounds()
    {
        foreach (var (mesh, tile) in _meshTiles)
        {
            var button = _focusButtons[tile];
            var bounds = TileBounds(mesh);
            var visible = FrontFacing(tile) && bounds.IntersectsWith(new Rect(0,0,Math.Max(1,ActualWidth),Math.Max(1,ActualHeight)));
            button.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            button.Width = bounds.Width; button.Height = bounds.Height;
            Canvas.SetLeft(button, bounds.X); Canvas.SetTop(button, bounds.Y);
        }
    }
    private void OnRender(object? sender, EventArgs e)
    {
        var now = _watch.Elapsed.TotalSeconds;
        var dt = Math.Clamp(now - _lastFrame, 0, 0.05); _lastFrame = now;
        AdvanceFrame(now, dt);
    }
    private void AdvanceFrame(double now, double dt)
    {
        FrameDelta = dt;
        var paused = InteractionPaused || now < _resumeAt;
        _motionGain = Approach(_motionGain, paused ? 0 : 1, dt / (paused ? 0.18 : 0.6));
        if (!MotionPreferences.ReduceMotion && !_isDragging) _idleTime += dt * _motionGain;
        var reduced = MotionPreferences.ReduceMotion;
        var parallaxTarget = _isDragging || reduced ? new Vector() : _parallaxTarget;
        _parallaxCurrent = reduced ? new Vector() : _parallaxCurrent + (parallaxTarget-_parallaxCurrent)*(1-Math.Exp(-dt/0.06));
        _parallax.OffsetX = _parallaxCurrent.X / Math.Max(1,_layout.Radius);
        _parallax.OffsetY = -_parallaxCurrent.Y / Math.Max(1,_layout.Radius);
        _yawRotation.Angle = _orbitYaw + (reduced ? 0 : 3 * Math.Sin(_idleTime * 2*Math.PI/21));
        _pitchRotation.Angle = _orbitPitch + (reduced ? 0 : Math.Sin(_idleTime * 2*Math.PI/27));
        if (_hoveredTile is not null && now - _hoverSince >= 0.160 && !_isDragging) ShowDetails(_hoveredTile);
        if (now >= _closeAt && !_bubbleEntered && !GameBubble.IsKeyboardFocusWithin)
        { _bubbleWanted = false; _closeAt = double.PositiveInfinity; }
        _bubbleAlpha = Approach(_bubbleAlpha, _bubbleWanted ? 1 : 0, dt / (_bubbleWanted ? 0.18 : 0.10));
        GameBubble.Opacity = _bubbleAlpha;
        BubbleOffset.Y = reduced ? 0 : 6 * (1 - _bubbleAlpha) - Math.Sin(_bubbleAlpha * Math.PI) * 1.5;
        if (!_bubbleWanted && _bubbleAlpha <= 0) GameBubble.Visibility = Visibility.Collapsed;
        foreach (var tile in _anchors.Keys)
        {
            var target = ReferenceEquals(tile, _hoveredTile) || ReferenceEquals(tile, _detailTile) && _bubbleWanted ? 1d : 0d;
            var value = reduced ? target : Approach(_tileHover[tile], target, dt / .18);
            _tileHover[tile] = value;
            var n = _anchors[tile]; var lift = _tileLift[tile];
            var distance = reduced ? 0 : value * 2 / Math.Max(1, _layout.Radius);
            lift.OffsetX = n.X * distance; lift.OffsetY = n.Y * distance; lift.OffsetZ = n.Z * distance;
        }
        UpdateNetworkDrawing();
        UpdateTileFocusBounds();
        if (_bubbleWanted) PlaceBubble();
        FrameCount++; FrameRendered?.Invoke(this, EventArgs.Empty);
    }
    private void UpdateNetworkDrawing()
    {
        _networkDrawing.Update(_layout, _sphereRoot.Transform);
        _networkDrawing.Panels.Clear();
        foreach (var (mesh, tile) in _meshTiles)
        {
            if (!FrontFacing(tile)) continue;
            var panel = _outlines[tile];
            var outline = panel.Outline;
            ReadOnlySpan<int> boundary = [0,1,2,3,4,9,14,13,12,11,10,5];
            for (var i = 0; i < boundary.Length; i++) outline[i] = _layout.Project(World(TilePoint(mesh,mesh.Positions[boundary[i]])));
            var links = panel.Links;
            for (var corner = 0; corner < 2; corner++)
            {
                var point = outline[corner == 0 ? 0 : 6];
                var best = double.PositiveInfinity;
                foreach (var node in _geometry.Positions)
                {
                    var world = World(node); if (world.Z < 0) continue;
                    var projected = _layout.Project(world); var distance = (projected-point).LengthSquared;
                    if (distance < best) { best = distance; links[corner] = projected; }
                }
            }
            panel.Hover = _tileHover[tile];
            _networkDrawing.Panels.Add(panel);
        }
    }
    private static double Approach(double current, double target, double amount) =>
        current < target ? Math.Min(target, current + amount) : Math.Max(target, current - amount);
    private void SetHover(SphereGameTile? tile)
    {
        if (ReferenceEquals(tile, _hoveredTile)) return;
        _hoveredTile = tile;
        var now = _watch.Elapsed.TotalSeconds;
        if (tile is not null) { _hoverSince = now; _closeAt = double.PositiveInfinity; }
        else
        {
            _closeAt = now + 0.140;
            _resumeAt = now;
        }
    }
    private void ShowDetails(SphereGameTile tile)
    {
        if (!FrontFacing(tile)) return;
        GameBubble.Visibility = Visibility.Visible;
        if (!ReferenceEquals(_detailTile, tile))
        {
            _detailTile = tile;
            GameBubbleText.Text = tile.Title;
            GameBubbleImage.Source = tile.Icon;
            GameBubbleImage.Visibility = tile.Icon is null ? Visibility.Collapsed : Visibility.Visible;
            GameBubbleAppId.Text = $"AppId {tile.AppId}";
            GameBubble.Measure(new Size(Math.Max(1, Math.Min(248,ActualWidth-24)), double.PositiveInfinity));
        }
        _bubbleWanted = true;
        GameBubble.Visibility = Visibility.Visible;
        PlaceBubble();
    }
    private void HideDetailsImmediately()
    {
        _hoveredTile = _detailTile = null; _bubbleEntered = false; _bubbleWanted = false; _bubbleAlpha = 0;
        GameBubble.Visibility = Visibility.Collapsed; GameBubble.Opacity = 0;
        _closeAt = double.PositiveInfinity;
    }
    private void PlaceBubble()
    {
        if (_detailTile is null || !_anchors.TryGetValue(_detailTile, out var normal)) return;
        var anchor = _layout.Project(World(new Point3D(normal.X*1.02,normal.Y*1.02,normal.Z*1.02)));
        var width = Math.Max(1, Math.Min(248,ActualWidth - 24));
        GameBubble.Width = width;
        GameBubble.MaxHeight = Math.Max(1, ActualHeight - 24);
        GameBubble.Measure(new Size(width,GameBubble.MaxHeight));
        var height = GameBubble.DesiredSize.Height;
        var mesh = _meshTiles.FirstOrDefault(pair => ReferenceEquals(pair.Value,_detailTile)).Key;
        var tileBounds = mesh is null ? new Rect(anchor,new Size()) : TileBounds(mesh);
        var desired = new Point(tileBounds.Right + 14, anchor.Y - height/2);
        if (desired.X + width > ActualWidth - 12) desired.X = tileBounds.Left - width - 14;
        var clamped = PlaceDetail(desired,new Size(width,height),new Size(ActualWidth,ActualHeight),DetailExclusionBounds);
        Canvas.SetLeft(GameBubble,clamped.X); Canvas.SetTop(GameBubble,clamped.Y);
    }
    internal static Point ClampDetail(Point desired, Size detail, Size scene) => new(
        Math.Clamp(desired.X,12,Math.Max(12,scene.Width-detail.Width-12)),
        Math.Clamp(desired.Y,12,Math.Max(12,scene.Height-detail.Height-12)));
    internal static Point PlaceDetail(Point desired,Size detail,Size scene,Rect exclusion)
    {
        var first = ClampDetail(desired,detail,scene);
        if (exclusion.IsEmpty || !new Rect(first,detail).IntersectsWith(exclusion)) return first;
        // Keep the full detail card above the scene without raising the scene's transparent hit surface.
        var candidates = new[]
        {
            new Point(exclusion.Right+12,desired.Y),
            new Point(exclusion.Left-detail.Width-12,desired.Y),
            new Point(desired.X,exclusion.Bottom+12),
            new Point(desired.X,exclusion.Top-detail.Height-12)
        };
        var best = first;
        var distance = double.PositiveInfinity;
        foreach (var candidate in candidates)
        {
            var point = ClampDetail(candidate,detail,scene);
            if (new Rect(point,detail).IntersectsWith(exclusion)) continue;
            var score = (point-desired).LengthSquared;
            if (score >= distance) continue;
            best = point; distance = score;
        }
        return best;
    }
    private void Bubble_MouseEnter(object sender, MouseEventArgs e) { _bubbleEntered = true; _closeAt = double.PositiveInfinity; }
    private void Bubble_MouseLeave(object sender, MouseEventArgs e)
    {
        _bubbleEntered = false; _closeAt = _watch.Elapsed.TotalSeconds + 0.140; _resumeAt = _watch.Elapsed.TotalSeconds;
    }
    private void Detail_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => _closeAt = double.PositiveInfinity;
    private void Detail_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!GameBubble.IsMouseOver)
        {
            _closeAt = _watch.Elapsed.TotalSeconds + 0.140;
            _resumeAt = _watch.Elapsed.TotalSeconds;
        }
    }
    private void DetailOpen_Click(object sender, RoutedEventArgs e) { if (_detailTile is not null) ExecuteTile(_detailTile); e.Handled = true; }
    private void TileButton_Click(object sender, RoutedEventArgs e) { ExecuteTile((SphereGameTile)((Button)sender).Tag); e.Handled = true; }
    private void TileButton_MouseEnter(object sender, MouseEventArgs e) => SetHover((SphereGameTile)((Button)sender).Tag);
    private void TileButton_MouseLeave(object sender, MouseEventArgs e) => SetHover(null);
    private void TileButton_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => SetHover((SphereGameTile)((Button)sender).Tag);
    private void TileButton_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => SetHover(null);
    private bool InsideDetails(DependencyObject? source)
    {
        while (source is not null)
        {
            if (ReferenceEquals(source,GameBubble)) return true;
            source = source is Visual || source is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
        }
        return false;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (InsideDetails(e.OriginalSource as DependencyObject)) return;
        var pos = e.GetPosition(this);
        var pointer = new Vector((pos.X/Math.Max(1,ActualWidth)-0.5)*2,(pos.Y/Math.Max(1,ActualHeight)-0.5)*2);
        if (pointer.Length > 1) pointer.Normalize();
        _parallaxTarget = pointer*4;
        if (_isDragging)
        {
            _dragged |= (pos - _pressedMouse).Length >= 6;
            if (_dragged)
            {
                _orbitYaw += (pos.X-_lastMouse.X)*0.3;
                _orbitPitch = Math.Clamp(_orbitPitch+(pos.Y-_lastMouse.Y)*0.3,-70,70);
                SetHover(null); _bubbleWanted = false;
            }
        }
        _lastMouse = pos;
        if (!_dragged || !_isDragging)
        {
            var tile = HitTestTile(e.GetPosition(SphereHost));
            if (tile is not null || !InsideHoverBridge(pos)) SetHover(tile);
        }
    }
    private bool InsideHoverBridge(Point pos)
    {
        if (!_bubbleWanted || _detailTile is null) return false;
        var entry = _meshTiles.FirstOrDefault(pair => ReferenceEquals(pair.Value,_detailTile));
        if (entry.Key is null) return false;
        var bridge = TileBounds(entry.Key);
        bridge.Union(new Rect(Canvas.GetLeft(GameBubble),Canvas.GetTop(GameBubble),
            Math.Max(1,GameBubble.Width),Math.Max(1,GameBubble.DesiredSize.Height)));
        bridge.Inflate(10,10);
        return bridge.Contains(pos);
    }
    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e); _parallaxTarget = new Vector();
        if (!_bubbleEntered) SetHover(null);
    }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (InsideDetails(e.OriginalSource as DependencyObject)) return;
        _isDragging = true; _dragged = false;
        _pressedMouse = _lastMouse = e.GetPosition(this);
        CaptureMouse(); e.Handled = true;
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!_isDragging) return;
        var click = !_dragged && (e.GetPosition(this)-_pressedMouse).Length < 6;
        _isDragging = false; ReleaseMouseCapture();
        if (click)
        {
            var tile = HitTestTile(e.GetPosition(SphereHost));
            if (tile is not null) ExecuteTile(tile);
        }
        e.Handled = true;
    }
    protected override void OnLostMouseCapture(MouseEventArgs e) { base.OnLostMouseCapture(e); _isDragging = false; }
    private void ExecuteTile(SphereGameTile tile)
    {
        if (GameTileClicked?.CanExecute(tile) == true) GameTileClicked.Execute(tile);
    }
    private SphereGameTile? HitTestTile(Point viewportPoint)
    {
        SphereGameTile? found = null;
        VisualTreeHelper.HitTest(SphereHost,null,result =>
        {
            // Decorative line/node meshes never intercept game hits; no filled occluding shell exists.
            if (result is RayMeshGeometry3DHitTestResult hit && _meshTiles.TryGetValue(hit.MeshHit,out var tile) && FrontFacing(tile))
            { found = tile; return HitTestResultBehavior.Stop; }
            return HitTestResultBehavior.Continue;
        },new PointHitTestParameters(viewportPoint));
        return found;
    }
}
