using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Swdm2.App.Ui.Controls;

public enum PageTransitionKind { Initial, Peer, Forward, Back, Section, Immediate }

/// <summary>
/// Owns navigation visuals outside the page. Content always identifies the accepted route;
/// only the new layer accepts input. An interrupted blend is flattened once, never per frame.
/// </summary>
public sealed class TransitionPresenter : ContentControl
{
    private Grid? _layers;
    private Border? _currentLayer;
    private PageTransitionKind _kind = PageTransitionKind.Immediate;
    private int _direction = 1;
    private long _generation;
    private bool _subscribed;
    private bool _closing;
    public bool LastCaptureSucceeded { get; private set; }
    public int VisualLayerCount => _layers?.Children.Count ?? 0;
    internal Border? CurrentVisualLayer => _currentLayer;
    internal IEnumerable<Border> VisualLayers => _layers?.Children.Cast<Border>() ?? Enumerable.Empty<Border>();

    public TransitionPresenter()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        ClipToBounds = true;
        Focusable = false;
        var root = new FrameworkElementFactory(typeof(Grid), "PART_Layers");
        Template = new ControlTemplate(typeof(TransitionPresenter)) { VisualTree = root };
        Loaded += (_, _) =>
        {
            if (!_subscribed) { MotionPreferences.Changed += PreferencesChanged; _subscribed = true; }
        };
        Unloaded += (_, _) =>
        {
            if (_subscribed) { MotionPreferences.Changed -= PreferencesChanged; _subscribed = false; }
            Settle();
        };
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _layers = GetTemplateChild("PART_Layers") as Grid;
        _currentLayer = null;
        if (Content is not null) ChangeVisual(Content, _kind, _direction);
        _kind = PageTransitionKind.Immediate;
    }

    public void Present(object content, PageTransitionKind kind, int direction = 1)
    {
        _kind = kind; _direction = direction < 0 ? -1 : 1;
        if (ReferenceEquals(Content, content)) return;
        SetCurrentValue(ContentProperty, content);
        ApplyTemplate();
    }

    protected override void OnContentChanged(object oldContent, object newContent)
    {
        base.OnContentChanged(oldContent, newContent);
        if (_layers is not null)
        {
            ChangeVisual(newContent, _kind, _direction);
            _kind = PageTransitionKind.Immediate;
        }
    }

    private Border MakeLayer(object content)
    {
        var transforms = new TransformGroup();
        transforms.Children.Add(new ScaleTransform(1, 1));
        transforms.Children.Add(new TranslateTransform());
        return new Border
        {
            Child = new ContentPresenter { Content = content,
                HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch },
            RenderTransform = transforms,
            RenderTransformOrigin = new Point(.5, .5),
        };
    }

    private void ChangeVisual(object? content, PageTransitionKind kind, int direction)
    {
        if (_layers is null) return;
        var generation = ++_generation;
        _closing = false;
        if (kind == PageTransitionKind.Immediate)
        {
            ClearLayers();
            if (content is null) return;
            _currentLayer = MakeLayer(content);
            _layers.Children.Add(_currentLayer);
            return;
        }

        // Snapshot BEFORE detaching the live layers. DPI and logical dimensions are preserved.
        // RenderTargetBitmap renders WPF's retained scene, including Viewport3D; capture errors
        // use a bounded three-layer fallback until both older layers leave within 80ms.
        var interrupted = _layers.Children.Count > 1;
        if (interrupted && TryCapture(out var still))
        {
            ClearLayers();
            _layers.Children.Add(MakeLayer(still!));
        }
        // A failed capture cannot grow an unbounded stack under sub-80ms input.
        while (_layers.Children.Count > 2)
            RemoveLayer(_layers.Children.Cast<Border>().OrderBy(layer => layer.Opacity).First());
        // Back can reattach a cached page which is still in an outgoing live layer.
        foreach (var layer in _layers.Children.Cast<Border>().Where(layer =>
            layer.Child is ContentPresenter presenter && ReferenceEquals(presenter.Content, content)).ToArray()) RemoveLayer(layer);
        var outgoing = _layers.Children.Cast<Border>().ToArray();
        foreach (var layer in outgoing)
        {
            layer.IsHitTestVisible = false;
            layer.Focusable = false;
            System.Windows.Input.KeyboardNavigation.SetTabNavigation(layer,
                System.Windows.Input.KeyboardNavigationMode.None);
        }
        if (content is null) { ClearLayers(); return; }
        var incoming = MakeLayer(content);
        _currentLayer = incoming;
        _layers.Children.Add(incoming); // New content is always the topmost layer.
        var reduced = MotionPreferences.ReduceMotion;
        var duration = reduced ? 90 : kind switch
        {
            PageTransitionKind.Forward => 320,
            PageTransitionKind.Section => 220,
            PageTransitionKind.Initial => 320,
            _ => 280,
        };
        var exitDuration = reduced ? 90 : interrupted ? 80 : kind switch
        {
            PageTransitionKind.Forward => 180,
            PageTransitionKind.Back => 160,
            PageTransitionKind.Section => 220,
            _ => 150,
        };
        foreach (var layer in outgoing)
        {
            var scale = kind == PageTransitionKind.Back ? 1.012 : kind == PageTransitionKind.Forward ? .985 : 1;
            var x = kind is PageTransitionKind.Peer or PageTransitionKind.Section ? -direction * 12 : 0;
            Animate(layer, 0, reduced ? 0 : x, 0, reduced ? 1 : scale, exitDuration, entering: false,
                () => { if (generation == _generation) RemoveLayer(layer); });
        }
        incoming.Opacity = 0;
        var group = (TransformGroup)incoming.RenderTransform;
        if (!reduced)
        {
            var scale = (ScaleTransform)group.Children[0];
            var shift = (TranslateTransform)group.Children[1];
            if (kind is PageTransitionKind.Forward or PageTransitionKind.Back) scale.ScaleX = scale.ScaleY = .985;
            shift.X = kind is PageTransitionKind.Peer ? direction * 20 : kind == PageTransitionKind.Section ? direction * 12 : 0;
            shift.Y = kind == PageTransitionKind.Forward ? 10 : kind == PageTransitionKind.Back ? -6 : kind == PageTransitionKind.Initial ? 14 : 0;
            if (kind == PageTransitionKind.Forward && IsMouseOver)
            {
                var point = System.Windows.Input.Mouse.GetPosition(this);
                incoming.RenderTransformOrigin = new Point(Math.Clamp(point.X / Math.Max(1, ActualWidth), 0, 1),
                    Math.Clamp(point.Y / Math.Max(1, ActualHeight), 0, 1));
            }
        }
        Animate(incoming, 1, 0, 0, 1, duration, true, () =>
        {
            if (generation != _generation) return;
            foreach (var layer in _layers.Children.Cast<Border>().Where(l => !ReferenceEquals(l, incoming)).ToArray()) RemoveLayer(layer);
            Normalize(incoming);
        });
    }

    private bool TryCapture(out Image? image)
    {
        image = null; LastCaptureSucceeded = false;
        if (_layers is null || ActualWidth <= 0 || ActualHeight <= 0) return false;
        try
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            var pixelWidth = ActualWidth * dpi.DpiScaleX;
            var pixelHeight = ActualHeight * dpi.DpiScaleY;
            var reduction = Math.Min(1, Math.Sqrt(2_000_000 / (pixelWidth * pixelHeight)));
            var width = Math.Max(1, (int)Math.Floor(pixelWidth * reduction));
            var height = Math.Max(1, (int)Math.Floor(pixelHeight * reduction));
            var bitmap = new RenderTargetBitmap(width, height,
                dpi.PixelsPerInchX * reduction, dpi.PixelsPerInchY * reduction, PixelFormats.Pbgra32);
            bitmap.Render(_layers);
            bitmap.Freeze();
            image = new Image { Source = bitmap, Stretch = Stretch.Fill, IsHitTestVisible = false };
            LastCaptureSucceeded = true;
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException or OutOfMemoryException)
        {
            System.Diagnostics.Trace.WriteLine($"Transition capture fallback: {ex.Message}");
            return false;
        }
    }

    private static void Animate(Border layer, double opacity, double x, double y, double scale,
        int milliseconds, bool entering, Action? complete = null)
    {
        var group = (TransformGroup)layer.RenderTransform;
        var zoom = (ScaleTransform)group.Children[0];
        var shift = (TranslateTransform)group.Children[1];
        var ease = new CubicEase { EasingMode = entering ? EasingMode.EaseOut : EasingMode.EaseIn };
        var duration = TimeSpan.FromMilliseconds(milliseconds);
        void Track(Animatable owner, DependencyProperty property, double target)
        {
            var current = (double)owner.GetValue(property);
            owner.SetValue(property, target);
            owner.BeginAnimation(property, new DoubleAnimation(current, target, duration) { EasingFunction = ease }, HandoffBehavior.SnapshotAndReplace);
        }
        var currentOpacity = layer.Opacity;
        layer.SetCurrentValue(OpacityProperty, opacity);
        var fade = new DoubleAnimation(currentOpacity, opacity, duration) { EasingFunction = ease };
        if (complete is not null) fade.Completed += (_, _) => complete();
        layer.BeginAnimation(OpacityProperty, fade, HandoffBehavior.SnapshotAndReplace);
        Track(zoom, ScaleTransform.ScaleXProperty, scale); Track(zoom, ScaleTransform.ScaleYProperty, scale);
        Track(shift, TranslateTransform.XProperty, x); Track(shift, TranslateTransform.YProperty, y);
    }

    private static void Normalize(Border layer)
    {
        layer.BeginAnimation(OpacityProperty, null); layer.Opacity = 1;
        var group = (TransformGroup)layer.RenderTransform;
        foreach (var transform in group.Children)
        {
            if (transform is ScaleTransform scale)
            {
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, null); scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                scale.ScaleX = scale.ScaleY = 1;
            }
            if (transform is TranslateTransform shift)
            {
                shift.BeginAnimation(TranslateTransform.XProperty, null); shift.BeginAnimation(TranslateTransform.YProperty, null);
                shift.X = shift.Y = 0;
            }
        }
    }

    private void RemoveLayer(Border layer)
    {
        _layers?.Children.Remove(layer);
        // Release cached business pages for a later Back mount.
        if (layer.Child is ContentPresenter presenter) presenter.Content = null;
        layer.Child = null;
    }

    private void ClearLayers()
    {
        if (_layers is null) return;
        foreach (var layer in _layers.Children.Cast<Border>().ToArray()) RemoveLayer(layer);
        _currentLayer = null;
    }

    public void Settle()
    {
        ++_generation;
        if (_layers is null) return;
        foreach (var layer in _layers.Children.Cast<Border>().Where(l => !ReferenceEquals(l, _currentLayer)).ToArray()) RemoveLayer(layer);
        if (_currentLayer is not null) Normalize(_currentLayer);
    }

    public void BeginClose() => BeginClose(60);

    public void BeginClose(int milliseconds)
    {
        if (milliseconds <= 0) throw new ArgumentOutOfRangeException(nameof(milliseconds));
        _closing = true;
        if (MotionPreferences.ReduceMotion) { Settle(); return; }
        if (_currentLayer is null || _layers is null) return;
        var generation = ++_generation;
        foreach (var old in _layers.Children.Cast<Border>().Where(layer => !ReferenceEquals(layer, _currentLayer)).ToArray())
            Animate(old, 0, 0, 0, .985, milliseconds, entering: false,
                () => { if (generation == _generation) RemoveLayer(old); });
        // Continue effective clocks, including a half-complete navigation enter.
        Animate(_currentLayer, .75, 0, 0, .985, milliseconds, entering: false);
    }

    private void PreferencesChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(() => PreferencesChanged(sender, e))); return; }
        // Changing preference immediately settles to the accepted route, including during exit.
        Settle();
        if (_closing && _currentLayer is not null) _currentLayer.Opacity = 1;
    }
}

