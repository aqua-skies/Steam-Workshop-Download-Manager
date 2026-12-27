using Swdm2.App.Configuration;
using Swdm2.Core.Domain;

namespace Swdm2.App.News;

public sealed record NewsFavorite(NewsItem Item, string GameName);
public sealed record NewsReadItem(AppId AppId, NewsId Id);
public sealed record NewsFavoritesState(IReadOnlyList<NewsFavorite> Favorites, IReadOnlyList<NewsReadItem>? ReadItems = null);

/// <summary>Shared global collection; ConfigStore remains the only configuration writer.</summary>
public sealed class NewsFavoritesService
{
    private readonly ConfigStore? _store;
    private IReadOnlyList<NewsReadItem> _readItems = Array.Empty<NewsReadItem>();
    private IReadOnlyList<NewsFavorite> _items = Array.Empty<NewsFavorite>();
    public IReadOnlyList<NewsFavorite> Items => _items;
    public string? ErrorMessage { get; private set; }
    public event EventHandler<EventArgs>? Changed;
    public NewsFavoritesService(ConfigStore? store = null)
    {
        _store = store;
        if (store is null) return;
        var saved = store.ReadSection<NewsFavoritesState>("News.Favorites");
        if (saved.IsOk)
        {
            _items = saved.Value?.Favorites?.ToArray() ?? Array.Empty<NewsFavorite>();
            _readItems = saved.Value?.ReadItems?.ToArray() ?? Array.Empty<NewsReadItem>();
        }
        else ErrorMessage = "新闻收藏读取失败，请检查配置文件。";
    }
    public bool IsRead(AppId gameId, NewsId id) => _readItems.Any(r => r.AppId == gameId && r.Id == id);
    public bool MarkRead(NewsItem item)
    {
        if (IsRead(item.AppId, item.Id)) return true;
        var next = _readItems.Append(new NewsReadItem(item.AppId, item.Id)).ToArray();
        if (_store is not null && !_store.UpdateSection("News.Favorites", new NewsFavoritesState(_items, next)).IsOk)
        {
            ErrorMessage = "新闻已读状态保存失败，请重试。";
            return false;
        }
        _readItems = next;
        ErrorMessage = null;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }
    public bool Contains(AppId gameId, NewsId id) => _items.Any(f => f.Item.AppId == gameId && f.Item.Id == id);
    public IReadOnlyList<NewsFavorite> ForGame(AppId? gameId = null)
        => _items.Where(f => gameId is null || f.Item.AppId == gameId).ToArray();
    public bool Toggle(NewsItem item, string gameName)
    {
        var next = Contains(item.AppId, item.Id)
            ? _items.Where(f => f.Item.AppId != item.AppId || f.Item.Id != item.Id).ToArray()
            : _items.Append(new NewsFavorite(item, gameName)).ToArray();
        if (_store is not null && !_store.UpdateSection("News.Favorites", new NewsFavoritesState(next, _readItems)).IsOk)
        {
            ErrorMessage = "新闻收藏保存失败，请检查配置目录后重试。";
            return false;
        }
        _items = next;
        ErrorMessage = null;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }
}
