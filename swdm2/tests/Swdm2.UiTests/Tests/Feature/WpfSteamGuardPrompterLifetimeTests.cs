using System.Windows;
using System.Windows.Threading;
using Swdm2.App.Session;
using Xunit;

namespace Swdm2.UiTests.Tests.Feature;

public sealed class WpfSteamGuardPrompterLifetimeTests
{
    [WpfFact]
    public async Task Unshown_Owner_Does_Not_Complete_Readiness_And_Cancellation_Is_Observed()
    {
        var owner = new Window();
        using var cancellation = new CancellationTokenSource();
        try
        {
            var waiting = WpfSteamGuardPrompter.WaitForOwnerReadyAsync(
                Dispatcher.CurrentDispatcher, () => owner, cancellation.Token);
            await Task.Delay(75);
            Assert.False(waiting.IsCompleted);
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        }
        finally { owner.Close(); }
    }

    [WpfFact]
    public async Task Owner_Created_After_Request_Is_Still_Awaited_And_Close_Returns_Null()
    {
        Window? owner = null;
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var waiting = WpfSteamGuardPrompter.WaitForOwnerReadyAsync(
            Dispatcher.CurrentDispatcher, () => owner, cancellation.Token);
        await Task.Delay(50);
        Assert.False(waiting.IsCompleted);
        owner = new Window();
        try
        {
            await Task.Delay(75);
            Assert.False(waiting.IsCompleted);
            owner.Close();
            Assert.Null(await waiting);
        }
        finally { owner.Close(); }
    }

    [WpfFact]
    public async Task Precanceled_Prompt_Does_Not_Create_A_Dialog()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new WpfSteamGuardPrompter().PromptGuardCodeAsync("fixture-account", cancellation.Token));
    }
}
