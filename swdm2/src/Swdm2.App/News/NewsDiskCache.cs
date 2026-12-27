using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Swdm2.Core.Domain;
using Swdm2.Steam.News;

namespace Swdm2.App.News;

public sealed record CachedNewsSnapshot(IReadOnlyList<NewsItem> Items, DateTimeOffset FetchedAt, bool IsStale);

public interface IOfflineNewsSource
{
    Task<CachedNewsSnapshot?> ReadCachedAsync(NewsQuery query, CancellationToken ct = default);
    string? CacheError { get; }
}

/// <summary>Versioned primitive DTOs avoid coupling the persisted format to domain constructors.</summary>
internal sealed class NewsDiskCache(string directory)
{
    internal static string Key(NewsQuery query) => query.CacheKey;

    internal string PathFor(NewsQuery query) => Path.Combine(directory,
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Key(query)))) + ".json");

    internal async Task<CacheFile?> ReadAsync(NewsQuery query, CancellationToken ct)
    {
        var path = PathFor(query);
        if (!File.Exists(path)) return null;
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
            4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var file = await JsonSerializer.DeserializeAsync<CacheFile>(stream, cancellationToken: ct).ConfigureAwait(false);
        if (file is null || file.Version != 1 || file.AppId != query.AppId.Value || file.Query != Key(query)
            || file.FetchedAt == default || file.FetchedAt > DateTimeOffset.UtcNow.AddMinutes(5)
            || file.Items is null || file.Items.Any(i => i is null || i.AppId != query.AppId.Value
                || string.IsNullOrWhiteSpace(i.Id) || i.Title is null || i.Tags is null || !Enum.IsDefined(i.Source)))
            throw new InvalidDataException("Invalid news cache version, query or game identity.");
        return file;
    }

    internal async Task WriteAsync(NewsQuery query, IReadOnlyList<NewsItem> items, DateTimeOffset fetchedAt, CancellationToken ct)
    {
        Directory.CreateDirectory(directory);
        var target = PathFor(query);
        var temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                4096, FileOptions.Asynchronous))
            {
                var file = new CacheFile(1, query.AppId.Value, Key(query), fetchedAt,
                    items.Select(CacheItem.From).ToArray());
                await JsonSerializer.SerializeAsync(stream, file, cancellationToken: ct).ConfigureAwait(false);
                await stream.FlushAsync(ct).ConfigureAwait(false);
            }
            ct.ThrowIfCancellationRequested();
            File.Move(temp, target, overwrite: true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    internal sealed record CacheFile(int Version, int AppId, string Query, DateTimeOffset FetchedAt, CacheItem[] Items);
    internal sealed record CacheItem(string Id, int AppId, string Title, string? Summary, string? Url,
        string? Author, DateTime? PublishedUtc, string? FeedLabel, NewsSource Source, string[] Tags, string? Body = null,
        ulong[]? RelatedModIds = null)
    {
        internal static CacheItem From(NewsItem item) => new(item.Id.Value, item.AppId.Value, item.Title,
            item.Summary, item.Url, item.Author, item.PublishedUtc, item.FeedLabel, item.Source, item.Tags.ToArray(), item.Body,
            item.RelatedModIds.Select(id => id.Value).ToArray());
        internal NewsItem ToItem() => new(new NewsId(Id), new AppId(AppId), Title, Tags)
        { Body = Body, Summary = Summary, Url = Url, Author = Author, PublishedUtc = PublishedUtc, FeedLabel = FeedLabel, Source = Source,
            RelatedModIds = (RelatedModIds ?? Array.Empty<ulong>()).Where(id => id > 0).Select(id => new PublishedFileId(id)).ToArray() };
    }
}
