// The UI fallback keeps STA execution and failure evidence; verdicts and lifecycle
// handling are shared with the other drivers so skipped validation cannot pass.
using FlaUI.Core.Capturing;
using Swdm2.TestDrivers;
using System.Windows;
using System.Windows.Threading;

var artifactsDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "TestArtifacts"));
Directory.CreateDirectory(artifactsDir);
void CaptureFailure(string testName)
{
    var safeName = string.Concat(testName.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
    var path = Path.Combine(artifactsDir, $"fail_{safeName}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
    Swdm2.UiTests.OwnedWindowFailureCapture.Save(path);
}

var exitCode = 3;
var sta = new Thread(() =>
{
    var dispatcher = Dispatcher.CurrentDispatcher;
    try
    {
        // Keep one Application and one STA dispatcher alive for the complete run.
        // Tests and their lifecycle continuations must capture the same context.
        var application = Application.Current ?? new Application();
        application.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
        void Wait(Task task) => AwaitWithDispatcher(task, dispatcher, TimeSpan.FromMinutes(2));
        if (args.Contains("--self-test"))
        {
            exitCode = ReflectionTestRunner.SelfTest(Wait);
            Wait(VerifyDispatcherAsync());
            try
            {
                AwaitWithDispatcher(new TaskCompletionSource().Task, dispatcher, TimeSpan.FromMilliseconds(25));
                throw new InvalidOperationException("Dispatcher timeout probe did not fail.");
            }
            catch (TestAwaitTimeoutException) { Console.WriteLine("[PASS] Dispatcher timeout probe"); }
        }
        else
        {
            exitCode = ReflectionTestRunner.Run(
                typeof(Swdm2.UiTests.Tests.Smoke.AppLaunchSmokeTests).Assembly,
                "UiTestsDriver", args, CaptureFailure, Wait,
                (task, timeout) => AwaitWithDispatcher(task, dispatcher, timeout));
        }
    }
    catch (Exception ex)
    {
        exitCode = 3;
        Console.WriteLine($"UiTestsDriver: DRIVER-LEVEL FAILURE: {ex}");
    }
    finally
    {
        Application.Current?.Shutdown();
        if (!dispatcher.HasShutdownStarted) dispatcher.InvokeShutdown();
        SynchronizationContext.SetSynchronizationContext(null);
    }
}) { IsBackground = true };
sta.SetApartmentState(ApartmentState.STA);
sta.Start();
// Also bound synchronous constructors/tests, which cannot be interrupted by a frame timer.
if (!sta.Join(TimeSpan.FromMinutes(30)))
{
    Console.Error.WriteLine("[DRIVER-ERROR] UiTestsDriver: exceeded the 30 minute run limit.");
    return 3;
}
return exitCode;

static void AwaitWithDispatcher(Task task, Dispatcher dispatcher, TimeSpan timeout)
{
    dispatcher.VerifyAccess();
    if (!task.IsCompleted)
    {
        var frame = new DispatcherFrame();
        var timedOut = false;
        var timer = new DispatcherTimer(DispatcherPriority.Send, dispatcher) { Interval = timeout };
        timer.Tick += (_, _) => { timedOut = true; frame.Continue = false; };
        // The continuation need not run on the UI thread; waking the frame does.
        _ = task.ContinueWith(_ => dispatcher.BeginInvoke(DispatcherPriority.Send,
            new Action(() => frame.Continue = false)), CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        timer.Start();
        try { Dispatcher.PushFrame(frame); }
        finally { timer.Stop(); }
        if (!task.IsCompleted)
            throw new TestAwaitTimeoutException(timedOut
                ? $"UI async operation exceeded {timeout}."
                : "UI dispatcher stopped before the async operation completed.");
    }
    // Always observe failure/cancellation after pumping; completion alone is not success.
    task.GetAwaiter().GetResult();
}

static async Task VerifyDispatcherAsync()
{
    await Dispatcher.Yield();
    await Task.Delay(1);
    if (!Application.Current.Dispatcher.CheckAccess() || SynchronizationContext.Current is not DispatcherSynchronizationContext)
        throw new InvalidOperationException("Async continuation left the Application dispatcher.");
    Console.WriteLine("[PASS] Dispatcher async continuation probe");
}
