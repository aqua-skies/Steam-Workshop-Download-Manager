using System.ComponentModel;

namespace Swdm2.App.Boot;

/// <summary>Keeps normal window closing cancellable until one bounded cleanup attempt finishes.</summary>
public sealed class ShutdownCoordinator
{
    private readonly Func<Task> _stop;
    private readonly Action _close;
    private readonly Action<Exception> _reportFailure;
    private readonly TimeSpan _timeout;
    private readonly Action? _beginVisualClose;
    private readonly Func<Task>? _finishVisualClose;
    private Task? _completion;
    public bool CanClose { get; private set; }
    public Task Completion => _completion ?? Task.CompletedTask;

    public ShutdownCoordinator(Func<Task> stop, Action close, Action<Exception> reportFailure, TimeSpan? timeout = null,
        Action? beginVisualClose = null, Func<Task>? finishVisualClose = null)
    {
        ArgumentNullException.ThrowIfNull(stop);
        ArgumentNullException.ThrowIfNull(close);
        ArgumentNullException.ThrowIfNull(reportFailure);
        _stop = stop; _close = close; _reportFailure = reportFailure;
        _timeout = timeout ?? TimeSpan.FromSeconds(15);
        _beginVisualClose = beginVisualClose;
        _finishVisualClose = finishVisualClose;
        if (_timeout <= TimeSpan.Zero || _timeout.TotalMilliseconds > uint.MaxValue - 1)
            throw new ArgumentOutOfRangeException(nameof(timeout));
    }

    // Invoked on the window's Dispatcher. Repeated requests remain cancelled and share the same work.
    public void OnClosing(CancelEventArgs e)
    {
        if (CanClose) return;
        e.Cancel = true;
        _completion ??= StopAndCloseAsync();
    }

    private async Task StopAndCloseAsync()
    {
        // Even synchronous cleanup/completion must not reenter Closing before the task is registered.
        await Task.Yield();
        var cleanup = Task.Run(_stop);
        // Cleanup has already started: visual contraction never gates StopAsync.
        try { _beginVisualClose?.Invoke(); }
        catch (Exception ex) { Report(ex); }
        try { await cleanup.WaitAsync(_timeout); }
        catch (Exception ex)
        {
            Report(ex);
            // Timeout releases the UI; still observe a cleanup fault that arrives after closing.
            _ = cleanup.ContinueWith(task => { _ = task.Exception; }, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
        finally
        {
            // Only the final fade can extend cleanup, with a strict 160ms maximum.
            if (_finishVisualClose is not null)
            {
                try { await _finishVisualClose().WaitAsync(TimeSpan.FromMilliseconds(160)); }
                catch (TimeoutException) { /* Visual deadline is expected, not a cleanup failure. */ }
                catch (Exception ex) { Report(ex); }
            }
            CanClose = true;
            try { _close(); }
            catch (Exception ex) { Report(ex); }
        }
    }

    private void Report(Exception exception)
    {
        try { _reportFailure(exception); }
        catch { /* A failed diagnostic sink must never prevent closing. */ }
    }
}

