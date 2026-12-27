using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace Swdm2.App.Ui.Controls;

/// <summary>
/// A one-shot decorative task-arrival signal. The weak key lives only as long as the row
/// model, so page navigation and recycled containers cannot replay an old task's highlight.
/// Never animate the text, commands, progress or row layout containing this border.
/// </summary>
public sealed class TaskArrivalHighlight : Border
{
    private sealed class Arrival { public bool Presented; }
    private static readonly ConditionalWeakTable<object, Arrival> Arrivals = new();
    private bool _subscribed;
    private long _generation;
    internal int AnimationStarts { get; private set; }

    public TaskArrivalHighlight()
    {
        IsHitTestVisible = false;
        Focusable = false;
        Opacity = 0;
        Loaded += OnLoaded;
        Unloaded += (_, _) =>
        {
            if (_subscribed) { MotionPreferences.Changed -= OnPreferenceChanged; _subscribed = false; }
            StopHighlight();
        };
        DataContextChanged += (_, _) =>
        {
            StopHighlight();
            if (IsLoaded) PresentOnce();
        };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!_subscribed) { MotionPreferences.Changed += OnPreferenceChanged; _subscribed = true; }
        PresentOnce();
    }

    private void PresentOnce()
    {
        if (DataContext is not { } row) return;
        var arrival = Arrivals.GetValue(row, _ => new Arrival());
        if (arrival.Presented) return;
        arrival.Presented = true; // Reduced motion still consumes the one-time presentation.
        if (MotionPreferences.ReduceMotion) return;
        var generation = ++_generation;
        AnimationStarts++;
        var fade = new DoubleAnimation(.65, 0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        fade.Completed += (_, _) => { if (generation == _generation) StopHighlight(); };
        BeginAnimation(OpacityProperty, fade, HandoffBehavior.SnapshotAndReplace);
    }

    private void StopHighlight()
    {
        ++_generation;
        BeginAnimation(OpacityProperty, null);
        Opacity = 0;
    }

    private void OnPreferenceChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(() => OnPreferenceChanged(sender, e))); return; }
        if (MotionPreferences.ReduceMotion) StopHighlight();
    }
}
