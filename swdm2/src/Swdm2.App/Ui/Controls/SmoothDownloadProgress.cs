using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Swdm2.Downloads.Queue;

namespace Swdm2.App.Ui.Controls;

/// <summary>The range value is factual; only the painted fill interpolates.</summary>
public sealed class SmoothDownloadProgress : ProgressBar
{
    public static readonly DependencyProperty FractionProperty = DependencyProperty.Register(
        nameof(Fraction), typeof(double?), typeof(SmoothDownloadProgress), new PropertyMetadata(null, FactsChanged));
    public static readonly DependencyProperty PhaseProperty = DependencyProperty.Register(
        nameof(Phase), typeof(DownloadState?), typeof(SmoothDownloadProgress), new PropertyMetadata(null, FactsChanged));
    public static readonly DependencyProperty DisplayedProgressProperty = DependencyProperty.Register(
        nameof(DisplayedProgress), typeof(double), typeof(SmoothDownloadProgress),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    private static readonly DependencyProperty SweepProperty = DependencyProperty.Register(
        "Sweep", typeof(double), typeof(SmoothDownloadProgress),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    private Window? _window;
    private bool _sweeping;
    private bool _hasTarget;

    public double? Fraction { get => (double?)GetValue(FractionProperty); set => SetValue(FractionProperty, value); }
    public DownloadState? Phase { get => (DownloadState?)GetValue(PhaseProperty); set => SetValue(PhaseProperty, value); }
    public double DisplayedProgress => (double)GetValue(DisplayedProgressProperty);
    private bool Active => Phase is DownloadState.Preparing or DownloadState.Downloading;
    private bool CanAnimate => IsLoaded && IsVisible && _window?.WindowState != WindowState.Minimized;

    static SmoothDownloadProgress()
        => DefaultStyleKeyProperty.OverrideMetadata(typeof(SmoothDownloadProgress), new FrameworkPropertyMetadata(typeof(SmoothDownloadProgress)));

    public SmoothDownloadProgress()
    {
        Minimum = 0;
        Maximum = 1;
        Focusable = false;
        IsHitTestVisible = false;
        Height = 6;
        Loaded += (_, _) =>
        {
            _window = Window.GetWindow(this);
            if (_window is not null) _window.StateChanged += WindowStateChanged;
            MotionPreferences.Changed += PreferenceChanged;
            UpdateDisplay();
        };
        Unloaded += (_, _) =>
        {
            MotionPreferences.Changed -= PreferenceChanged;
            if (_window is not null) _window.StateChanged -= WindowStateChanged;
            _window = null;
            FreezeDisplay();
            StopSweep();
        };
        IsVisibleChanged += (_, _) => UpdateDisplay();
    }

    private static void FactsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((SmoothDownloadProgress)d).UpdateDisplay();

    private void PreferenceChanged(object? sender, EventArgs e)
    {
        if (Dispatcher.CheckAccess()) UpdateDisplay();
        else Dispatcher.BeginInvoke(new Action(UpdateDisplay));
    }

    private void WindowStateChanged(object? sender, EventArgs e) => UpdateDisplay();

    private void UpdateDisplay()
    {
        var known = Fraction is { } fraction && double.IsFinite(fraction);
        var target = Phase == DownloadState.Completed ? 1d : known ? Math.Clamp(Fraction!.Value, 0, 1) : 0d;
        // Automation exposes the latest real target and never a fabricated prediction.
        SetCurrentValue(ValueProperty, target);
        SetCurrentValue(IsIndeterminateProperty, !known && Active);
        if (!known && Active && CanAnimate && !MotionPreferences.ReduceMotion) StartSweep();
        else StopSweep();

        if (Phase is DownloadState.Paused or DownloadState.Failed or DownloadState.Cancelled)
        {
            FreezeDisplay();
            InvalidateVisual();
            return;
        }
        if (!_hasTarget || !CanAnimate || target < DisplayedProgress || !known && Phase != DownloadState.Completed)
        {
            BeginAnimation(DisplayedProgressProperty, null);
            SetValue(DisplayedProgressProperty, target);
            _hasTarget = known;
            InvalidateVisual();
            return;
        }
        var current = DisplayedProgress;
        if (Math.Abs(current - target) < 0.000001) return;
        var duration = MotionPreferences.ReduceMotion ? 100 : Math.Clamp(240 + Math.Abs(target - current) * 720, 240, 600);
        // Set the final base first; the temporary clock cannot leave a stale target behind.
        SetValue(DisplayedProgressProperty, target);
        var animation = new DoubleAnimation(current, target, TimeSpan.FromMilliseconds(duration)) { FillBehavior = FillBehavior.Stop };
        if (!MotionPreferences.ReduceMotion) animation.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
        BeginAnimation(DisplayedProgressProperty, animation, HandoffBehavior.SnapshotAndReplace);
        _hasTarget = true;
    }

    private void FreezeDisplay()
    {
        var current = DisplayedProgress;
        BeginAnimation(DisplayedProgressProperty, null);
        SetValue(DisplayedProgressProperty, current);
    }

    private void StartSweep()
    {
        if (_sweeping) return;
        _sweeping = true;
        BeginAnimation(SweepProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(1400))
        { RepeatBehavior = RepeatBehavior.Forever }, HandoffBehavior.SnapshotAndReplace);
    }

    private void StopSweep()
    {
        if (!_sweeping) return;
        var current = (double)GetValue(SweepProperty);
        BeginAnimation(SweepProperty, null);
        SetValue(SweepProperty, current);
        _sweeping = false;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var width = Math.Max(0, ActualWidth);
        var height = Math.Max(0, ActualHeight);
        var track = TryFindResource("swdm-SurfaceRaisedBrush") as Brush ?? SystemColors.ControlBrush;
        var fill = TryFindResource(Phase == DownloadState.Failed ? "swdm-Danger500Brush" : "swdm-Accent500Brush") as Brush ?? SystemColors.HighlightBrush;
        dc.DrawRoundedRectangle(track, null, new Rect(0, 0, width, height), height / 2, height / 2);
        if (width <= 0 || height <= 0) return;
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, width, height), height / 2, height / 2));
        if (Fraction is null && Phase != DownloadState.Completed)
        {
            if (Active || Phase == DownloadState.Paused)
            {
                var sweep = MotionPreferences.ReduceMotion ? 0.5 : (double)GetValue(SweepProperty);
                dc.PushOpacity(Phase == DownloadState.Paused ? 0.35 : 0.7);
                dc.DrawRoundedRectangle(fill, null, new Rect((sweep * 1.3 - 0.3) * width, 0, width * 0.3, height), height / 2, height / 2);
                dc.Pop();
            }
        }
        else dc.DrawRoundedRectangle(fill, null, new Rect(0, 0, width * Math.Clamp(DisplayedProgress, 0, 1), height), height / 2, height / 2);
        dc.Pop();
    }
}
