using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Swdm2.App.Ui.Controls;

namespace Swdm2.UiTests.Tests.Shutdown;

public sealed class CloseVisualSessionTests
{
    [WpfFact]
    public async Task Fast_Cleanup_Overlaps_Contraction_With_96ms_Fade_And_Reserves_64ms()
    {
        var phases = new List<string>();
        var appliedContract = 0;
        var root = new Border();
        using var session = new CloseVisualSession(root, ms => appliedContract = ms,
            subscribeToRendering: false, diagnostic: phases.Add);
        var finishing = session.FinishAsync();
        var deadline = session.DeadlineTicks;
        Assert.Equal(24, appliedContract); // No rendering opportunity has occurred.
        Assert.Same(finishing, session.FinishAsync());
        Assert.Equal(deadline, session.DeadlineTicks);
        session.Pulse(TimeSpan.Zero); session.Pulse(TimeSpan.FromMilliseconds(17));
        Assert.NotNull(session.FadeStartTicks);
        Assert.InRange(root.Opacity, 0.65, 0.85);
        Assert.Equal(24, appliedContract);
        Assert.InRange(session.FadeDuration!.Value.TotalMilliseconds, 80, 96);
        var start = session.FadeStartTicks!.Value;
        var ticks = Stopwatch.Frequency * session.FadeDuration.Value.TotalSeconds;
        session.PulseFade(start + (long)(ticks * 40 / 96));
        Assert.InRange(root.Opacity, .5799, .5801);
        session.PulseFade(start + (long)(ticks * 80 / 96));
        Assert.InRange(root.Opacity, .2499, .2501);
        session.PulseFade(start + (long)ticks + 1);
        await finishing.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(deadline, session.DeadlineTicks);
        Assert.NotNull(session.CompositionHoldStartTicks);
        Assert.NotNull(session.CompositionHoldEndTicks);
        var held = (session.CompositionHoldEndTicks!.Value - session.CompositionHoldStartTicks!.Value) * 1000d / Stopwatch.Frequency;
        Assert.InRange(held, 64, 120); // Timer dispatch may be late; no additional budget was granted.
        Assert.Contains(phases, phase => phase.StartsWith("CloseVisual phase=composition-done ", StringComparison.Ordinal));
    }

    [WpfFact]
    public async Task Cancel_During_Transparent_Composition_Hold_Does_Not_Wait_Out_64ms()
    {
        using var session = new CloseVisualSession(new Border(), _ => { }, subscribeToRendering: false);
        session.Pulse(TimeSpan.Zero); session.Pulse(TimeSpan.FromMilliseconds(17));
        await Task.Delay(90);
        var finishing = session.FinishAsync();
        session.PulseFade(session.FadeStartTicks!.Value + Stopwatch.Frequency / 10 + 1);
        while (!session.CompositionHoldStartTicks.HasValue && !finishing.IsCompleted) await Task.Delay(1);
        session.Cancel();
        await finishing.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Null(session.CompositionHoldEndTicks);
    }

    [WpfFact]
    public async Task First_Fade_Frame_After_Stall_Uses_Elapsed_Time_And_Cancel_Stops_Late_Pulses()
    {
        var root = new Border { Opacity = 1 };
        using var session = new CloseVisualSession(root, _ => { }, subscribeToRendering: false);
        session.Pulse(TimeSpan.Zero); session.Pulse(TimeSpan.FromMilliseconds(17));
        await Task.Delay(90); // Contraction completes before cleanup; the shared budget still reserves 64ms.
        var finishing = session.FinishAsync();
        var start = session.FadeStartTicks!.Value;
        Assert.InRange(session.FadeDuration!.Value.TotalMilliseconds, 80, 96);
        // No intervening frames: the first arrives halfway through the wall-clock fade.
        session.PulseFade(start + (long)(session.FadeDuration!.Value.TotalSeconds * Stopwatch.Frequency / 2));
        Assert.InRange(root.Opacity, .2499, .2501); // Quadratic EaseOut midpoint after a stalled first frame.
        session.Cancel();
        session.PulseFade(start + Stopwatch.Frequency / 10);
        await finishing.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(1, root.Opacity);
        Assert.False(root.HasAnimatedProperties);
    }

    [WpfFact]
    public async Task Expired_Fade_Deadline_Rejects_Late_Progress_And_Detaches()
    {
        var root = new Border();
        var phases = new List<string>();
        using var session = new CloseVisualSession(root, _ => { }, subscribeToRendering: false, diagnostic: phases.Add);
        session.Pulse(TimeSpan.Zero); session.Pulse(TimeSpan.FromMilliseconds(17));
        await Task.Delay(90);
        var finishing = session.FinishAsync();
        Assert.NotNull(session.FadeStartTicks);
        // Hold the Dispatcher so the queued timeout cannot be the reason late work is rejected.
        while (!session.DeadlineExpired) Thread.SpinWait(1000);
        session.PulseFade(Stopwatch.GetTimestamp());
        var opacity = root.Opacity;
        session.PulseFade(Stopwatch.GetTimestamp() + Stopwatch.Frequency);
        await finishing.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(opacity, root.Opacity);
        Assert.False(root.HasAnimatedProperties);
        Assert.DoesNotContain(phases, phase => phase.StartsWith("CloseVisual phase=fade-done ", StringComparison.Ordinal));
    }

    [WpfFact]
    public async Task Settled_Static_Window_Fast_Cleanup_Completes_Fade_Without_Observer_Render_Loop()
    {
        var host = new TransitionPresenter();
        var root = new Grid { Background = Brushes.Black };
        root.Children.Add(host);
        var window = new Window { Content = root, Width = 300, Height = 240, ShowInTaskbar = false };
        var phases = new List<string>();
        var contracts = 0;
        try
        {
            host.Present(new Border { Background = Brushes.Red }, PageTransitionKind.Immediate);
            window.Show(); window.UpdateLayout();
            await Task.Delay(600); // No enter animation, observer Rendering, manual Pulse or bitmap capture.
            using var session = new CloseVisualSession(root,
                ms => { contracts++; host.BeginClose(ms); }, host.Settle, diagnostic: phases.Add);
            await session.FinishAsync().WaitAsync(TimeSpan.FromSeconds(2)); // Immediate cleanup completion.
            Assert.Equal(1, contracts);
            Assert.Equal(24, session.ContractMilliseconds);
            Assert.True(session.FadeDuration.HasValue, string.Join(Environment.NewLine, phases));
            Assert.InRange(session.FadeDuration!.Value.TotalMilliseconds, 80, 96);
            Assert.Contains(phases, phase => phase.StartsWith("CloseVisual phase=composition-start ", StringComparison.Ordinal));
            Assert.Contains(phases, phase => phase.StartsWith("CloseVisual phase=composition-done ", StringComparison.Ordinal)
                || phase.StartsWith("CloseVisual phase=composition-deadline ", StringComparison.Ordinal));
            Assert.Contains(phases, phase => phase.StartsWith("CloseVisual phase=fade-start ", StringComparison.Ordinal));
            Assert.Contains(phases, phase => phase.StartsWith("CloseVisual phase=fade-done ", StringComparison.Ordinal)
                && phase.Contains("rootOpacity=0.000 ", StringComparison.Ordinal));
            Assert.Contains(phases, phase => phase.StartsWith("CloseVisual phase=dispose ", StringComparison.Ordinal)
                && phase.Contains("rootOpacity=0.000 ", StringComparison.Ordinal));
            Assert.InRange(root.Opacity, 0, .001);
            Assert.False(root.HasAnimatedProperties);
            // Capture only after completion: the static window had no observer-driven render loop.
            var bitmap = new RenderTargetBitmap(100, 100, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(root);
            var pixel = new byte[4]; bitmap.CopyPixels(new Int32Rect(50, 50, 1, 1), pixel, 4, 0);
            Assert.Equal((byte)0, pixel[3]);
            await Task.Delay(120);
            Assert.InRange(root.Opacity, 0, .001);
            Assert.False(root.HasAnimatedProperties);
        }
        finally { window.Close(); }
    }

    [WpfFact]
    public async Task Cancel_During_Fade_Restores_Opacity_Without_Late_Clocks()
    {
        var root = new Border { Background = Brushes.Red };
        var window = new Window { Content = root, Width = 140, Height = 140, ShowInTaskbar = false };
        var fadeStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var phases = new List<string>();
        using var session = new CloseVisualSession(root, _ => { }, diagnostic: phase =>
        {
            phases.Add(phase);
            if (phase.StartsWith("CloseVisual phase=fade-start ", StringComparison.Ordinal)) fadeStarted.TrySetResult(true);
        });
        try
        {
            window.Show(); window.UpdateLayout();
            await Task.Delay(220); // Contraction is complete before cleanup finishes.
            var finishing = session.FinishAsync();
            await fadeStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
            session.Cancel();
            await finishing.WaitAsync(TimeSpan.FromSeconds(2));
            await Task.Delay(180);
            Assert.Equal(1, root.Opacity);
            Assert.False(root.HasAnimatedProperties);
            Assert.DoesNotContain(phases, phase => phase.StartsWith("CloseVisual phase=fade-done ", StringComparison.Ordinal));
        }
        finally { window.Close(); }
    }

    [WpfFact]
    public async Task Broken_Stage_Diagnostic_Does_Not_Prevent_Cancel_And_Finish()
    {
        using var session = new CloseVisualSession(new Border(), _ => { }, subscribeToRendering: false,
            diagnostic: _ => throw new InvalidOperationException("controlled diagnostic failure"));
        session.Cancel();
        await session.FinishAsync().WaitAsync(TimeSpan.FromSeconds(1));
    }

    [WpfFact]
    public async Task Expired_Shared_Deadline_Rejects_Pulse_Before_Queued_Timeout_Continuation()
    {
        var host = new TransitionPresenter();
        host.Present(new Border { Background = Brushes.Red }, PageTransitionKind.Immediate);
        host.ApplyTemplate();
        var contracts = 0;
        using var session = new CloseVisualSession(host, ms => { contracts++; host.BeginClose(ms); }, host.Settle, subscribeToRendering: false);
        var finishing = session.FinishAsync();
        var deadline = session.DeadlineTicks;
        Assert.NotNull(deadline);
        // Deliberately occupy this Dispatcher: timer cancellation may occur, but its
        // continuation cannot dispose the session before the late render opportunity.
        while (!session.DeadlineExpired) Thread.SpinWait(1000);
        Assert.Equal(deadline, session.DeadlineTicks);
        session.Pulse(TimeSpan.Zero); session.Pulse(TimeSpan.FromMilliseconds(17));
        Assert.Equal(1, contracts);
        await finishing.WaitAsync(TimeSpan.FromSeconds(2));
    }

    [WpfFact]
    public async Task Cancel_During_Real_Presenter_Contraction_Removes_Its_Clocks()
    {
        var host = new TransitionPresenter();
        var window = new Window { Content = host, Width = 300, Height = 240, ShowInTaskbar = false };
        host.Present(new Border { Background = Brushes.Red }, PageTransitionKind.Immediate);
        using var session = new CloseVisualSession(host, host.BeginClose, host.Settle);
        try
        {
            window.Show(); window.UpdateLayout();
            session.Pulse(TimeSpan.Zero); session.Pulse(TimeSpan.FromMilliseconds(17));
            var layer = host.CurrentVisualLayer!;
            Assert.True(layer.HasAnimatedProperties);
            session.Cancel();
            Assert.False(layer.HasAnimatedProperties);
            var scale = (ScaleTransform)((TransformGroup)layer.RenderTransform).Children[0];
            Assert.False(scale.HasAnimatedProperties); Assert.Equal(1, scale.ScaleX);
            await session.FinishAsync().WaitAsync(TimeSpan.FromSeconds(1));
            await Task.Delay(90);
            Assert.Equal(1, layer.Opacity); Assert.Equal(1, scale.ScaleX);
        }
        finally { window.Close(); }
    }

    [WpfFact]
    public async Task ReduceMotion_During_Contraction_Bypasses_The_Visual_Budget()
    {
        var previous = MotionPreferences.UserReducedMotion;
        MotionPreferences.UserReducedMotion = false;
        var calls = 0;
        using var session = new CloseVisualSession(new Border(), _ => calls++, subscribeToRendering: false);
        try
        {
            var finishing = session.FinishAsync();
            MotionPreferences.UserReducedMotion = true;
            await finishing.WaitAsync(TimeSpan.FromSeconds(1));
            session.Pulse(TimeSpan.Zero); session.Pulse(TimeSpan.FromMilliseconds(17));
            Assert.Equal(1, calls);
        }
        finally { MotionPreferences.UserReducedMotion = previous; }
    }

    [WpfFact]
    public async Task Contraction_Starts_Immediately_Without_Render_And_Cancel_Unblocks_Finish()
    {
        var calls = 0;
        using var session = new CloseVisualSession(new Border(), _ => calls++, subscribeToRendering: false);
        Assert.Equal(1, calls);
        session.Pulse(TimeSpan.FromMilliseconds(1));
        session.Pulse(TimeSpan.FromMilliseconds(1));
        Assert.Equal(1, calls);
        session.Pulse(TimeSpan.FromMilliseconds(17));
        Assert.Equal(1, calls);
        session.Pulse(TimeSpan.FromMilliseconds(34));
        Assert.Equal(1, calls);
        session.Cancel();
        await session.FinishAsync().WaitAsync(TimeSpan.FromSeconds(1));
        session.Pulse(TimeSpan.FromMilliseconds(50));
        Assert.Equal(1, calls);
    }

    [WpfFact]
    public void Existing_ReducedMotion_Bypasses_Contraction_And_Finish()
    {
        var previous = MotionPreferences.UserReducedMotion;
        MotionPreferences.UserReducedMotion = true;
        try
        {
            var root = new Border();
            var calls = 0;
            using var session = new CloseVisualSession(root, _ => calls++, subscribeToRendering: false);
            Assert.True(session.FinishAsync().IsCompleted);
            Assert.Equal(0, calls);
            Assert.Equal(1, root.Opacity);
            Assert.False(root.HasAnimatedProperties);
        }
        finally { MotionPreferences.UserReducedMotion = previous; }
    }

    [WpfFact]
    public async Task No_Render_Cannot_Hold_Close_And_Late_Render_Cannot_Restart_Clocks()
    {
        var calls = 0;
        using var session = new CloseVisualSession(new Border(), _ => calls++, subscribeToRendering: false);
        var watch = Stopwatch.StartNew();
        await session.FinishAsync().WaitAsync(TimeSpan.FromSeconds(2));
        Assert.InRange(watch.Elapsed.TotalMilliseconds, 90, 800);
        Assert.True(session.TimerUpdateCount > 0);
        Assert.Equal(0, session.RenderingCallbackCount);
        Assert.False(session.HasActiveFadeTimer);
        session.Pulse(TimeSpan.Zero); session.Pulse(TimeSpan.FromMilliseconds(17));
        Assert.Equal(1, calls);
    }

    [WpfFact]
    public async Task Dispatcher_Timer_Completes_Fade_Without_Any_Rendering_Callback()
    {
        var root = new Border();
        using var session = new CloseVisualSession(root, _ => { }, subscribeToRendering: false);
        await session.FinishAsync().WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(0, root.Opacity);
        Assert.True(session.TimerUpdateCount >= 2);
        Assert.Equal(0, session.RenderingCallbackCount);
        Assert.NotNull(session.CompositionHoldStartTicks);
        Assert.False(session.HasActiveFadeTimer);
    }

    [WpfFact]
    public async Task Deadline_Preserves_Last_Dimmed_Opacity_And_Stops_Timer()
    {
        var root = new Border();
        using var session = new CloseVisualSession(root, _ => { }, subscribeToRendering: false);
        var finishing = session.FinishAsync();
        while (!session.FadeStartTicks.HasValue) await Task.Delay(1);
        session.PulseFade(session.FadeStartTicks!.Value + Stopwatch.Frequency / 50);
        var dimmed = root.Opacity;
        Assert.InRange(dimmed, .01, .99);
        while (!session.DeadlineExpired) Thread.SpinWait(1000);
        session.PulseFade(Stopwatch.GetTimestamp());
        await finishing.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(dimmed, root.Opacity);
        Assert.False(session.HasActiveFadeTimer);
        var updates = session.TimerUpdateCount;
        await Task.Delay(70);
        Assert.Equal(updates, session.TimerUpdateCount);
        Assert.Equal(dimmed, root.Opacity);
    }

    [WpfFact]
    public async Task Cancel_Stops_Real_Timer_And_Prevents_Queued_Late_Updates()
    {
        var root = new Border();
        using var session = new CloseVisualSession(root, _ => { }, subscribeToRendering: false);
        var finishing = session.FinishAsync();
        while (session.TimerUpdateCount == 0 && !finishing.IsCompleted) await Task.Delay(1);
        session.Cancel();
        await finishing.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.False(session.HasActiveFadeTimer);
        var updates = session.TimerUpdateCount;
        await Task.Delay(80);
        Assert.Equal(updates, session.TimerUpdateCount);
        Assert.Equal(1, root.Opacity);
        Assert.False(root.HasAnimatedProperties);
    }

    [WpfFact]
    public async Task Slow_Cleanup_Holds_Readable_Content_Then_Renders_Intermediate_Fade_Pixels()
    {
        var content = new Border { Background = Brushes.Red, Width = 100, Height = 100 };
        var backdrop = new Grid { Background = Brushes.Black, Width = 100, Height = 100 };
        var host = new TransitionPresenter();
        host.Present(content, PageTransitionKind.Immediate);
        backdrop.Children.Add(host);
        var window = new Window { Content = backdrop, Width = 140, Height = 140, ShowInTaskbar = false };
        var frame = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var intermediate = false;
        EventHandler rendered = (_, _) =>
        {
            var bitmap = new RenderTargetBitmap(100, 100, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(backdrop);
            var pixel = new byte[4]; bitmap.CopyPixels(new Int32Rect(50, 50, 1, 1), pixel, 4, 0);
            if (pixel[2] is > 5 and < 170) intermediate = true;
            frame.TrySetResult(true);
        };
        var phases = new List<string>();
        using var session = new CloseVisualSession(host, host.BeginClose, host.Settle, diagnostic: phases.Add);
        try
        {
            window.Show(); window.UpdateLayout();
            CompositionTarget.Rendering += rendered;
            await frame.Task.WaitAsync(TimeSpan.FromSeconds(2));
            await Task.Delay(220); // Simulated slow cleanup, no finish request yet.
            var layer = host.CurrentVisualLayer!;
            Assert.InRange(layer.Opacity, .749, .751);
            var scale = (ScaleTransform)((TransformGroup)layer.RenderTransform).Children[0];
            Assert.InRange(scale.ScaleX, .9849, .9851);
            Assert.False(intermediate);
            await session.FinishAsync().WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal(24, session.ContractMilliseconds);
            Assert.InRange(session.FadeDuration!.Value.TotalMilliseconds, 80, 96);
            Assert.NotNull(session.CompositionHoldStartTicks);
            Assert.Contains(phases, phase => phase.StartsWith("CloseVisual phase=composition-done ", StringComparison.Ordinal)
                || phase.StartsWith("CloseVisual phase=composition-deadline ", StringComparison.Ordinal));
            Assert.True(intermediate, "Retained-scene pixels must change across a rendered fade, not just target properties.");
        }
        finally { CompositionTarget.Rendering -= rendered; window.Close(); }
    }
}
