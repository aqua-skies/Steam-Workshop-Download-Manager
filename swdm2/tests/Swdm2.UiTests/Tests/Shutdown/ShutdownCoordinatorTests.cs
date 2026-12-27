using System.ComponentModel;
using System.Windows.Threading;
using Swdm2.App.Boot;

namespace Swdm2.UiTests.Tests.Shutdown;

public sealed class ShutdownCoordinatorTests
{
    [WpfFact]
    public async Task Visual_Contraction_Runs_Alongside_Cleanup_And_Final_Fade_Is_Bounded()
    {
        var cleanup = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var visualPending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var beginCalls = 0; var finishCalls = 0; var closes = 0;
        var gate = new ShutdownCoordinator(() => { started.TrySetResult(true); return cleanup.Task; },
            () => closes++, _ => { }, beginVisualClose: () => beginCalls++,
            finishVisualClose: () => { finishCalls++; return visualPending.Task; });
        gate.OnClosing(new CancelEventArgs()); gate.OnClosing(new CancelEventArgs());
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(1, beginCalls); Assert.Equal(0, finishCalls); Assert.False(gate.CanClose);
        var budget = System.Diagnostics.Stopwatch.StartNew();
        cleanup.SetResult(true);
        await gate.Completion.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.InRange(budget.Elapsed.TotalMilliseconds, 120, 800);
        Assert.Equal(1, finishCalls); Assert.Equal(1, closes); Assert.True(gate.CanClose);
        Assert.False(visualPending.Task.IsCompleted); // A noncooperative visual cannot hold shutdown.
        visualPending.TrySetResult(true);
    }

    [WpfFact]
    public async Task Pending_Cleanup_Blocks_Repeated_Close_Once_And_Leaves_Dispatcher_Responsive()
    {
        var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var dispatcher = Dispatcher.CurrentDispatcher;
        var calls = 0; var closes = 0; var errors = new List<Exception>();
        ShutdownCoordinator gate = null!;
        gate = new ShutdownCoordinator(() =>
        {
            Interlocked.Increment(ref calls); started.TrySetResult(true); return pending.Task;
        }, () =>
        {
            Assert.True(dispatcher.CheckAccess());
            var finalClose = new CancelEventArgs(); gate.OnClosing(finalClose);
            Assert.False(finalClose.Cancel); ++closes;
        }, errors.Add);
        var first = new CancelEventArgs(); gate.OnClosing(first);
        var repeated = new CancelEventArgs(); gate.OnClosing(repeated);
        var shared = gate.Completion;
        Assert.True(first.Cancel); Assert.True(repeated.Cancel);
        Assert.Same(shared, gate.Completion);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var processed = false;
        await dispatcher.InvokeAsync(() => processed = true, DispatcherPriority.Background).Task;
        Assert.True(processed); Assert.False(gate.CanClose); Assert.False(shared.IsCompleted);
        Assert.Equal(1, Volatile.Read(ref calls)); Assert.Equal(0, closes);
        pending.SetResult(true);
        await shared.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(gate.CanClose); Assert.Equal(1, closes); Assert.Empty(errors);
        var later = new CancelEventArgs(); gate.OnClosing(later);
        Assert.False(later.Cancel); Assert.Equal(1, calls); Assert.Equal(1, closes);
    }

    [WpfFact]
    public async Task Cleanup_Exception_Is_Reported_And_Still_Allows_Close()
    {
        var failure = new InvalidOperationException("controlled cleanup failure");
        var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var errors = new List<Exception>(); var closes = 0;
        var gate = new ShutdownCoordinator(() => pending.Task, () => ++closes, errors.Add);
        var request = new CancelEventArgs(); gate.OnClosing(request);
        Assert.True(request.Cancel);
        pending.SetException(failure);
        await gate.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Same(failure, Assert.Single(errors)); Assert.True(gate.CanClose); Assert.Equal(1, closes);
        var retry = new CancelEventArgs(); gate.OnClosing(retry); Assert.False(retry.Cancel);
    }

    [WpfFact]
    public async Task Noncooperative_Cleanup_Has_A_Deadline_And_A_Broken_Diagnostic_Cannot_Block_Close()
    {
        var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0; var closes = 0; Exception? reported = null;
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new ShutdownCoordinator(() => { Interlocked.Increment(ref calls); started.TrySetResult(true); return pending.Task; }, () => ++closes,
            error => { reported = error; throw new InvalidOperationException("controlled sink failure"); }, TimeSpan.FromMilliseconds(50));
        var request = new CancelEventArgs(); gate.OnClosing(request);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await gate.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsType<TimeoutException>(reported); Assert.True(gate.CanClose); Assert.Equal(1, closes);
        Assert.False(pending.Task.IsCompleted); Assert.Equal(1, Volatile.Read(ref calls));
        var retry = new CancelEventArgs(); gate.OnClosing(retry); Assert.False(retry.Cancel);
        pending.SetException(new InvalidOperationException("controlled late cleanup failure"));
        await Task.Yield();
        Assert.Equal(1, closes);
    }
}
