using System.IO;
using System.Text.Json.Nodes;
using Swdm2.App.Configuration;
using Swdm2.App.News;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Core.Paths;
using Swdm2.Core.Results;
using Swdm2.Steam.News;
using Xunit;

namespace Swdm2.UiTests.Tests.News;

public sealed class NewsRelatedModTests
{
    private static readonly AppId Game = new(4000);
    private static NewsItem Article => new(new NewsId("linked-news"), Game, "News")
    { Body = "Body", RelatedModIds = new[] { new PublishedFileId(42) } };
    private static WorkshopItem Mod => new(new PublishedFileId(42), Game, "Real item") { IsCollection = false };

    [WpfFact]
    public async Task Reading_Refreshing_And_Opening_Article_Do_Not_Request_Metadata_Or_Enqueue()
    {
        var calls = 0;
        var enqueued = 0;
        var vm = Create((_, _) => { calls++; return Task.FromResult(Ok(Mod)); }, _ => { enqueued++; return Task.CompletedTask; });
        await vm.LoadAsync();
        vm.OpenDetailCommand.Execute(Assert.Single(vm.Items));
        await vm.LoadAsync(forceRefresh: true);
        Assert.Equal(0, calls);
        Assert.Equal(0, enqueued);
        Assert.True(vm.DownloadRelatedModCommand.CanExecute(Assert.Single(vm.SelectedArticle!.RelatedMods)));
        await vm.DownloadRelatedModAsync(new NewsRelatedModViewModel(new PublishedFileId(42)));
        Assert.Equal(0, calls);
    }

    [WpfFact]
    public async Task Explicit_Click_Uses_Verified_Snapshot_Enqueues_Once_Then_Navigates()
    {
        WorkshopItem? captured = null;
        var order = new List<string>();
        var vm = Create((id, _) => { Assert.Equal(Mod.Id, id); order.Add("load"); return Task.FromResult(Ok(Mod)); },
            item => { captured = item; order.Add("enqueue"); return Task.CompletedTask; }, () => order.Add("navigate"));
        var row = await Open(vm);
        await vm.DownloadRelatedModAsync(row);
        await vm.DownloadRelatedModAsync(row);
        Assert.Equal(Mod, captured);
        Assert.Equal(new[] { "load", "enqueue", "navigate" }, order);
        Assert.True(row.IsEnqueued);
        Assert.False(row.IsBusy);
        Assert.False(vm.DownloadRelatedModCommand.CanExecute(row));
    }

    [WpfFact]
    public async Task Mismatched_Id_Game_Collections_And_Unknown_Type_Are_Visible_And_Never_Enqueued()
    {
        foreach (var invalid in new[] { Mod with { Id = new PublishedFileId(99) }, Mod with { AppId = new AppId(550) },
                     Mod with { IsCollection = true }, Mod with { IsCollection = null } })
        {
            var enqueued = 0;
            var vm = Create((_, _) => Task.FromResult(Ok(invalid)), _ => { enqueued++; return Task.CompletedTask; });
            var row = await Open(vm);
            await vm.DownloadRelatedModAsync(row);
            Assert.Equal(0, enqueued);
            Assert.False(row.IsEnqueued);
            Assert.False(row.IsBusy);
            Assert.True(vm.DownloadRelatedModCommand.CanExecute(row));
            Assert.True(row.Status.Contains("不匹配") || row.Status.Contains("合集") || row.Status.Contains("类型"));
        }
    }

    [WpfFact]
    public async Task Busy_Clicks_Do_Not_Duplicate_And_Metadata_Failure_Can_Retry()
    {
        var pending = new TaskCompletionSource<Result<WorkshopItem, SteamError>>();
        var calls = 0;
        var vm = Create((_, _) => { calls++; return calls == 1 ? pending.Task : Task.FromResult(Ok(Mod)); });
        var row = await Open(vm);
        var first = vm.DownloadRelatedModAsync(row);
        Assert.True(row.IsBusy);
        Assert.False(vm.DownloadRelatedModCommand.CanExecute(row));
        await vm.DownloadRelatedModAsync(row);
        Assert.Equal(1, calls);
        pending.SetResult(Result<WorkshopItem, SteamError>.Fail(SteamError.Network));
        await first;
        Assert.Contains("重试", row.Status);
        Assert.True(vm.DownloadRelatedModCommand.CanExecute(row));
        await vm.DownloadRelatedModAsync(row);
        Assert.True(row.IsEnqueued);
        Assert.Equal(2, calls);
    }

    [WpfFact]
    public async Task Queue_Failure_Is_Visible_And_Retryable_Without_Navigation()
    {
        var attempts = 0;
        var navigations = 0;
        var vm = Create((_, _) => Task.FromResult(Ok(Mod)), _ => ++attempts == 1
            ? Task.FromException(new IOException("queue")) : Task.CompletedTask, () => navigations++);
        var row = await Open(vm);
        await vm.DownloadRelatedModAsync(row);
        Assert.False(row.IsEnqueued);
        Assert.Contains("重试", row.Status);
        Assert.Equal(0, navigations);
        await vm.DownloadRelatedModAsync(row);
        Assert.True(row.IsEnqueued);
        Assert.Equal(1, navigations);
    }

    [WpfFact]
    public async Task Back_Leave_Article_Switch_And_Refresh_Invalidate_Late_Metadata()
    {
        foreach (var leave in new Action<NewsSectionPageViewModel>[] { vm => vm.BackToListCommand.Execute(null),
                     vm => vm.CancelInFlight(), vm => vm.OpenDetailCommand.Execute(new NewsCardViewModel(Article)),
                     vm => vm.LoadAsync(forceRefresh: true).GetAwaiter().GetResult() })
        {
            var pending = new TaskCompletionSource<Result<WorkshopItem, SteamError>>();
            var token = default(CancellationToken);
            var enqueued = 0;
            var vm = Create((_, ct) => { token = ct; return pending.Task; }, _ => { enqueued++; return Task.CompletedTask; });
            var row = await Open(vm);
            var task = vm.DownloadRelatedModAsync(row);
            leave(vm);
            Assert.True(token.IsCancellationRequested);
            pending.SetResult(Ok(Mod)); // Source deliberately ignores cancellation.
            await task;
            Assert.Equal(0, enqueued);
            Assert.False(row.IsBusy);
            Assert.False(row.IsEnqueued);
        }
    }

    [WpfFact]
    public async Task Leaving_After_Queue_Commit_Does_Not_Navigate_Or_Allow_Duplicate_Enqueue()
    {
        var pending = new TaskCompletionSource();
        var navigations = 0;
        var queued = 0;
        var vm = Create((_, _) => Task.FromResult(Ok(Mod)), _ => { queued++; return pending.Task; }, () => navigations++);
        var row = await Open(vm);
        var task = vm.DownloadRelatedModAsync(row);
        vm.CancelInFlight();
        Assert.True(row.IsBusy);
        Assert.False(vm.DownloadRelatedModCommand.CanExecute(row));
        await vm.DownloadRelatedModAsync(row);
        pending.SetResult();
        await task;
        Assert.Equal(1, queued);
        Assert.True(row.IsEnqueued);
        Assert.False(row.IsBusy);
        Assert.Equal(0, navigations);
        Assert.Contains("已加入", row.Status);
    }

    [WpfFact]
    public async Task Related_Ids_Are_Immutable_Structural_And_Roundtrip_Disk_Favorites_Legacy()
    {
        var ids = new List<PublishedFileId> { new(42), new(42) };
        var item = Article with { RelatedModIds = ids };
        ids.Clear();
        Assert.Single(item.RelatedModIds);
        Assert.Throws<NotSupportedException>(() => ((IList<PublishedFileId>)item.RelatedModIds)[0] = new(1));
        Assert.Equal(Article, item);
        Assert.Equal(Article.GetHashCode(), item.GetHashCode());
        Assert.NotEqual(Article, item with { RelatedModIds = Array.Empty<PublishedFileId>() });
        var root = Path.Combine(Path.GetTempPath(), "swdm-related-" + Guid.NewGuid().ToString("N"));
        try
        {
            var cache = new NewsDiskCache(Path.Combine(root, "cache"));
            var query = new NewsQuery { AppId = Game };
            await cache.WriteAsync(query, new[] { item }, DateTimeOffset.UtcNow, default);
            Assert.Equal(item, Assert.Single((await cache.ReadAsync(query, default))!.Items).ToItem());
            var json = JsonNode.Parse(await File.ReadAllTextAsync(cache.PathFor(query)))!;
            json["Items"]![0]!.AsObject().Remove("RelatedModIds");
            await File.WriteAllTextAsync(cache.PathFor(query), json.ToJsonString());
            Assert.Empty(Assert.Single((await cache.ReadAsync(query, default))!.Items).ToItem().RelatedModIds);
            var paths = new PathService(PathMode.Portable, root);
            Assert.True(new NewsFavoritesService(new ConfigStore(paths)).Toggle(item, "Game"));
            Assert.Equal(item, Assert.Single(new NewsFavoritesService(new ConfigStore(paths)).Items).Item);
            var legacy = JsonNode.Parse(await File.ReadAllTextAsync(paths.ConfigFile))!;
            RemoveRelatedIds(legacy);
            await File.WriteAllTextAsync(paths.ConfigFile, legacy.ToJsonString());
            Assert.Empty(Assert.Single(new NewsFavoritesService(new ConfigStore(paths)).Items).Item.RelatedModIds);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    private static void RemoveRelatedIds(JsonNode node)
    {
        if (node is JsonObject obj)
        {
            obj.Remove("RelatedModIds");
            foreach (var child in obj.ToArray()) if (child.Value is not null) RemoveRelatedIds(child.Value);
        }
        else if (node is JsonArray array)
            foreach (var child in array) if (child is not null) RemoveRelatedIds(child);
    }

    private static Result<WorkshopItem, SteamError> Ok(WorkshopItem item) => Result<WorkshopItem, SteamError>.Ok(item);
    private static NewsSectionPageViewModel Create(
        Func<PublishedFileId, CancellationToken, Task<Result<WorkshopItem, SteamError>>> load,
        Func<WorkshopItem, Task>? enqueue = null, Action? navigate = null)
        => new(Game, new Source(), loadRelatedMod: load, enqueueRelatedMod: enqueue ?? (_ => Task.CompletedTask),
            onRelatedModEnqueued: navigate);

    private static async Task<NewsRelatedModViewModel> Open(NewsSectionPageViewModel vm)
    {
        await vm.LoadAsync();
        vm.OpenDetailCommand.Execute(Assert.Single(vm.Items));
        return Assert.Single(vm.SelectedArticle!.RelatedMods);
    }

    private sealed class Source : INewsSource
    {
        public Task<Result<IReadOnlyList<NewsItem>, NewsError>> FetchAsync(NewsQuery query, CancellationToken ct = default)
            => Task.FromResult(Result<IReadOnlyList<NewsItem>, NewsError>.Ok(new[] { Article }));
    }
}
