using System.Collections.Concurrent;
using SteamKit2;
using Swdm2.Steam.Cdn;
using Xunit;

namespace Swdm2.Steam.Tests.Cdn;

public sealed class LoginConnectionRetryTests
{
    private sealed class Callbacks : IDisposable
    {
        internal SteamKitSessionManager.LoginEvents Events = null!;
        internal readonly ConcurrentQueue<Action> Queue = new();
        internal readonly TaskCompletionSource<bool> Submitted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal int Connections, Submissions, Disconnects, Disposals, Ticks;
        internal Action? OnConnect;
        internal Action? OnSubmit;
        internal Action? OnDisconnect;
        internal IDisposable Subscribe(SteamKitSessionManager.LoginEvents events)
        {
            Events = events;
            return this;
        }
        internal void Tick()
        {
            Interlocked.Increment(ref Ticks);
            if (Queue.TryDequeue(out var callback)) callback();
            else Thread.Sleep(1); // Bounded fake of SteamKit RunWaitCallbacks.
        }
        internal Task<(EResult Result, ulong SteamId)> Run(TimeSpan? budget = null, CancellationToken ct = default,
            Action<string>? diagnostic = null)
            => SteamKitSessionManager.RunLoginCallbacksAsync(Subscribe, Tick,
                () => { Connections++; OnConnect?.Invoke(); },
                () => { Submissions++; Submitted.TrySetResult(true); OnSubmit?.Invoke(); },
                () => { Disconnects++; OnDisconnect?.Invoke(); }, budget ?? TimeSpan.FromSeconds(5), ct, diagnostic);
        public void Dispose() => Disposals++;
    }

    [Fact]
    public async Task Early_Disconnects_Advance_To_Next_Candidate_And_Submit_Only_Once()
    {
        var c = new Callbacks();
        c.OnConnect = () => c.Queue.Enqueue(c.Connections < 3
            ? () => c.Events.Disconnected(false)
            : () => c.Events.Connected());
        c.OnSubmit = () =>
        {
            c.Queue.Enqueue(() => c.Events.Connected()); // Duplicate must not replay credentials.
            c.Queue.Enqueue(() => c.Events.LoggedOn((EResult.OK, 123)));
        };
        Assert.Equal((EResult.OK, 123UL), await c.Run().WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(3, c.Connections);
        Assert.Equal(1, c.Submissions);
        Assert.Equal(0, c.Disconnects);
        Assert.Equal(1, c.Disposals);
        var ticks = c.Ticks;
        // Even a callback retained by a caller cannot cause actions after cleanup.
        c.Events.Disconnected(false);
        c.Events.Connected();
        Assert.Equal(3, c.Connections);
        Assert.Equal(1, c.Submissions);
        Assert.Equal(ticks, c.Ticks);
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 1)]
    public async Task Retry_Limit_Or_User_Disconnect_Ends_Promptly(bool userInitiated, int expected)
    {
        var c = new Callbacks();
        c.OnConnect = () => c.Queue.Enqueue(() => c.Events.Disconnected(userInitiated));
        Assert.Equal(EResult.NoConnection, (await c.Run().WaitAsync(TimeSpan.FromSeconds(3))).Result);
        Assert.Equal(expected, c.Connections);
        Assert.Equal(0, c.Submissions);
        Assert.Equal(1, c.Disconnects);
        Assert.Equal(1, c.Disposals);
    }

    [Fact]
    public async Task Cancellation_During_Pending_Disconnect_Prevents_Reconnect_And_Detaches()
    {
        using var cancellation = new CancellationTokenSource();
        var c = new Callbacks();
        c.OnConnect = () => c.Queue.Enqueue(() =>
        {
            cancellation.Cancel();
            c.Events.Disconnected(false);
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => c.Run(ct: cancellation.Token));
        c.Events.Disconnected(false);
        Assert.Equal(1, c.Connections);
        Assert.Equal(0, c.Submissions);
        Assert.Equal(1, c.Disconnects);
        Assert.Equal(1, c.Disposals);
    }

    [Fact]
    public async Task Connection_And_Logon_Share_One_Deadline()
    {
        var c = new Callbacks();
        var attempt = c.Run(TimeSpan.FromSeconds(2));
        // Spend most of the budget before Connected. A fresh two second login
        // timeout would fail the bounded wait below even though Connected arrived.
        await Task.Delay(1300);
        c.Queue.Enqueue(() => c.Events.Connected());
        await c.Submitted.Task.WaitAsync(TimeSpan.FromSeconds(1));
        Assert.Equal(EResult.Timeout, (await attempt.WaitAsync(TimeSpan.FromMilliseconds(1100))).Result);
        Assert.Equal(1, c.Connections);
        Assert.Equal(1, c.Submissions);
        Assert.Equal(1, c.Disconnects);
        Assert.Equal(1, c.Disposals);
        c.Events.Disconnected(false);
        Assert.Equal(1, c.Connections);
    }

    [Fact]
    public async Task Deadline_Cleanup_Fences_A_Callback_Already_Being_Dispatched()
    {
        var c = new Callbacks();
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cleanup = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        c.OnConnect = () => c.Queue.Enqueue(() =>
        {
            entered.TrySetResult(true);
            if (!release.Wait(TimeSpan.FromSeconds(5))) throw new InvalidOperationException("test release missing");
            c.Events.Disconnected(false);
            c.Events.Connected();
        });
        c.OnDisconnect = () => cleanup.TrySetResult(true);
        var attempt = c.Run(TimeSpan.FromMilliseconds(500));
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await cleanup.Task.WaitAsync(TimeSpan.FromSeconds(3));
            // Finally has fenced callbacks and disconnected, but must still await
            // the in-flight pump invocation before releasing subscriptions.
            Assert.False(attempt.IsCompleted);
            Assert.Equal(0, c.Disposals);
        }
        finally { release.Set(); }
        Assert.Equal(EResult.Timeout, (await attempt.WaitAsync(TimeSpan.FromSeconds(3))).Result);
        Assert.Equal(1, c.Connections);
        Assert.Equal(0, c.Submissions);
        Assert.Equal(1, c.Disconnects);
        Assert.Equal(1, c.Disposals);
    }

    [Theory]
    [InlineData(EResult.OK)]
    [InlineData(EResult.InvalidPassword)]
    [InlineData(EResult.RateLimitExceeded)]
    [InlineData(EResult.AccountLoginDeniedNeedTwoFactor)]
    public async Task Logon_Result_Is_Not_Retried_And_Login_Subscriptions_Are_Released(EResult result)
    {
        var c = new Callbacks();
        c.OnConnect = () => c.Queue.Enqueue(() => c.Events.Connected());
        c.OnSubmit = () => c.Queue.Enqueue(() =>
        {
            c.Events.LoggedOn((result, 123));
            c.Events.Disconnected(false); // Same callback batch after LoggedOn.
        });
        Assert.Equal(result, (await c.Run().WaitAsync(TimeSpan.FromSeconds(3))).Result);
        Assert.Equal(1, c.Connections);
        Assert.Equal(1, c.Submissions);
        Assert.Equal(result == EResult.OK ? 0 : 1, c.Disconnects);
        Assert.Equal(1, c.Disposals);
    }

    [Fact]
    public async Task Disconnect_After_Connected_Ends_Login_Without_Resubmitting()
    {
        var c = new Callbacks();
        c.OnConnect = () => c.Queue.Enqueue(() => c.Events.Connected());
        c.OnSubmit = () => c.Queue.Enqueue(() => c.Events.Disconnected(false));
        Assert.Equal(EResult.NoConnection, (await c.Run().WaitAsync(TimeSpan.FromSeconds(3))).Result);
        Assert.Equal(1, c.Connections);
        Assert.Equal(1, c.Submissions);
        Assert.Equal(1, c.Disconnects);
        Assert.Equal(1, c.Disposals);
    }

    [Fact]
    public async Task Callback_TimeoutException_Is_Propagated_And_Subscriptions_Are_Released()
    {
        var disposed = 0;
        var disconnected = 0;
        var error = await Assert.ThrowsAsync<TimeoutException>(() => SteamKitSessionManager.RunLoginCallbacksAsync(
            _ => new OnDispose(() => disposed++), () => throw new TimeoutException("pump fault"),
            () => { }, () => { }, () => disconnected++, TimeSpan.FromSeconds(5), default));
        Assert.Equal("pump fault", error.Message);
        Assert.Equal(1, disposed);
        Assert.Equal(1, disconnected);
    }

    private sealed class OnDispose(Action action) : IDisposable
    {
        public void Dispose() => action();
    }

    [Theory]
    [InlineData(false, EResult.OK)]
    [InlineData(true, EResult.OK)]
    [InlineData(false, EResult.RateLimitExceeded)]
    [InlineData(true, EResult.RateLimitExceeded)]
    public async Task Diagnostic_Contains_Only_Metadata_And_Sink_Faults_Cannot_Change_Logon(bool throwingSink, EResult resultCode)
    {
        var c = new Callbacks();
        var lines = new ConcurrentQueue<string>();
        var login = new SteamSessionLogin("private-account-marker", "private-password-marker", "private-guard-marker");
        c.OnConnect = () => c.Queue.Enqueue(() => c.Events.Connected());
        c.OnSubmit = () => SteamKitSessionManager.SubmitLogOn(login,
            () => throw new InvalidOperationException("expected account dispatch"),
            details =>
            {
                Assert.Equal(login.Username, details.Username);
                Assert.Equal(login.Password, details.Password);
                Assert.Equal(login.GuardCode, details.TwoFactorCode);
                c.Queue.Enqueue(() => c.Events.LoggedOn((resultCode, 123987654321UL)));
            });
        var result = await c.Run(diagnostic: line =>
        {
            lines.Enqueue(line);
            if (throwingSink) throw new InvalidOperationException("private-sink-exception-marker");
        }).WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal((resultCode, 123987654321UL), result);
        Assert.Equal(1, c.Connections);
        Assert.Equal(1, c.Submissions);
        Assert.Equal(resultCode == EResult.OK ? 0 : 1, c.Disconnects);
        Assert.Equal(1, c.Disposals);
        Assert.Contains(lines, line => line.Contains("stage=connect-start;"));
        Assert.Contains(lines, line => line.Contains("stage=logged-on;") && line.Contains($"result={resultCode};"));
        Assert.Contains(lines, line => line.Contains("stage=pump-stopped;"));
        Assert.All(lines, line =>
        {
            Assert.Matches(@"^stage=[a-z-]+;phase=(connecting|logon);attempt=[0-3];elapsedMs=[0-9]+;result=[A-Za-z]*;userInitiated=(True|False)?$", line);
            foreach (var secret in new[] { login.Username!, login.Password!, login.GuardCode!,
                         "123987654321", "private-sink-exception-marker" })
                Assert.DoesNotContain(secret, line);
        });
    }
}
