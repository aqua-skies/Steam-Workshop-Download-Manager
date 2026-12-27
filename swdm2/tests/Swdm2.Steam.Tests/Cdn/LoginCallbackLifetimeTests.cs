using SteamKit2;
using Swdm2.Steam.Cdn;
using Xunit;

namespace Swdm2.Steam.Tests.Cdn;

public sealed class LoginCallbackLifetimeTests
{
    private sealed class ControlledCallbacks
    {
        internal readonly TaskCompletionSource<bool> Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal int Active;
        internal int Calls;
        internal int Disconnects;
        internal void Tick()
        {
            Interlocked.Increment(ref Active);
            try
            {
                Interlocked.Increment(ref Calls);
                Started.TrySetResult(true);
                // Finite controlled callback wait, corresponding to RunWaitCallbacks' bounded poll.
                Thread.Sleep(2);
            }
            finally { Interlocked.Decrement(ref Active); }
        }
        internal void Disconnect() => Interlocked.Increment(ref Disconnects);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Unconnected_Login_Ends_Pump_On_Timeout_Or_Caller_Cancellation_And_Can_Login_Again(bool cancel)
    {
        var callbacks = new ControlledCallbacks();
        using var cancellation = new CancellationTokenSource();
        var connected = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var loggedOn = new TaskCompletionSource<(EResult, ulong)>(TaskCreationOptions.RunContinuationsAsynchronously);
        var submissions = 0;
        var attempt = SteamKitSessionManager.RunLoginCallbacksAsync(connected.Task, loggedOn.Task,
            callbacks.Tick, () => { }, () => submissions++, callbacks.Disconnect,
            cancel ? TimeSpan.FromSeconds(5) : TimeSpan.FromMilliseconds(80), cancellation.Token);
        await callbacks.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (cancel)
        {
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => attempt.WaitAsync(TimeSpan.FromSeconds(5)));
        }
        else Assert.Equal(EResult.Timeout, (await attempt.WaitAsync(TimeSpan.FromSeconds(5))).Result);
        Assert.Equal(0, submissions);
        Assert.Equal(1, callbacks.Disconnects);
        Assert.Equal(0, Volatile.Read(ref callbacks.Active));
        var callsAfterExit = Volatile.Read(ref callbacks.Calls);

        var secondConnected = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondLogged = new TaskCompletionSource<(EResult, ulong)>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondCallbacks = new ControlledCallbacks();
        var second = await SteamKitSessionManager.RunLoginCallbacksAsync(secondConnected.Task, secondLogged.Task,
            secondCallbacks.Tick, () => secondConnected.SetResult(true), () => secondLogged.SetResult((EResult.OK, 123)),
            secondCallbacks.Disconnect, TimeSpan.FromSeconds(5), default).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal((EResult.OK, 123UL), second);
        Assert.Equal(0, secondCallbacks.Active);
        Assert.Equal(0, secondCallbacks.Disconnects);
        Assert.Equal(callsAfterExit, Volatile.Read(ref callbacks.Calls));
    }

    [Fact]
    public async Task Unexpected_Callback_Fault_Is_Observed_And_Disconnects_Without_Fake_Success()
    {
        var disconnected = 0;
        var connected = new TaskCompletionSource<bool>();
        var logged = new TaskCompletionSource<(EResult, ulong)>();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => SteamKitSessionManager.RunLoginCallbacksAsync(
            connected.Task, logged.Task, () => throw new InvalidOperationException("callback fault"),
            () => { }, () => { }, () => disconnected++, TimeSpan.FromSeconds(5), default));
        Assert.Equal("callback fault", error.Message);
        Assert.Equal(1, disconnected);
    }
}
