using System.Collections.Concurrent;
using System.IO;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.News;

namespace Swdm2.App.News;

public interface IRefreshableNewsSource : INewsSource
{
    Task<Result<IReadOnlyList<NewsItem>, NewsError>> RefreshAsync(NewsQuery query, CancellationToken ct = default);
}

/// <summary>One client, bounded freshness, explicit refresh, per-query serialization.</summary>
public sealed class CachedNewsSource : IRefreshableNewsSource, IOfflineNewsSource
{
    private readonly INewsSource _inner;
    private readonly TimeSpan _ttl;
    private readonly NewsDiskCache? _disk;
    public string? CacheError { get; private set; }
    private readonly ConcurrentDictionary<string, Snapshot> _snapshots = new();
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();
    public CachedNewsSource(INewsSource inner, TimeSpan? ttl = null, string? cacheDirectory = null)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _ttl = ttl ?? TimeSpan.FromMinutes(10);
        _disk = cacheDirectory is null ? null : new NewsDiskCache(cacheDirectory);
    }
    public async Task<CachedNewsSnapshot?> ReadCachedAsync(NewsQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ct.ThrowIfCancellationRequested();
        var key = NewsDiskCache.Key(query);
        if (_snapshots.TryGetValue(key, out var memory)) return Export(memory);
        if (_disk is null) return null;
        try
        {
            var file = await _disk.ReadAsync(query, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if (file is null) return null;
            var snapshot = new Snapshot(file.Items.Select(i => i.ToItem()).ToArray(), file.FetchedAt);
            // A concurrent refresh is always newer than a disk snapshot being read.
            var current = _snapshots.GetOrAdd(key, snapshot);
            CacheError = null;
            return Export(current);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
            or System.Text.Json.JsonException or ArgumentException)
        {
            CacheError = "新闻离线缓存读取失败，正在尝试网络恢复。";
            return null;
        }
    }
    private CachedNewsSnapshot Export(Snapshot snapshot) => new(snapshot.Items.ToArray(), snapshot.FetchedAt,
        snapshot.FetchedAt + _ttl <= DateTimeOffset.UtcNow);
    public Task<Result<IReadOnlyList<NewsItem>, NewsError>> FetchAsync(NewsQuery query, CancellationToken ct = default)
        => FetchCoreAsync(query, false, ct);
    public Task<Result<IReadOnlyList<NewsItem>, NewsError>> RefreshAsync(NewsQuery query, CancellationToken ct = default)
        => FetchCoreAsync(query, true, ct);
    private async Task<Result<IReadOnlyList<NewsItem>, NewsError>> FetchCoreAsync(NewsQuery query, bool force, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var key = NewsDiskCache.Key(query);
        var gate = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            ct.ThrowIfCancellationRequested();
            if (!force && _snapshots.TryGetValue(key, out var cached) && cached.FetchedAt + _ttl > DateTimeOffset.UtcNow)
                return Result<IReadOnlyList<NewsItem>, NewsError>.Ok(cached.Items.ToArray());
            var result = await _inner.FetchAsync(query, ct).ConfigureAwait(false);
            // A source may ignore cancellation; it must never populate the shared cache afterward.
            ct.ThrowIfCancellationRequested();
            if (result.IsOk && result.Value is { } items)
            {
                if (items.Any(item => item.AppId != query.AppId))
                    return Result<IReadOnlyList<NewsItem>, NewsError>.Fail(NewsError.Deserialization);
                var copy = items.ToArray();
                var fetchedAt = DateTimeOffset.UtcNow;
                if (_disk is not null)
                {
                    try { await _disk.WriteAsync(query, copy, fetchedAt, ct).ConfigureAwait(false); CacheError = null; }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    { CacheError = "新闻已更新，但离线缓存保存失败。"; }
                }
                ct.ThrowIfCancellationRequested();
                _snapshots[key] = new Snapshot(copy, fetchedAt);
                return Result<IReadOnlyList<NewsItem>, NewsError>.Ok(copy.ToArray());
            }
            return result;
        }
        finally { gate.Release(); }
    }
    private sealed record Snapshot(IReadOnlyList<NewsItem> Items, DateTimeOffset FetchedAt);
}
