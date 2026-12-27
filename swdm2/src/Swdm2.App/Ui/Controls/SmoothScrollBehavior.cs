using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Swdm2.App.Ui.Controls;

/// <summary>Opt-in smooth wheel input for existing viewers, preserving their native scrollbars, keyboard and UIA provider.</summary>
public static class SmoothScrollBehavior
{
    public static readonly DependencyProperty EnableProperty = DependencyProperty.RegisterAttached(
        "Enable",typeof(bool),typeof(SmoothScrollBehavior),new PropertyMetadata(false,EnableChanged));
    private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
        "State",typeof(ViewerState),typeof(SmoothScrollBehavior),new PropertyMetadata(null));
    public static bool GetEnable(DependencyObject obj) => (bool)obj.GetValue(EnableProperty);
    public static void SetEnable(DependencyObject obj,bool value) => obj.SetValue(EnableProperty,value);
    private static void EnableChanged(DependencyObject d,DependencyPropertyChangedEventArgs e)
    {
        if (d is not ScrollViewer viewer) return;
        if (viewer.GetValue(StateProperty) is ViewerState old) old.Dispose();
        viewer.ClearValue(StateProperty);
        if ((bool)e.NewValue) viewer.SetValue(StateProperty,new ViewerState(viewer));
    }
    public static void ScrollTo(ScrollViewer viewer,double offset)
    {
        SetEnable(viewer,true);
        ((ViewerState)viewer.GetValue(StateProperty)).MoveTo(offset);
    }
    public static void Cancel(ScrollViewer viewer)
    {
        if (viewer.GetValue(StateProperty) is ViewerState state) state.Cancel();
    }
    internal static bool CanMove(ScrollViewer viewer,int wheelDelta) => wheelDelta != 0 && viewer.ScrollableHeight > 0
        && (wheelDelta > 0 ? viewer.VerticalOffset > 0.001 : viewer.VerticalOffset < viewer.ScrollableHeight-0.001);
    internal static ScrollViewer? SelectWheelOwner(DependencyObject? source,int delta)
    {
        while (source is not null)
        {
            if (source is ScrollViewer viewer && CanMove(viewer,delta)) return viewer;
            source = Parent(source);
        }
        return null;
    }
    private static DependencyObject? Parent(DependencyObject source)
    {
        if (source is Visual or Visual3D) return VisualTreeHelper.GetParent(source);
        if (source is ContentElement content)
            return ContentOperations.GetParent(content) ?? (content as FrameworkContentElement)?.Parent;
        return LogicalTreeHelper.GetParent(source);
    }
    internal static double WheelDistance(int delta,int lines,double viewport,double lineSize) =>
        -delta/120.0*(lines < 0 ? viewport : lines*lineSize);
    internal static bool LogicalUnits(ScrollViewer viewer)
    {
        if (!viewer.CanContentScroll) return false;
        var owner = viewer.TemplatedParent as ItemsControl;
        if (owner is not null && VirtualizingPanel.GetScrollUnit(owner) == ScrollUnit.Pixel) return false;
        var panel = FindScrollingPanel(viewer,viewer);
        return panel is VirtualizingPanel virtualPanel ? VirtualizingPanel.GetScrollUnit(virtualPanel) == ScrollUnit.Item
            : panel is not null || owner is not null;
    }
    private static Panel? FindScrollingPanel(DependencyObject root,ScrollViewer viewer)
    {
        for (var i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
        {
            var child = VisualTreeHelper.GetChild(root,i);
            if (child is ScrollViewer nested && !ReferenceEquals(nested,viewer)) continue;
            if (child is Panel panel && panel is IScrollInfo info && ReferenceEquals(info.ScrollOwner,viewer)) return panel;
            if (FindScrollingPanel(child,viewer) is { } found) return found;
        }
        return null;
    }

    private sealed class ViewerState : IDisposable
    {
        private readonly ScrollViewer _viewer;
        private readonly ScrollMotion _motion = new();
        private readonly List<double> _pendingOffsets = new();
        private Window? _window;
        private bool _moving;
        private bool _watchingPreferences;
        private double _lastFrame;
        private double _logicalRemainder;
        internal ViewerState(ScrollViewer viewer)
        {
            _viewer = viewer;
            _motion.Reset(viewer.VerticalOffset,viewer.ScrollableHeight);
            viewer.PreviewMouseWheel += Wheel;
            viewer.PreviewMouseDown += Pointer;
            viewer.PreviewKeyDown += Key;
            viewer.ScrollChanged += Scrolled;
            viewer.Loaded += Loaded;
            viewer.Unloaded += Unloaded;
            viewer.IsVisibleChanged += VisibilityChanged;
            viewer.AddHandler(FrameworkElement.RequestBringIntoViewEvent,new RequestBringIntoViewEventHandler(BringIntoView),true);
            if (viewer.IsLoaded) WatchWindow();
        }
        private bool CanAnimate => _viewer.IsLoaded && _viewer.IsVisible && _window?.WindowState != WindowState.Minimized
            && !MotionPreferences.ReduceMotion;
        private void Loaded(object sender,RoutedEventArgs e) => WatchWindow();
        private void WatchWindow()
        {
            if (_window is not null) _window.StateChanged -= WindowChanged;
            _window = Window.GetWindow(_viewer);
            if (_window is not null) _window.StateChanged += WindowChanged;
            if (!_watchingPreferences) { MotionPreferences.Changed += PreferenceChanged; _watchingPreferences = true; }
        }
        private void Unloaded(object sender,RoutedEventArgs e)
        {
            Cancel(); UnwatchWindow();
        }
        private void UnwatchWindow()
        {
            if (_window is not null) _window.StateChanged -= WindowChanged;
            _window = null;
            if (_watchingPreferences) { MotionPreferences.Changed -= PreferenceChanged; _watchingPreferences = false; }
        }
        private void WindowChanged(object? sender,EventArgs e) { if (_window?.WindowState == WindowState.Minimized) Cancel(); }
        private void VisibilityChanged(object sender,DependencyPropertyChangedEventArgs e) { if (!(bool)e.NewValue) Cancel(); }
        private void PreferenceChanged(object? sender,EventArgs e)
        {
            if (!_viewer.Dispatcher.CheckAccess()) { _viewer.Dispatcher.BeginInvoke(new Action(() => PreferenceChanged(sender,e))); return; }
            if (!MotionPreferences.ReduceMotion || !_moving) return;
            var target = _motion.Target;
            Cancel(); _motion.Reset(target,_viewer.ScrollableHeight); RequestOffset(target);
        }
        private void Wheel(object sender,MouseWheelEventArgs e)
        {
            if (e.Handled || (Keyboard.Modifiers & (ModifierKeys.Control|ModifierKeys.Shift)) != 0) return;
            // Tunneling reaches ancestors first: only the innermost viewer that can really move may consume input.
            if (!ReferenceEquals(SelectWheelOwner(e.OriginalSource as DependencyObject,e.Delta),_viewer)) return;
            var lines = SystemParameters.WheelScrollLines;
            var lineSize = LogicalUnits(_viewer) ? 1 : Math.Max(12,(double)_viewer.GetValue(TextElement.FontSizeProperty)*1.2);
            var distance = WheelDistance(e.Delta,lines,_viewer.ViewportHeight,lineSize);
            if (distance == 0) return;
            Prepare();
            _motion.Accumulate(distance);
            ApplyOrAnimate();
            e.Handled = true;
        }
        private void Prepare()
        {
            if (!_moving)
            {
                var intent = _pendingOffsets.Count > 0 ? _motion.Target : _viewer.VerticalOffset+_logicalRemainder;
                _motion.Reset(_viewer.VerticalOffset,_viewer.ScrollableHeight);
                _motion.Retarget(intent);
            }
            else _motion.SetBounds(_viewer.ScrollableHeight);
        }
        internal void MoveTo(double offset)
        {
            if (!double.IsFinite(offset)) return;
            Prepare(); _motion.Retarget(offset); ApplyOrAnimate();
        }
        private void ApplyOrAnimate()
        {
            if (!CanAnimate)
            {
                var target = _motion.Target;
                Cancel();
                _motion.Reset(target,_viewer.ScrollableHeight);
                RequestOffset(target);
                return;
            }
            if (_motion.IsSettled) return;
            if (!_moving) { _moving = true; _lastFrame = SmoothScrollClock.Now; SmoothScrollClock.Add(Tick); }
        }
        private bool Tick(double now)
        {
            if (!_moving || !CanAnimate) { Cancel(); return false; }
            _motion.SetBounds(_viewer.ScrollableHeight);
            var seconds = Math.Clamp(now-_lastFrame,0,0.1); _lastFrame = now;
            var position = _motion.Advance(seconds);
            RequestOffset(position);
            if (!_motion.IsSettled) return true;
            _moving = false;
            return false;
        }
        private void RequestOffset(double position)
        {
            _pendingOffsets.Add(position);
            if (_pendingOffsets.Count > 4) _pendingOffsets.RemoveAt(0);
            _viewer.ScrollToVerticalOffset(position);
        }
        private void Scrolled(object sender,ScrollChangedEventArgs e)
        {
            if (!ReferenceEquals(e.OriginalSource,_viewer)) return;
            _motion.SetBounds(_viewer.ScrollableHeight);
            if (e.VerticalChange == 0) return;
            var tolerance = LogicalUnits(_viewer) ? 1.01 : 0.25;
            var acknowledgment = _pendingOffsets.FindLastIndex(offset => Math.Abs(offset-_viewer.VerticalOffset) <= tolerance);
            if (acknowledgment >= 0)
            {
                _pendingOffsets.RemoveRange(0,acknowledgment+1);
                if (!_moving && LogicalUnits(_viewer)) _logicalRemainder = _motion.Target-_viewer.VerticalOffset;
                return;
            }
            // Native scrollbar/keyboard/UIA/programmatic scrolling takes ownership immediately.
            Cancel();
        }
        private void Pointer(object sender,MouseButtonEventArgs e) => Cancel();
        private void Key(object sender,KeyEventArgs e)
        {
            if (e.Key is System.Windows.Input.Key.Up or System.Windows.Input.Key.Down or System.Windows.Input.Key.PageUp
                or System.Windows.Input.Key.PageDown or System.Windows.Input.Key.Home or System.Windows.Input.Key.End or System.Windows.Input.Key.Space) Cancel();
        }
        private void BringIntoView(object sender,RequestBringIntoViewEventArgs e) => Cancel();
        internal void Cancel()
        {
            _moving = false; SmoothScrollClock.Remove(Tick); _pendingOffsets.Clear(); _logicalRemainder = 0;
            _motion.Reset(_viewer.VerticalOffset,_viewer.ScrollableHeight);
        }
        public void Dispose()
        {
            Cancel(); UnwatchWindow();
            _viewer.PreviewMouseWheel -= Wheel;
            _viewer.PreviewMouseDown -= Pointer;
            _viewer.PreviewKeyDown -= Key;
            _viewer.ScrollChanged -= Scrolled;
            _viewer.Loaded -= Loaded; _viewer.Unloaded -= Unloaded;
            _viewer.IsVisibleChanged -= VisibilityChanged;
            _viewer.RemoveHandler(FrameworkElement.RequestBringIntoViewEvent,new RequestBringIntoViewEventHandler(BringIntoView));
        }
    }
}
