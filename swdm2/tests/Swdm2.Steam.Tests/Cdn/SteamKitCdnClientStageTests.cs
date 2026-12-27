using Swdm2.Steam.Cdn;
using Xunit;

namespace Swdm2.Steam.Tests.Cdn;

public sealed class SteamKitCdnClientStageTests
{
    [Theory]
    [InlineData("details")]
    [InlineData("pics-token")]
    [InlineData("pics-product")]
    [InlineData("depot-key")]
    public async Task Actual_Job_Wait_Helper_Cancels_Without_Waiting_For_Late_Completion(string stage)
    {
        var client = new SteamKitCdnClient(new SteamKitSessionManager());
        var diagnostics = new List<string>();
        client.ResolveDiagnostic = diagnostics.Add;
        var oldJob = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancel = new CancellationTokenSource();
        // This is the helper called by all four real AsyncJob awaits, not a resolver seam.
        var waiting = client.AwaitResolveStageAsync(stage, () => oldJob.Task, cancel.Token);
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await waiting.WaitAsync(TimeSpan.FromSeconds(1));
        });
        Assert.False(oldJob.Task.IsCompleted); // Underlying SteamKit job keeps its existing timeout.
        Assert.Contains(diagnostics, line => line.StartsWith($"stage={stage};phase=fault;", StringComparison.Ordinal));

        var newJob = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var next = client.AwaitResolveStageAsync(stage, () => newJob.Task, CancellationToken.None);
        oldJob.SetResult(17); // A callback from the cancelled wait cannot complete a new operation.
        Assert.False(next.IsCompleted);
        newJob.SetResult(29);
        Assert.Equal(29, await next.WaitAsync(TimeSpan.FromSeconds(1)));
        Assert.Equal(1, diagnostics.Count(line => line.StartsWith($"stage={stage};phase=end;", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Job_Timeout_Is_Preserved_And_Diagnostic_Does_Not_Expose_Message()
    {
        var client = new SteamKitCdnClient(new SteamKitSessionManager());
        var diagnostics = new List<string>();
        client.ResolveDiagnostic = diagnostics.Add;
        var fault = new TimeoutException("sensitive response text");
        var observed = await Assert.ThrowsAsync<TimeoutException>(() => client.AwaitResolveStageAsync<int>(
            "pics-product", () => Task.FromException<int>(fault), CancellationToken.None));
        Assert.Same(fault, observed);
        Assert.Contains(diagnostics, line => line.EndsWith("error=TimeoutException", StringComparison.Ordinal));
        Assert.DoesNotContain(diagnostics, line => line.Contains("sensitive", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Broken_Diagnostic_Does_Not_Change_Job_Result()
    {
        var client = new SteamKitCdnClient(new SteamKitSessionManager())
        {
            ResolveDiagnostic = _ => throw new InvalidOperationException("controlled observer failure")
        };
        Assert.Equal(41, await client.AwaitResolveStageAsync("details", () => Task.FromResult(41), CancellationToken.None));
    }
}
