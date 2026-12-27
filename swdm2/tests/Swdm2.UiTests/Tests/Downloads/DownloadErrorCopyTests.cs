using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Providers;
using Swdm2.Downloads.Queue;
using Xunit;

namespace Swdm2.UiTests.Tests.Downloads;

public sealed class DownloadErrorCopyTests
{
    private sealed class FakeProvider : IDownloadProvider
    {
        public Task PauseAsync(DownloadTaskId id) => Task.CompletedTask;
        public Task CancelAsync(DownloadTaskId id) => Task.CompletedTask;
        public Task<bool> ExecuteAsync(DownloadTaskEntry entry, CancellationToken ct) => Task.FromResult(true);
    }

    private static DownloadTaskRowViewModel Row(Action<string> copy)
    {
        var app = new AppId(4000);
        var task = new Swdm2.Core.Domain.DownloadTask(new DownloadTaskId(Guid.NewGuid()),
            new WorkshopItem(new PublishedFileId(1), app, "Actual addon title"), app, @"C:\mods");
        return new DownloadTaskRowViewModel(task, new FakeProvider(),
            new DownloadScheduler(new DownloadQueue(), (_, _) => Task.FromResult(true), 1), copy);
    }

    private static void Apply(DownloadTaskRowViewModel row, DownloadState state, string? message = null)
        => row.Apply(new ProgressSnapshot(row.Id, state, 0, null, 0, null, (int?)null, message));

    [WpfFact]
    public void Copy_Requires_Failure_And_Direct_Execute_Cannot_Copy_Other_States()
    {
        var copied = new List<string>();
        var row = Row(copied.Add);
        foreach (var state in new[] { DownloadState.Completed, DownloadState.Paused, DownloadState.Downloading })
        {
            Apply(row, state);
            Assert.False(row.CopyErrorCommand.CanExecute(null));
            Assert.Equal(System.Windows.Visibility.Collapsed, row.ErrorActionsVisibility);
            row.CopyErrorCommand.Execute(null);
        }
        Assert.Empty(copied);
        Apply(row, DownloadState.Failed, "actual failure");
        Assert.True(row.CopyErrorCommand.CanExecute(null));
        Assert.Equal(System.Windows.Visibility.Visible, row.ErrorActionsVisibility);
    }

    [WpfFact]
    public void Copy_Contains_Real_Context_And_Advice_While_Removing_Secrets()
    {
        string? copied = null;
        var row = Row(text => copied = text);
        const string error = "HttpRequestException: actual endpoint failure token=secret123 https://user:pass@example.com/a?key=urlSecret\nAuthorization: custom headerSecret\nCookie: sessionSecret";
        Apply(row, DownloadState.Failed, error);
        var original = row.StateText;
        row.CopyErrorCommand.Execute(null);
        Assert.NotNull(copied);
        Assert.Contains("Actual addon title", copied!);
        Assert.Contains("Garry's Mod", copied!);
        Assert.Contains("actual endpoint failure", copied!);
        Assert.Contains("网络连接", copied!);
        foreach (var secret in new[] { "secret123", "urlSecret", "headerSecret", "sessionSecret", "user:pass" })
            Assert.DoesNotContain(secret, copied!);
        Assert.Equal(original, row.StateText);
        Assert.Equal("错误已复制", row.CopyErrorStatus);
    }

    [WpfFact]
    public void Clipboard_Exception_Is_Inline_And_Does_Not_Replace_Original_Error()
    {
        var row = Row(_ => throw new InvalidOperationException("clipboard unavailable"));
        Apply(row, DownloadState.Failed, "provider's actual error");
        var original = row.StateText;
        row.CopyErrorCommand.Execute(null);
        Assert.Equal("复制失败，请稍后重试", row.CopyErrorStatus);
        Assert.Equal(original, row.StateText);
        Assert.Contains("无法确定", row.ErrorAdvice);
        Apply(row, DownloadState.Paused);
        Assert.Empty(row.CopyErrorStatus);
    }

    [WpfFact]
    public void Specific_Advice_Requires_An_Explicit_Error_Identifier()
    {
        var row = Row(_ => { });
        Apply(row, DownloadState.Failed, "UnauthorizedAccessException: write rejected");
        Assert.Contains("写入权限", row.ErrorAdvice);
        Apply(row, DownloadState.Failed, "DiskSpace");
        Assert.Contains("可用空间", row.ErrorAdvice);
        Apply(row, DownloadState.Failed, "unknown server response");
        Assert.Contains("无法确定", row.ErrorAdvice);
    }
}
