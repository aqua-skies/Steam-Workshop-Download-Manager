using Swdm2.App.News;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.News;
using Xunit;

namespace Swdm2.UiTests.Tests.News;

public sealed class NewsAutoRefreshTests
{
    [WpfFact]
    public async Task Mounted_Section_Refreshes_Through_Force_Path_And_Stops_When_Leaving()
    {
        var source = new Source();
        var vm = new NewsSectionPageViewModel(new AppId(4000), source);
        var poll = new NewsAutoRefresh();
        try
        {
            Assert.Equal(TimeSpan.FromMinutes(30), poll.Interval);
            await poll.RefreshOnceAsync();
            Assert.Equal(0, source.Refreshes);
            poll.Start(vm);
            await poll.RefreshOnceAsync();
            Assert.Equal(1, source.Refreshes);
            Assert.False(vm.IsLoading);
            poll.Stop();
            await poll.RefreshOnceAsync();
            Assert.False(poll.IsRunning);
            Assert.Equal(1, source.Refreshes);
        }
        finally { poll.Stop(); }
    }

    [WpfFact]
    public async Task Leaving_Cancels_InFlight_Poll_And_Rejects_Its_Late_Result()
    {
        var source = new Source { Pending = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        var vm = new NewsSectionPageViewModel(new AppId(4000), source);
        var poll = new NewsAutoRefresh();
        poll.Start(vm);
        var refresh = poll.RefreshOnceAsync();
        Assert.True(vm.IsLoading);
        poll.Stop();
        Assert.True(source.Token.IsCancellationRequested);
        source.Pending.SetResult(Result<IReadOnlyList<NewsItem>, NewsError>.Ok(new[]
        {
            new NewsItem(new NewsId("late"), new AppId(4000), "Late article"),
        }));
        await refresh;
        Assert.Empty(vm.Items);
        Assert.False(vm.IsLoading);
    }

    private sealed class Source : IRefreshableNewsSource
    {
        public int Refreshes;
        public CancellationToken Token;
        public TaskCompletionSource<Result<IReadOnlyList<NewsItem>, NewsError>>? Pending;
        public Task<Result<IReadOnlyList<NewsItem>, NewsError>> FetchAsync(NewsQuery query, CancellationToken ct = default)
            => Task.FromResult(Result<IReadOnlyList<NewsItem>, NewsError>.Ok(Array.Empty<NewsItem>()));
        public Task<Result<IReadOnlyList<NewsItem>, NewsError>> RefreshAsync(NewsQuery query, CancellationToken ct = default)
        {
            Refreshes++;
            Token = ct;
            return Pending?.Task ?? FetchAsync(query, ct);
        }
    }
}
