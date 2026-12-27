using System.Text.Json;
using Swdm2.Core.Domain;

namespace Swdm2.Steam.Workshop;

/// <summary>Memory and atomic disk cache of remote observations, never installed baselines.
/// Version 2 invalidates observations made before the independent CM metadata source was wired.</summary>
public sealed class WorkshopUpdateMetadataCache(string directory, TimeSpan? ttl = null, Func<DateTimeOffset>? clock = null)
{
    // Six-hour plan starting point; pending real-service calibration.
    private readonly TimeSpan _ttl = ttl ?? TimeSpan.FromHours(6);
    private readonly Func<DateTimeOffset> _clock = clock ?? (() => DateTimeOffset.UtcNow);
    private readonly Dictionary<ulong, CacheRow> _memory = new();
    private readonly object _gate = new();
    public WorkshopItem? Read(PublishedFileId id, AppId? gameId)
    {
        lock (_gate)
        {
            if (!_memory.TryGetValue(id.Value, out var row))
            {
                try
                {
                    var path = Path.Combine(directory, id.Value + ".json");
                    if (!File.Exists(path)) return null;
                    row = JsonSerializer.Deserialize<CacheRow>(File.ReadAllText(path));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
            }
            if (row is null || row.Version != 2 || row.ItemId != id.Value || row.AppId <= 0 || row.ObservedAt > _clock()
                || _clock() - row.ObservedAt >= _ttl || gameId is not null && row.AppId != gameId.Value) return null;
            _memory[id.Value] = row;
            return row.ToItem();
        }
    }

    public void Write(WorkshopItem item, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var row = CacheRow.From(item, _clock());
        lock (_gate)
        {
            Directory.CreateDirectory(directory);
            var target = Path.Combine(directory, item.Id.Value + ".json");
            var temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonSerializer.Serialize(row));
                ct.ThrowIfCancellationRequested();
                File.Move(temporary, target, overwrite: true);
                _memory[item.Id.Value] = row;
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }

    private sealed record CacheRow(int Version, ulong ItemId, int AppId, string Title, DateTime? Updated,
        ulong? Size, ulong? Handle, bool? IsCollection, DateTimeOffset ObservedAt)
    {
        internal static CacheRow From(WorkshopItem item, DateTimeOffset now) => new(2, item.Id.Value, item.AppId.Value,
            item.Title, item.LastUpdatedUtc, item.FileSize, item.ContentHandle, item.IsCollection, now);
        internal WorkshopItem ToItem() => new(new PublishedFileId(ItemId), new AppId(AppId), Title)
            { LastUpdatedUtc = Updated, FileSize = Size, ContentHandle = Handle, IsCollection = IsCollection };
    }
}
