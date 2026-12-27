using System.Windows;
using System.Diagnostics;
using System.Windows.Input;
using Swdm2.App.News;
using Swdm2.Core.Domain;

namespace Swdm2.App.ViewModels;

public sealed record NewsGameFilter(AppId? Id, string Name);
public sealed class LibraryNewsFavoritesViewModel : ViewModelBase
{
    private readonly NewsFavoritesService _favorites;
    private NewsGameFilter? _selectedGame;
    public IReadOnlyList<NewsGameFilter> Games { get; private set; } = Array.Empty<NewsGameFilter>();
    public IReadOnlyList<NewsCardViewModel> Items { get; private set; } = Array.Empty<NewsCardViewModel>();
    public string? ErrorMessage { get; private set; }
    public NewsGameFilter? SelectedGame
    {
        get => _selectedGame;
        set { if (SetProperty(ref _selectedGame, value)) RefreshItems(); }
    }
    public ICommand RemoveCommand { get; }
    public ICommand ReadCommand { get; }
    public ICommand OpenOriginalCommand { get; }
    public LibraryNewsFavoritesViewModel(NewsFavoritesService favorites, Action<Uri>? openOriginal = null)
    {
        _favorites = favorites;
        var open = openOriginal ?? (uri => Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }));
        OpenOriginalCommand = new RelayCommand(p =>
        {
            if (p is not NewsCardViewModel { OriginalUri: { } uri } card) return;
            try
            {
                open(uri);
                _favorites.MarkRead(card.Item);
                RefreshItems();
            }
            catch (Exception)
            {
                ErrorMessage = "无法打开原文，请检查默认浏览器设置后重试。";
                RaisePropertyChanged(nameof(ErrorMessage));
            }
        }, p => p is NewsCardViewModel { OriginalUri: not null });
        WeakEventManager<NewsFavoritesService, EventArgs>.AddHandler(favorites, nameof(NewsFavoritesService.Changed), OnChanged);
        RemoveCommand = new RelayCommand(p => { if (p is NewsCardViewModel c) { _favorites.Toggle(c.Item, c.GameName); RefreshItems(); } });
        ReadCommand = new RelayCommand(p => { if (p is NewsCardViewModel c) { _favorites.MarkRead(c.Item); RefreshItems(); } });
        Refresh();
    }
    private void OnChanged(object? sender, EventArgs e) => Refresh();
    private void Refresh()
    {
        var id = SelectedGame?.Id;
        Games = new[] { new NewsGameFilter(null, "全部游戏") }.Concat(_favorites.Items
            .GroupBy(f => f.Item.AppId).Select(g => new NewsGameFilter(g.Key, g.First().GameName))).ToArray();
        RaisePropertyChanged(nameof(Games));
        _selectedGame = Games.FirstOrDefault(g => g.Id == id) ?? Games[0];
        RaisePropertyChanged(nameof(SelectedGame));
        RefreshItems();
    }
    private void RefreshItems()
    {
        Items = _favorites.ForGame(SelectedGame?.Id).OrderByDescending(f => f.Item.PublishedUtc)
            .Select(f => new NewsCardViewModel(f.Item, f.GameName) { IsFavorite = true, IsRead = _favorites.IsRead(f.Item.AppId, f.Item.Id) }).ToArray();
        ErrorMessage = _favorites.ErrorMessage;
        RaisePropertyChanged(nameof(Items));
        RaisePropertyChanged(nameof(ErrorMessage));
    }
}
