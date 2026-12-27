using System.IO;
using System.Text.Json.Nodes;
using Swdm2.App.Configuration;
using Swdm2.App.News;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Core.Paths;
using Swdm2.Steam.News;
using Xunit;

namespace Swdm2.UiTests.Tests.News;

public sealed class NewsBodyTests
{
    private static NewsItem Article => new(new NewsId("body-1"), new AppId(4000), "Article")
    { Summary = "Short", Body = "First paragraph\n\n" + new string('z', 600), Url = "https://store.steampowered.com/news/" };

    [WpfFact]
    public void Detail_Preserves_Long_Body_And_Old_Items_Use_Honest_Summary()
    {
        var card = new NewsCardViewModel(Article);
        Assert.Equal(Article.Body, card.DetailText);
        Assert.Equal("Short", card.Summary);
        Assert.Contains("节选", card.DetailNotice);
        var old = new NewsCardViewModel(Article with { Body = null });
        Assert.Equal("Short", old.DetailText);
        Assert.Contains("仅提供摘要", old.DetailNotice);
        Assert.NotEqual(Article, Article with { Body = "changed" });
    }

    [WpfFact]
    public async Task Disk_And_Favorites_Restart_Preserve_Body_Old_Cache_Is_Compatible()
    {
        var root = Path.Combine(Path.GetTempPath(), "swdm-body-" + Guid.NewGuid().ToString("N"));
        try
        {
            var query = new NewsQuery { AppId = Article.AppId };
            var disk = new NewsDiskCache(Path.Combine(root, "cache"));
            await disk.WriteAsync(query, new[] { Article }, DateTimeOffset.UtcNow, default);
            Assert.Equal(Article.Body, Assert.Single((await disk.ReadAsync(query, default))!.Items).ToItem().Body);
            var file = disk.PathFor(query);
            var old = JsonNode.Parse(await File.ReadAllTextAsync(file))!;
            old["Items"]![0]!.AsObject().Remove("Body");
            await File.WriteAllTextAsync(file, old.ToJsonString());
            Assert.Null(Assert.Single((await disk.ReadAsync(query, default))!.Items).ToItem().Body);
            var paths = new PathService(PathMode.Portable, root);
            var store = new ConfigStore(paths);
            Assert.True(new NewsFavoritesService(store).Toggle(Article, "Game"));
            Assert.Equal(Article.Body, Assert.Single(new NewsFavoritesService(store).Items).Item.Body);
            var legacy = JsonNode.Parse(await File.ReadAllTextAsync(paths.ConfigFile))!;
            RemoveBody(legacy);
            await File.WriteAllTextAsync(paths.ConfigFile, legacy.ToJsonString());
            Assert.Null(Assert.Single(new NewsFavoritesService(new ConfigStore(paths)).Items).Item.Body);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    private static void RemoveBody(JsonNode node)
    {
        if (node is JsonObject obj)
        {
            obj.Remove("Body");
            foreach (var child in obj.ToArray()) if (child.Value is not null) RemoveBody(child.Value);
        }
        else if (node is JsonArray array)
            foreach (var child in array) if (child is not null) RemoveBody(child);
    }

    [WpfFact]
    public void Library_Open_Original_Validates_Url_And_Reports_Launch_Failure()
    {
        var favorites = new NewsFavoritesService();
        favorites.Toggle(Article, "Game");
        Uri? opened = null;
        var vm = new LibraryNewsFavoritesViewModel(favorites, uri => opened = uri);
        var card = Assert.Single(vm.Items);
        Assert.True(vm.OpenOriginalCommand.CanExecute(card));
        vm.OpenOriginalCommand.Execute(card);
        Assert.Equal(card.OriginalUri, opened);
        Assert.True(favorites.IsRead(Article.AppId, Article.Id));
        Assert.False(vm.OpenOriginalCommand.CanExecute(new NewsCardViewModel(Article with { Url = "file:///secret" })));
        var failed = new LibraryNewsFavoritesViewModel(favorites, _ => throw new IOException());
        failed.OpenOriginalCommand.Execute(card);
        Assert.Contains("无法打开", failed.ErrorMessage!);
    }
}
