using System.IO;
using System.Text.Json.Nodes;
using Swdm2.App.News;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.News;
using Xunit;

namespace Swdm2.UiTests.Tests.News;

public sealed class NewsCacheTests
{
    private static readonly AppId Game = new(4000);
    private static NewsQuery Query => new() { AppId = Game };
    private static NewsItem Item(string title) => new(new NewsId("article"), Game, title, new[] { "patchnotes" })
    { Summary = "Body", PublishedUtc = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc), Source = NewsSource.StoreRss };
    private static string Root() => Path.Combine(Path.GetTempPath(), "swdm-news-cache-" + Guid.NewGuid().ToString("N"));

    [WpfFact]
    public async Task Restart_Shows_Expired_Disk_Cache_Before_Refresh_And_Keeps_It_On_Failure()
    {
        var root = Root();
        try
        {
            await new CachedNewsSource(new Source { Items = new[] { Item("old") } }, cacheDirectory: root).RefreshAsync(Query);
            var network = new Source { Pending = new(TaskCreationOptions.RunContinuationsAsynchronously) };
            var cache = new CachedNewsSource(network, TimeSpan.Zero, root);
            var vm = new NewsSectionPageViewModel(Game, cache);
            var loading = vm.LoadAsync();
            await network.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal("old", Assert.Single(vm.Items).Title);
            Assert.True(vm.IsLoading);
            Assert.Contains("已过期", vm.UpdateHint!);
            network.Pending.SetResult(Result<IReadOnlyList<NewsItem>, NewsError>.Fail(NewsError.Network));
            await loading;
            Assert.Equal("old", Assert.Single(vm.Items).Title);
            Assert.True(vm.HasError);
            Assert.Contains("尚未获得最新", vm.UpdateHint!);
            Assert.Equal(NewsSource.StoreRss, Assert.Single(vm.Items).Item.Source);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [WpfFact]
    public async Task Fresh_Refresh_Replaces_Disk_And_Identical_Content_Keeps_Card_Instances()
    {
        var root = Root();
        try
        {
            var source = new Source { Items = new[] { Item("same") } };
            var cache = new CachedNewsSource(source, cacheDirectory: root);
            var vm = new NewsSectionPageViewModel(Game, cache);
            await vm.LoadAsync();
            var card = Assert.Single(vm.Items);
            await vm.LoadAsync(forceRefresh: true);
            Assert.Same(card, Assert.Single(vm.Items));
            source.Items = new[] { Item("changed") };
            await vm.LoadAsync(forceRefresh: true);
            Assert.Contains("新闻有更新", vm.UpdateHint!);
            var restart = new CachedNewsSource(new Source(), cacheDirectory: root);
            Assert.Equal("changed", Assert.Single((await restart.ReadCachedAsync(Query))!.Items).Title);
            Assert.Empty(Directory.GetFiles(root, "*.tmp"));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [WpfFact]
    public async Task Corrupt_Or_Wrong_Game_Or_Version_Cache_Is_Rejected_And_Network_Recovers()
    {
        var root = Root();
        try
        {
            foreach (var fault in new[] { "json", "game", "item", "version", "query" })
            {
                await new CachedNewsSource(new Source { Items = new[] { Item("old") } }, cacheDirectory: root).RefreshAsync(Query);
                var path = Assert.Single(Directory.GetFiles(root, "*.json"));
                var json = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
                if (fault == "game") json["AppId"] = 440;
                if (fault == "item") json["Items"]![0]!["AppId"] = 440;
                if (fault == "version") json["Version"] = 999;
                if (fault == "query") json["Query"] = "other";
                await File.WriteAllTextAsync(path, fault == "json" ? "{broken" : json.ToJsonString());
                var cache = new CachedNewsSource(new Source { Items = new[] { Item("recovered") } }, cacheDirectory: root);
                Assert.Null(await cache.ReadCachedAsync(Query));
                Assert.NotNull(cache.CacheError);
                var vm = new NewsSectionPageViewModel(Game, cache);
                await vm.LoadAsync();
                Assert.False(vm.HasError);
                Assert.Equal("recovered", Assert.Single(vm.Items).Title);
                Assert.Null(cache.CacheError);
            }
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [WpfFact]
    public async Task Stable_Query_Hash_Isolates_Game_Count_Language_Feeds_And_Cursor()
    {
        var root = Root();
        try
        {
            var cache = new CachedNewsSource(new Source { Items = new[] { Item("cached") } }, cacheDirectory: root);
            await cache.RefreshAsync(Query);
            var restart = new CachedNewsSource(new Source(), cacheDirectory: root);
            Assert.NotNull(await restart.ReadCachedAsync(Query with { Language = "  " }));
            foreach (var query in new[] { Query with { AppId = new AppId(440) }, Query with { Count = 40 },
                Query with { Language = "schinese" }, Query with { Feeds = "steam_community_announcements" },
                Query with { EndDateUnixSeconds = 123 } })
                Assert.Null(await restart.ReadCachedAsync(query));
            Assert.Matches("^[A-F0-9]{64}\\.json$", Path.GetFileName(Assert.Single(Directory.GetFiles(root))));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [WpfFact]
    public async Task Canceled_Late_Response_Cannot_Replace_Existing_Disk_Cache()
    {
        var root = Root();
        try
        {
            await new CachedNewsSource(new Source { Items = new[] { Item("old") } }, cacheDirectory: root).RefreshAsync(Query);
            var source = new Source { Pending = new(TaskCreationOptions.RunContinuationsAsynchronously) };
            var cache = new CachedNewsSource(source, cacheDirectory: root);
            using var ct = new CancellationTokenSource();
            var refresh = cache.RefreshAsync(Query, ct.Token);
            await source.Started.Task;
            ct.Cancel();
            source.Pending.SetResult(Result<IReadOnlyList<NewsItem>, NewsError>.Ok(new[] { Item("late") }));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => refresh);
            var restart = new CachedNewsSource(new Source(), cacheDirectory: root);
            Assert.Equal("old", Assert.Single((await restart.ReadCachedAsync(Query))!.Items).Title);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [WpfFact]
    public async Task Leaving_After_Cache_First_Rejects_Late_Result_And_Reentry_Still_Refreshes()
    {
        var root = Root();
        try
        {
            await new CachedNewsSource(new Source { Items = new[] { Item("old") } }, cacheDirectory: root).RefreshAsync(Query);
            var source = new Source { Pending = new(TaskCreationOptions.RunContinuationsAsynchronously) };
            var cache = new CachedNewsSource(source, cacheDirectory: root);
            var vm = new NewsSectionPageViewModel(Game, cache);
            var loading = vm.LoadAsync();
            await source.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal("old", Assert.Single(vm.Items).Title);
            vm.CancelInFlight();
            source.Pending.SetResult(Result<IReadOnlyList<NewsItem>, NewsError>.Ok(new[] { Item("late") }));
            await loading;
            Assert.Equal("old", Assert.Single(vm.Items).Title);
            source.Pending = null;
            source.Items = new[] { Item("reentered") };
            await vm.EnsureLoadedAsync();
            Assert.Equal("reentered", Assert.Single(vm.Items).Title);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [WpfFact]
    public async Task Cache_Write_Failure_Preserves_Network_Result_And_Memory_With_Nonblocking_Hint()
    {
        var root = Root();
        try
        {
            Directory.CreateDirectory(root);
            var blocked = Path.Combine(root, "file");
            await File.WriteAllTextAsync(blocked, "blocks directory creation");
            var cache = new CachedNewsSource(new Source { Items = new[] { Item("live") } }, cacheDirectory: blocked);
            var vm = new NewsSectionPageViewModel(Game, cache);
            await vm.LoadAsync();
            Assert.False(vm.HasError);
            Assert.Equal("live", Assert.Single(vm.Items).Title);
            Assert.Contains("缓存保存失败", vm.UpdateHint!);
            Assert.Equal("live", Assert.Single((await cache.ReadCachedAsync(Query))!.Items).Title);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    private sealed class Source : INewsSource
    {
        public IReadOnlyList<NewsItem> Items = Array.Empty<NewsItem>();
        public TaskCompletionSource<Result<IReadOnlyList<NewsItem>, NewsError>>? Pending;
        public TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<Result<IReadOnlyList<NewsItem>, NewsError>> FetchAsync(NewsQuery query, CancellationToken ct = default)
        {
            Started.TrySetResult();
            return Pending?.Task ?? Task.FromResult(Result<IReadOnlyList<NewsItem>, NewsError>.Ok(Items));
        }
    }
}
