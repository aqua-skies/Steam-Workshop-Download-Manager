using Swdm2.Core.Domain;

namespace Swdm2.Core.Tests.Domain;

public sealed class CollectionSnapshotIsolationTests
{
    [Theory]
    [InlineData("constructor")]
    [InlineData("initializer")]
    [InlineData("with")]
    public void CollectionDetails_Protects_All_Creation_Paths(string mode)
    {
        var source = new List<PublishedFileId> { new(1) };
        var original = new CollectionDetails(new(100), "collection", new[] { new PublishedFileId(99) });
        var snapshot = mode switch
        {
            "constructor" => new CollectionDetails(new(100), "collection", source),
            "initializer" => new CollectionDetails(new(100), "collection") { ChildIds = source },
            _ => original with { ChildIds = source }
        };
        AssertFrozen(snapshot, snapshot.ChildIds, source, new PublishedFileId(2));
        Assert.Equal(new PublishedFileId(99), Assert.Single(original.ChildIds));
    }

    [Theory]
    [InlineData("constructor")]
    [InlineData("initializer")]
    [InlineData("with")]
    public void WorkshopItem_Protects_All_Creation_Paths(string mode)
    {
        var source = new List<PublishedFileId> { new(1) };
        var original = new WorkshopItem(new(100), new(440), "item", new[] { new PublishedFileId(99) });
        var snapshot = mode switch
        {
            "constructor" => new WorkshopItem(new(100), new(440), "item", source),
            "initializer" => new WorkshopItem(new(100), new(440), "item") { Dependencies = source },
            _ => original with { Dependencies = source }
        };
        AssertFrozen(snapshot, snapshot.Dependencies, source, new PublishedFileId(2));
        Assert.Equal(new PublishedFileId(99), Assert.Single(original.Dependencies));
    }

    [Theory]
    [InlineData("constructor")]
    [InlineData("initializer")]
    [InlineData("with")]
    public void GameInfo_Protects_All_Creation_Paths(string mode)
    {
        var source = new List<string> { "first" };
        var original = new GameInfo(new(440), "game", new[] { "original" });
        var snapshot = mode switch
        {
            "constructor" => new GameInfo(new(440), "game", source),
            "initializer" => new GameInfo(new(440), "game") { Aliases = source },
            _ => original with { Aliases = source }
        };
        AssertFrozen(snapshot, snapshot.Aliases, source, "changed");
        Assert.Equal("original", Assert.Single(original.Aliases));
    }

    [Theory]
    [InlineData("constructor")]
    [InlineData("initializer")]
    [InlineData("with")]
    public void NewsItem_Protects_All_Creation_Paths(string mode)
    {
        var source = new List<string> { "first" };
        var original = new NewsItem(new("news"), new(440), "article", new[] { "original" });
        var snapshot = mode switch
        {
            "constructor" => new NewsItem(new("news"), new(440), "article", source),
            "initializer" => new NewsItem(new("news"), new(440), "article") { Tags = source },
            _ => original with { Tags = source }
        };
        AssertFrozen(snapshot, snapshot.Tags, source, "changed");
        Assert.Equal("original", Assert.Single(original.Tags));
    }

    [Fact]
    public void Constructor_Array_Inputs_Cannot_Mutate_Any_Snapshot()
    {
        var ids = new[] { new PublishedFileId(1) };
        var strings = new[] { "first" };
        var collection = new CollectionDetails(new(100), "collection", ids);
        var item = new WorkshopItem(new(100), new(440), "item", ids);
        var game = new GameInfo(new(440), "game", strings);
        var news = new NewsItem(new("news"), new(440), "article", strings);
        ids[0] = new PublishedFileId(2);
        strings[0] = "changed";
        Assert.Equal(new PublishedFileId(1), Assert.Single(collection.ChildIds));
        Assert.Equal(new PublishedFileId(1), Assert.Single(item.Dependencies));
        Assert.Equal("first", Assert.Single(game.Aliases));
        Assert.Equal("first", Assert.Single(news.Tags));
    }

    private static void AssertFrozen<TSnapshot, T>(TSnapshot snapshot, IReadOnlyList<T> view,
        List<T> source, T replacement) where TSnapshot : notnull
    {
        var expected = view.ToArray();
        var hash = snapshot.GetHashCode();
        source[0] = replacement;
        source.Add(replacement);
        Assert.Equal(expected, view);
        Assert.NotSame(source, view);
        Assert.Throws<NotSupportedException>(() => ((IList<T>)view)[0] = replacement);
        Assert.Equal(hash, snapshot.GetHashCode());
    }
}
