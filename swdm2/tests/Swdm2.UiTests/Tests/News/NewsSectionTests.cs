using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Swdm2.App.Ui.Pages;
using Swdm2.App.ViewModels;
using Swdm2.App.News;
using Swdm2.App.Configuration;
using Swdm2.Core.Paths;
using System.IO;
using Swdm2.App.Ui.Controls;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.News;
using Xunit;

namespace Swdm2.UiTests.Tests.News;

public sealed class NewsSectionTests
{
    private static readonly AppId Game = new(4000);
    private static NewsItem Item(string title = "Update", string? url = "https://store.steampowered.com/news/")
        => new(new NewsId("news-1"), Game, title)
        {
            Summary = "<p>Hello &amp; welcome</p><script>alert('x')</script>",
            PublishedUtc = new DateTime(2026, 10, 28, 8, 0, 0, DateTimeKind.Utc),
            FeedLabel = "Official", Url = url
        };

    [WpfFact]
    public async Task Successful_Load_Is_Parameterized_And_Sanitized_With_Real_Metadata()
    {
        var source = new ImmediateSource(Item());
        var vm = new NewsSectionPageViewModel(Game, source);
        await vm.LoadAsync();
        Assert.Equal(Game, source.Query!.AppId);
        Assert.Equal(20, source.Query.Count);
        var card = Assert.Single(vm.Items);
        Assert.Equal("Update", card.Title);
        Assert.Equal("Hello & welcome", card.Summary);
        Assert.Contains("Official", card.SourceText);
        Assert.Contains("Steam 新闻", card.SourceText);
        Assert.Contains("2026-10-28", card.DateText);
        Assert.False(vm.IsLoading);
        Assert.False(vm.IsEmpty);
        Assert.False(vm.HasError);
    }

    [WpfFact]
    public async Task Same_Content_Preserves_Collection_Identity_Changed_Content_Replaces_It()
    {
        var source = new ImmediateSource(Item());
        var vm = new NewsSectionPageViewModel(Game, source);
        await vm.LoadAsync();
        var original = vm.Items;
        source.Items = new[] { Item() with { } };
        await vm.LoadAsync();
        Assert.Same(original, vm.Items);
        source.Items = new[] { Item("Changed") };
        await vm.LoadAsync();
        Assert.NotSame(original, vm.Items);
        Assert.Equal("Changed", Assert.Single(vm.Items).Title);
    }

    [WpfFact]
    public async Task Empty_Is_An_Honest_State_And_Failure_Can_Recover()
    {
        var source = new ImmediateSource();
        var vm = new NewsSectionPageViewModel(Game, source);
        await vm.LoadAsync();
        Assert.True(vm.IsEmpty);
        source.Error = NewsError.Timeout;
        await vm.LoadAsync();
        Assert.True(vm.HasError);
        Assert.Contains("超时", vm.ErrorMessage!);
        Assert.False(vm.IsEmpty);
        Assert.True(vm.RetryCommand.CanExecute(null));
        source.Error = null;
        source.Items = new[] { Item() };
        await vm.EnsureLoadedAsync();
        Assert.False(vm.HasError);
        Assert.Single(vm.Items);
    }

    [WpfFact]
    public async Task Cancel_And_Reenter_Rejects_Noncooperative_Late_Result_And_Finally()
    {
        var source = new DeferredSource();
        var vm = new NewsSectionPageViewModel(Game, source);
        var oldLoad = vm.LoadAsync();
        Assert.True(vm.IsLoading);
        vm.CancelInFlight();
        Assert.True(source.Tokens[0].IsCancellationRequested);
        var newLoad = vm.EnsureLoadedAsync();
        source.Requests[0].SetResult(Ok(Item("old")));
        await oldLoad;
        Assert.True(vm.IsLoading);
        Assert.Empty(vm.Items);
        source.Requests[1].SetResult(Ok(Item("new")));
        await newLoad;
        Assert.Equal("new", Assert.Single(vm.Items).Title);
        Assert.False(vm.IsLoading);
    }

    [WpfFact]
    public void Original_Command_Only_Allows_Http_And_Https()
    {
        Uri? opened = null;
        var vm = new NewsSectionPageViewModel(Game, new ImmediateSource(), uri => opened = uri);
        foreach (var url in new[] { "javascript:alert(1)", "file:///C:/secret", "ftp://example.com", "relative" })
        {
            var card = new NewsCardViewModel(Item(url: url));
            Assert.False(vm.OpenOriginalCommand.CanExecute(card));
            vm.OpenOriginalCommand.Execute(card);
            Assert.Null(opened);
        }
        var valid = new NewsCardViewModel(Item());
        Assert.True(vm.OpenOriginalCommand.CanExecute(valid));
        vm.OpenOriginalCommand.Execute(valid);
        Assert.Equal(valid.OriginalUri, opened);
        Assert.Equal("Encoded & text", NewsCardViewModel.PlainText("&lt;b&gt;Encoded&lt;/b&gt; &amp; [b]text[/b]"));
    }

    [WpfFact]
    public async Task More_Requests_A_Bounded_Page_And_Filters_Other_Games()
    {
        var source = new ImmediateSource { Items = Enumerable.Range(1, 20)
            .Select(i => Item() with { Id = new NewsId(i.ToString()) }).ToArray() };
        var vm = new NewsSectionPageViewModel(Game, source);
        await vm.LoadAsync();
        Assert.True(vm.CanLoadMore);
        vm.LoadMoreCommand.Execute(null); // The injected immediate source completes synchronously.
        Assert.Equal(50, source.Query!.Count);
        Assert.NotNull(source.Query.EndDateUnixSeconds);
        Assert.False(vm.CanLoadMore);
        source.Items = new[] { Item() with { AppId = new AppId(550) } };
        await vm.LoadAsync();
        Assert.True(vm.IsEmpty);
    }

    [WpfFact]
    public void Background_Completion_Updates_On_Dispatcher()
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        var original = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
        var frame = new DispatcherFrame();
        var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        timeout.Tick += (_, _) => frame.Continue = false;
        try
        {
            var source = new DeferredSource();
            var vm = new NewsSectionPageViewModel(Game, source);
            var wrongThread = false;
            vm.PropertyChanged += (_, _) => wrongThread |= !dispatcher.CheckAccess();
            var load = vm.LoadAsync();
            _ = Task.Run(() => source.Requests[0].SetResult(Ok(Item())));
            _ = load.ContinueWith(_ => dispatcher.BeginInvoke(new Action(() => frame.Continue = false)), TaskScheduler.Default);
            timeout.Start();
            Dispatcher.PushFrame(frame);
            Assert.True(load.IsCompleted);
            load.GetAwaiter().GetResult();
            Assert.False(wrongThread);
            Assert.Single(vm.Items);
        }
        finally
        {
            timeout.Stop();
            SynchronizationContext.SetSynchronizationContext(original);
        }
    }

    [WpfFact]
    public async Task Detail_Shows_Original_Open_Failure_Without_Leaving_Article()
    {
        var source = new ImmediateSource(Item());
        var vm = new NewsSectionPageViewModel(Game, source, openOriginal: _ => throw new InvalidOperationException());
        var page = new NewsSectionPage(Game, source) { DataContext = vm };
        await vm.EnsureLoadedAsync();
        var card = Assert.Single(vm.Items);
        vm.OpenDetailCommand.Execute(card);
        var error = Assert.IsType<TextBlock>(page.FindName("DetailErrorText"));
        await Dispatcher.Yield(DispatcherPriority.Background);
        Assert.Equal(Visibility.Collapsed, error.Visibility);

        vm.OpenOriginalCommand.Execute(card);
        await Dispatcher.Yield(DispatcherPriority.Background);
        Assert.Same(card, vm.SelectedArticle);
        Assert.Equal(Visibility.Visible, error.Visibility);
        Assert.Contains("无法打开原文", error.Text);
        for (FrameworkElement? parent = error.Parent as FrameworkElement; parent != null; parent = parent.Parent as FrameworkElement)
            Assert.Equal(Visibility.Visible, parent.Visibility);
    }

    [WpfFact]
    public void Page_Requires_Game_And_Activates_Injected_Source_Only_On_Load()
    {
        Assert.Throws<ArgumentNullException>(() => new NewsSectionPage(null!));
        var source = new ImmediateSource(Item());
        var page = new NewsSectionPage(Game, source);
        Assert.Null(source.Query);
        page.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        var vm = Assert.IsType<NewsSectionPageViewModel>(page.DataContext);
        Assert.Single(vm.Items);
        Assert.Equal(Game, vm.GameId);
        Assert.NotNull(page.FindName("SectionTitleText"));
        Assert.True(vm.RefreshCommand.CanExecute(null));
    }

    [WpfFact]
    public async Task Manual_Refresh_Actually_Bypasses_Cache_And_Updates_The_Shared_Snapshot()
    {
        var source = new ImmediateSource(Item("before"));
        var cache = new CachedNewsSource(source);
        var vm = new NewsSectionPageViewModel(Game, cache);
        await vm.LoadAsync();
        source.Items = new[] { Item("after") };
        await vm.LoadAsync();
        Assert.Equal("before", Assert.Single(vm.Items).Title);
        vm.RefreshCommand.Execute(null);
        Assert.Equal("after", Assert.Single(vm.Items).Title);
        var cached = await cache.FetchAsync(new NewsQuery { AppId = Game });
        Assert.Equal("after", Assert.Single(cached.Value!).Title);
    }

    [WpfFact]
    public async Task Canceled_Source_Cannot_Poison_Cache_Or_Overwrite_A_Newer_Refresh()
    {
        var source = new DeferredSource();
        var cache = new CachedNewsSource(source);
        using var cancellation = new CancellationTokenSource();
        var old = cache.FetchAsync(new NewsQuery { AppId = Game }, cancellation.Token);
        cancellation.Cancel();
        var fresh = cache.RefreshAsync(new NewsQuery { AppId = Game });
        source.Requests[0].SetResult(Ok(Item("obsolete")));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => old);
        // Wait for the serialized fresh request to enter the underlying source.
        await source.SecondStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(2, source.Requests.Count);
        source.Requests[1].SetResult(Ok(Item("fresh")));
        await fresh;
        var cached = await cache.FetchAsync(new NewsQuery { AppId = Game });
        Assert.Equal("fresh", Assert.Single(cached.Value!).Title);
    }

    [WpfFact]
    public void Favorites_Persist_Through_ConfigStore_With_Game_Labels_And_Filtering()
    {
        var root = Path.Combine(Path.GetTempPath(), "swdm-news-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new ConfigStore(new PathService(PathMode.Portable, root));
            var favorites = new NewsFavoritesService(store);
            Assert.True(favorites.Toggle(Item(), "Garry's Mod"));
            Assert.True(favorites.Toggle(Item("Other") with { AppId = new AppId(550) }, "Left 4 Dead 2"));
            var restored = new NewsFavoritesService(store);
            Assert.Null(restored.ErrorMessage);
            Assert.Equal(2, restored.Items.Count);
            Assert.Equal("Garry's Mod", Assert.Single(restored.ForGame(Game)).GameName);
            Assert.True(restored.Toggle(Item(), "Garry's Mod"));
            Assert.Empty(new NewsFavoritesService(store).ForGame(Game));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [WpfFact]
    public async Task Detail_Return_Favorites_And_Date_Groups_Work_Without_Replacing_Feed()
    {
        var favorites = new NewsFavoritesService();
        var source = new ImmediateSource(Item(), Item("older") with
        { Id = new NewsId("older"), PublishedUtc = new DateTime(2026, 10, 27, 8, 0, 0, DateTimeKind.Utc) });
        var vm = new NewsSectionPageViewModel(Game, source, favorites: favorites, gameName: "Garry's Mod");
        await vm.LoadAsync();
        var original = vm.Items;
        Assert.Equal(2, vm.Groups.Count);
        var card = vm.Items[0];
        vm.OpenDetailCommand.Execute(card);
        Assert.True(vm.IsDetailOpen);
        Assert.Same(card, vm.SelectedArticle);
        vm.ToggleFavoriteCommand.Execute(card);
        Assert.True(card.IsFavorite);
        Assert.Single(favorites.ForGame(Game));
        vm.BackToListCommand.Execute(null);
        Assert.False(vm.IsDetailOpen);
        Assert.Same(original, vm.Items);
        vm.ShowFavorites = true;
        Assert.Single(Assert.Single(vm.Groups).Cards);
        vm.ToggleFavoriteCommand.Execute(card);
        Assert.Empty(vm.Groups);
        Assert.True(vm.IsEmpty);
    }

    [WpfFact]
    public void Covers_Are_Source_Derived_And_Waterfall_Adapts_Without_Clipping()
    {
        var card = new NewsCardViewModel(Item() with { Summary = "<img src='https://cdn.example.com/cover.jpg'>Text" });
        Assert.True(card.HasCover);
        Assert.Equal("https://cdn.example.com/cover.jpg", card.CoverUri!.AbsoluteUri);
        Assert.Equal("Text", card.Summary);
        Assert.False(new NewsCardViewModel(Item() with { Summary = "<img src='file:///secret'>" }).HasCover);
        var panel = new WaterfallPanel();
        panel.Children.Add(new Border { Height = 100 });
        panel.Children.Add(new Border { Height = 160 });
        panel.Children.Add(new Border { Height = 120 });
        panel.Measure(new Size(900, double.PositiveInfinity));
        panel.Arrange(new Rect(0, 0, 900, panel.DesiredSize.Height));
        Assert.Equal(160, panel.DesiredSize.Height);
        panel.Measure(new Size(260, double.PositiveInfinity));
        panel.Arrange(new Rect(0, 0, 260, panel.DesiredSize.Height));
        Assert.Equal(404, panel.DesiredSize.Height);
        foreach (Border child in panel.Children) Assert.True(child.ActualWidth <= 260);
    }

    [WpfFact]
    public void Read_State_Persists_Independently_Of_Favorites_And_Game()
    {
        var root = Path.Combine(Path.GetTempPath(), "swdm-read-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new ConfigStore(new PathService(PathMode.Portable, root));
            var service = new NewsFavoritesService(store);
            Assert.True(service.MarkRead(Item()));
            Assert.True(service.Toggle(Item(), "Game"));
            Assert.True(service.Toggle(Item(), "Game"));
            var restored = new NewsFavoritesService(store);
            Assert.Empty(restored.Items);
            Assert.True(restored.IsRead(Game, Item().Id));
            Assert.False(restored.IsRead(new AppId(550), Item().Id));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [WpfFact]
    public async Task Patchnotes_Check_Is_Explicit_Game_Scoped_And_Refresh_Hint_Is_Nonblocking()
    {
        var source = new ImmediateSource(Item() with { Tags = new[] { "patchnotes" } });
        AppId? checkedGame = null;
        var favorites = new NewsFavoritesService();
        var vm = new NewsSectionPageViewModel(Game, source, favorites: favorites,
            checkModUpdates: id => { checkedGame = id; return Task.CompletedTask; });
        await vm.LoadAsync();
        Assert.Null(checkedGame);
        var card = Assert.Single(vm.Items);
        vm.OpenDetailCommand.Execute(card);
        Assert.True(card.IsRead);
        Assert.True(favorites.IsRead(Game, card.Item.Id));
        Assert.True(vm.CheckModUpdatesCommand.CanExecute(card));
        Assert.False(vm.CheckModUpdatesCommand.CanExecute(new NewsCardViewModel(Item())));
        vm.CheckModUpdatesCommand.Execute(card);
        Assert.Equal(Game, checkedGame);
        source.Items = new[] { Item("changed") };
        await vm.LoadAsync();
        Assert.Contains("新闻有更新", vm.UpdateHint!);
        Assert.False(vm.HasError);
    }

    [WpfFact]
    public void Library_Favorites_Filter_And_Shared_Read_State_Are_Independent_Of_Mod_Library()
    {
        var service = new NewsFavoritesService();
        service.Toggle(Item(), "Game");
        service.Toggle(Item() with { AppId = new AppId(550) }, "Other");
        var vm = new LibraryNewsFavoritesViewModel(service);
        Assert.Equal(2, vm.Items.Count);
        vm.SelectedGame = vm.Games.Single(g => g.Id == Game);
        var card = Assert.Single(vm.Items);
        vm.ReadCommand.Execute(card);
        Assert.True(Assert.Single(vm.Items).IsRead);
        vm.RemoveCommand.Execute(card);
        Assert.Single(service.Items);
        Assert.True(service.IsRead(Game, card.Item.Id));
    }

    [WpfFact]
    public async Task Cursor_Pages_Continue_Beyond_Fifty_And_Deduplicate_Overlap()
    {
        var rows = Enumerable.Range(0, 83).Select(i => Item() with
        { Id = new NewsId(i.ToString()), PublishedUtc = Item().PublishedUtc!.Value.AddSeconds(-i) }).ToArray();
        var source = new CursorSource(rows);
        var vm = new NewsSectionPageViewModel(Game, source);
        await vm.LoadAsync();
        Assert.Equal(20, vm.Items.Count);
        for (var i = 0; vm.CanLoadMore && i < 10; i++) await vm.LoadMoreAsync();
        Assert.Equal(83, vm.Items.Count);
        Assert.Equal(83, vm.Items.Select(c => c.Id).Distinct().Count());
        Assert.False(vm.CanLoadMore);
        Assert.All(source.Queries.Skip(1), q => Assert.NotNull(q.EndDateUnixSeconds));
        Assert.Equal(new DateTimeOffset(rows[19].PublishedUtc!.Value).ToUnixTimeSeconds() + 1,
            (long)source.Queries[1].EndDateUnixSeconds!.Value);
    }

    [WpfFact]
    public async Task Same_Second_Expands_To_Fifty_Then_Reports_Unresolvable_Boundary()
    {
        var rows = Enumerable.Range(0, 61).Select(i => Item() with { Id = new NewsId(i.ToString()) }).ToArray();
        var source = new CursorSource(rows);
        var vm = new NewsSectionPageViewModel(Game, source);
        await vm.LoadAsync();
        await vm.LoadMoreAsync();
        Assert.Equal(50, vm.Items.Count);
        await vm.LoadMoreAsync();
        Assert.Equal(50, vm.Items.Count);
        Assert.False(vm.CanLoadMore);
        Assert.Contains("同一秒", vm.UpdateHint!);
        Assert.All(source.Queries.Skip(1), q => Assert.Equal(source.Queries[1].EndDateUnixSeconds, q.EndDateUnixSeconds));
    }

    [WpfFact]
    public async Task Rss_First_Page_Disables_History_And_More_Failure_Preserves_Retry_Cursor()
    {
        var rows = Enumerable.Range(0, 20).Select(i => Item() with { Id = new NewsId(i.ToString()) }).ToArray();
        var source = new ImmediateSource(rows.Select(r => r with { Source = NewsSource.StoreRss }).ToArray());
        var vm = new NewsSectionPageViewModel(Game, source);
        await vm.LoadAsync();
        Assert.False(vm.CanLoadMore);
        source.Items = rows;
        await vm.LoadAsync(forceRefresh: true);
        source.Error = NewsError.Network;
        await vm.LoadMoreAsync();
        var cursor = source.Query!.EndDateUnixSeconds;
        Assert.Equal(20, vm.Items.Count);
        Assert.True(vm.CanLoadMore);
        Assert.True(vm.HasError);
        source.Error = null;
        source.Items = Array.Empty<NewsItem>();
        await vm.LoadMoreAsync();
        Assert.Equal(cursor, source.Query!.EndDateUnixSeconds);
        Assert.False(vm.HasError);
    }

    [WpfFact]
    public async Task Force_Refresh_Cancels_And_Rejects_Late_First_Page()
    {
        var source = new DeferredSource();
        var vm = new NewsSectionPageViewModel(Game, source);
        var old = vm.LoadAsync();
        var fresh = vm.LoadAsync(forceRefresh: true);
        Assert.True(source.Tokens[0].IsCancellationRequested);
        source.Requests[1].SetResult(Ok(Item("fresh")));
        await fresh;
        source.Requests[0].SetResult(Ok(Item("old")));
        await old;
        Assert.Equal("fresh", Assert.Single(vm.Items).Title);
    }

    private sealed class CursorSource(NewsItem[] rows) : INewsSource
    {
        public List<NewsQuery> Queries { get; } = new();
        public Task<Result<IReadOnlyList<NewsItem>, NewsError>> FetchAsync(NewsQuery query, CancellationToken ct = default)
        {
            Queries.Add(query);
            return Task.FromResult(Ok(rows.Where(r => query.EndDateUnixSeconds is null ||
                new DateTimeOffset(r.PublishedUtc!.Value).ToUnixTimeSeconds() < query.EndDateUnixSeconds.Value)
                .Take(query.Count).ToArray()));
        }
    }

    private static Result<IReadOnlyList<NewsItem>, NewsError> Ok(params NewsItem[] items)
        => Result<IReadOnlyList<NewsItem>, NewsError>.Ok(items);

    private sealed class ImmediateSource : INewsSource
    {
        public IReadOnlyList<NewsItem> Items { get; set; }
        public NewsError? Error { get; set; }
        public NewsQuery? Query { get; private set; }
        public ImmediateSource(params NewsItem[] items) => Items = items;
        public Task<Result<IReadOnlyList<NewsItem>, NewsError>> FetchAsync(NewsQuery query, CancellationToken ct = default)
        {
            Query = query;
            return Task.FromResult(Error is { } error
                ? Result<IReadOnlyList<NewsItem>, NewsError>.Fail(error)
                : Result<IReadOnlyList<NewsItem>, NewsError>.Ok(Items));
        }
    }

    private sealed class DeferredSource : INewsSource
    {
        public TaskCompletionSource<bool> SecondStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public List<TaskCompletionSource<Result<IReadOnlyList<NewsItem>, NewsError>>> Requests { get; } = new();
        public List<CancellationToken> Tokens { get; } = new();
        public Task<Result<IReadOnlyList<NewsItem>, NewsError>> FetchAsync(NewsQuery query, CancellationToken ct = default)
        {
            var request = new TaskCompletionSource<Result<IReadOnlyList<NewsItem>, NewsError>>();
            Requests.Add(request);
            Tokens.Add(ct);
            if (Requests.Count == 2) SecondStarted.TrySetResult(true);
            return request.Task;
        }
    }
}
