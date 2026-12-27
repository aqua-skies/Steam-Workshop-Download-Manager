using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Swdm2.App.Ui.Controls;

/// <summary>Immediate contraction followed by one bounded fade; cleanup never waits for Begin.</summary>
internal sealed class CloseVisualSession : IDisposable
{
    private readonly UIElement _visual;
    private readonly Action<int> _contract;
    private readonly Action? _settle;
    private readonly Action<string>? _diagnostic;
    private readonly Stopwatch _elapsed = Stopwatch.StartNew();
    private readonly bool _subscribeToRendering;
    private long? _deadlineTicks;
    private readonly CancellationTokenSource _cancel = new();
    private long _contractStartTicks;
    private Exception? _contractFault;
    private readonly CancellationToken _token;
    private bool _disposed;
    private Task? _finish;
    private TimeSpan? _fadeDuration;
    private long? _fadeStartTicks;
    private double _fadeInitialOpacity;
    private TaskCompletionSource<bool>? _fadeDone;
    private bool _fadeListening;
    private bool _fastCleanup;
    private DispatcherTimer? _fadeTimer;
    internal int TimerUpdateCount { get; private set; }
    internal int RenderingCallbackCount { get; private set; }
    internal bool HasActiveFadeTimer => _fadeTimer is not null;
    internal int ContractMilliseconds { get; private set; }
    internal long? CompositionHoldStartTicks { get; private set; }
    internal long? CompositionHoldEndTicks { get; private set; }

    public CloseVisualSession(UIElement visual, Action<int> contract, Action? settle = null, bool subscribeToRendering = true, Action<string>? diagnostic = null)
    {
        _visual = visual; _contract = contract; _settle = settle; _token = _cancel.Token;
        _subscribeToRendering = subscribeToRendering; _diagnostic = diagnostic;
        Diagnose("begin");
        MotionPreferences.Changed += PreferencesChanged;
        if (MotionPreferences.ReduceMotion) { Cancel(); return; }
        try
        {
            Diagnose("contract-start");
            ContractMilliseconds = 24;
            _contractStartTicks = Stopwatch.GetTimestamp();
            _contract(ContractMilliseconds);
            Diagnose("contract-issued");
        }
        catch (Exception ex) { Diagnose("contract-fault"); _contractFault = ex; }
    }

    private void Rendering(object? sender, EventArgs e)
    {
        if (_disposed) return;
        RenderingCallbackCount++;
    }

    // Kept as a deterministic late-render probe: contraction never waits for a frame.
    internal void Pulse(TimeSpan renderingTime)
    {
        if (_disposed || _token.IsCancellationRequested) return;
        if (DeadlineExpired) { Diagnose("deadline"); Dispose(); }
    }

    internal bool DeadlineExpired => _deadlineTicks is long deadline && Stopwatch.GetTimestamp() >= deadline;
    internal long? DeadlineTicks => _deadlineTicks;
    internal TimeSpan? FadeDuration => _fadeDuration;
    internal long? FadeStartTicks => _fadeStartTicks;

    // A low-frame-rate display should still present two distinct levels of dimming.
    // These knots are relative to the 96ms fade, independent of dispatcher cadence.
    internal static double FastOpacity(double progress)
    {
        var ms = Math.Clamp(progress, 0, 1) * 96;
        if (ms <= 40) return .85 - .27 * ms / 40;
        if (ms <= 80) return .58 - .33 * (ms - 40) / 40;
        return .25 * (96 - ms) / 16;
    }

    // The production timer and deterministic stalled-frame tests use this same path.
    internal void PulseFade(long timestamp)
    {
        if (!_fadeListening || _disposed || _token.IsCancellationRequested) return;
        if (DeadlineExpired || (_deadlineTicks is long deadline && timestamp >= deadline))
        {
            Diagnose("deadline");
            Dispose();
            return;
        }
        var elapsed = Math.Max(0, (timestamp - _fadeStartTicks!.Value) / (double)Stopwatch.Frequency);
        var t = Math.Clamp(elapsed / _fadeDuration!.Value.TotalSeconds, 0, 1);
        var opacity = _fastCleanup ? FastOpacity(t) : (1 - t) * (1 - t);
        _visual.SetCurrentValue(UIElement.OpacityProperty, _fadeInitialOpacity * opacity);
        _visual.InvalidateVisual();
        if (t < 1) return;
        Diagnose("fade-done");
        DetachFadeRendering();
        _fadeDone!.TrySetResult(true);
    }

    private void DetachFadeRendering()
    {
        if (!_fadeListening) return;
        _fadeListening = false;
        if (_fadeTimer is not null)
        {
            _fadeTimer.Stop();
            _fadeTimer.Tick -= FadeTimerTick;
            _fadeTimer = null;
        }
        if (_subscribeToRendering) CompositionTarget.Rendering -= Rendering;
    }

    private void FadeTimerTick(object? sender, EventArgs e)
    {
        if (_disposed || _token.IsCancellationRequested || !_fadeListening) return;
        TimerUpdateCount++;
        PulseFade(Stopwatch.GetTimestamp());
    }

    public Task FinishAsync()
    {
        if (_disposed) return Task.CompletedTask;
        if (_finish is null)
        {
            _fastCleanup = Stopwatch.GetElapsedTime(_contractStartTicks).TotalMilliseconds < ContractMilliseconds;
            Diagnose("finish-request");
        }
        _deadlineTicks ??= Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * .160);
        return _finish ??= FinishCoreAsync();
    }

    private async Task FinishCoreAsync()
    {
        // Contraction, fade and composition share the cleanup-finish deadline.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(_token);
        var remaining = Math.Max(0, (_deadlineTicks!.Value - Stopwatch.GetTimestamp()) * 1000d / Stopwatch.Frequency);
        deadline.CancelAfter(TimeSpan.FromMilliseconds(remaining));
        try
        {
            if (_contractFault is not null) throw new InvalidOperationException("Close contraction failed.", _contractFault);
            deadline.Token.ThrowIfCancellationRequested();
            if (DeadlineExpired) { Diagnose("deadline"); return; }
            // Reserve the final 64ms for presentation; fast cleanup reaches zero within 96ms.
            // A fast cleanup fades the root while the presenter is still contracting.
            _fadeStartTicks = Stopwatch.GetTimestamp();
            var fadeBudget = (_deadlineTicks.Value - _fadeStartTicks.Value) * 1000d / Stopwatch.Frequency;
            if (fadeBudget <= 64) { Diagnose("deadline"); return; }
            var fadeMilliseconds = Math.Min(96, fadeBudget - 64);
            _fadeDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _fadeDuration = TimeSpan.FromMilliseconds(fadeMilliseconds);
            _fadeInitialOpacity = _visual.Opacity;
            _visual.BeginAnimation(UIElement.OpacityProperty, null);
            _visual.SetCurrentValue(UIElement.OpacityProperty, _fadeInitialOpacity);
            _fadeListening = true;
            if (_subscribeToRendering) CompositionTarget.Rendering += Rendering;
            Diagnose("fade-start");
            PulseFade(Stopwatch.GetTimestamp());
            if (_fadeListening)
            {
                _fadeTimer = new DispatcherTimer(DispatcherPriority.Render, _visual.Dispatcher)
                { Interval = TimeSpan.FromMilliseconds(16) };
                _fadeTimer.Tick += FadeTimerTick;
                _fadeTimer.Start();
            }
            await _fadeDone.Task.WaitAsync(deadline.Token);
            deadline.Token.ThrowIfCancellationRequested();
            if (DeadlineExpired) { Diagnose("composition-deadline"); return; }
            CompositionHoldStartTicks = Stopwatch.GetTimestamp();
            Diagnose("composition-start");
            // No forced zero: only a naturally completed fade enters this hold.
            var holdRemaining = (_deadlineTicks.Value - Stopwatch.GetTimestamp()) * 1000d / Stopwatch.Frequency;
            var holdMs = Math.Min(64, Math.Max(0, holdRemaining));
            while (Stopwatch.GetElapsedTime(CompositionHoldStartTicks.Value).TotalMilliseconds < holdMs)
            {
                var left = holdMs - Stopwatch.GetElapsedTime(CompositionHoldStartTicks.Value).TotalMilliseconds;
                await Task.Delay(Math.Max(1, (int)Math.Ceiling(left)), deadline.Token);
            }
            CompositionHoldEndTicks = Stopwatch.GetTimestamp();
            Diagnose(DeadlineExpired || (CompositionHoldEndTicks.Value - CompositionHoldStartTicks.Value) * 1000d / Stopwatch.Frequency < 64
                ? "composition-deadline" : "composition-done");
        }
        catch (OperationCanceledException) { Diagnose(_token.IsCancellationRequested ? "finish-cancelled" : CompositionHoldStartTicks.HasValue ? "composition-deadline" : "deadline"); }
        finally { Dispose(); }
    }

    private void Diagnose(string phase)
    {
        if (_diagnostic is null) return;
        try
        {
            _diagnostic(FormattableString.Invariant($"CloseVisual phase={phase} elapsedMs={_elapsed.Elapsed.TotalMilliseconds:F1} rootOpacity={_visual.Opacity:F3} timerUpdates={TimerUpdateCount} renderCallbacks={RenderingCallbackCount}"));
        }
        catch { /* Diagnostics never gate or fail shutdown. */ }
    }

    private void PreferencesChanged(object? sender, EventArgs e)
    {
        if (!_visual.Dispatcher.CheckAccess())
        {
            _visual.Dispatcher.BeginInvoke(new Action(() => PreferencesChanged(sender, e)));
            return;
        }
        if (MotionPreferences.ReduceMotion) Cancel();
    }

    public void Cancel()
    {
        if (_disposed) return;
        Diagnose("cancel");
        _cancel.Cancel();
        Dispose();
    }

    public void Dispose()
    {
        if (_disposed) return;
        Diagnose("dispose");
        _disposed = true;
        DetachFadeRendering();
        MotionPreferences.Changed -= PreferencesChanged;
        _fadeDone?.TrySetCanceled();
        // Closing immediately follows successful finish. Cancellation restores readable content.
        var finalOpacity = _token.IsCancellationRequested ? 1 : _visual.Opacity;
        _visual.BeginAnimation(UIElement.OpacityProperty, null);
        _visual.SetCurrentValue(UIElement.OpacityProperty, finalOpacity);
        _cancel.Cancel();
        _cancel.Dispose();
        // The presenter owns separate contraction clocks; stop them on every exit,
        // including deadline, fault and explicit system/preference cancellation.
        _settle?.Invoke();
    }
}
