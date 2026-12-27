using System.Windows.Controls;
using System.Windows.Input;
using Swdm2.App.Ui.Controls;
using Swdm2.App.Ui.Pages;
using Swdm2.Core.Domain;

namespace Swdm2.App.Navigation;

/// <summary>
/// Commits accepted routes synchronously. Visual completion never mutates history or starts
/// a queued route. Game/global history retains the source page's region and identity.
/// </summary>
public sealed class PageNavigationService
{
    private readonly Stack<RouteSnapshot> _globalStack = new();
    private readonly Stack<RouteSnapshot> _gameStack = new();
    private ContentControl? _host;
    private PageBase? _current;
    private enum NavRegion { Global, Game }
    private NavRegion _region;
    private readonly record struct RouteKey(Type PageType, int? GameId);
    private readonly record struct RouteSnapshot(PageBase Page, RouteKey? Route);
    private RouteKey? _route;
    public PageBase? Current => _current;
    public int BackStackDepth => _globalStack.Count + _gameStack.Count;
    public int GlobalStackDepth => _globalStack.Count;
    public int GameStackDepth => _gameStack.Count;

    public void Attach(ContentControl host) => _host = host ?? throw new ArgumentNullException(nameof(host));

    public void Navigate<T>(Func<T>? factory = null, bool keepInStack = true) where T : PageBase, new()
        => NavigateCore(factory, keepInStack, null, false);
    public void Navigate<T>(AppId gameId, Func<T>? factory = null, bool keepInStack = true) where T : PageBase, new()
    {
        ArgumentNullException.ThrowIfNull(gameId);
        NavigateCore(factory, keepInStack, gameId, false);
    }
    public void NavigateImmediate<T>(Func<T>? factory = null, bool keepInStack = true) where T : PageBase, new()
        => NavigateCore(factory, keepInStack, null, true);
    public void NavigateImmediate<T>(AppId gameId, Func<T>? factory = null, bool keepInStack = true) where T : PageBase, new()
    {
        ArgumentNullException.ThrowIfNull(gameId);
        NavigateCore(factory, keepInStack, gameId, true);
    }

    private void NavigateCore<T>(Func<T>? factory, bool keepInStack, AppId? gameId, bool immediate) where T : PageBase, new()
    {
        RequireHost();
        var route = new RouteKey(typeof(T), gameId?.Value);
        if (_route == route)
        {
            // A command feedback route must also remove any outstanding old visual overlay.
            if (immediate && _host is TransitionPresenter presenter) presenter.Settle();
            return;
        }
        // Construction can fail without corrupting the accepted route or history.
        var next = factory is null ? new T() : factory();
        var deeper = gameId is not null || typeof(T).Name.Contains("Detail", StringComparison.Ordinal)
            || typeof(T).Name == "GameSelectPage";
        var kind = immediate ? PageTransitionKind.Immediate : deeper
            ? PageTransitionKind.Forward : PageTransitionKind.Peer;
        var direction = NavigationPosition(next) >= NavigationPosition(_current) ? 1 : -1;
        PushSource(keepInStack);
        _region = gameId is null ? NavRegion.Global : NavRegion.Game;
        _route = route;
        Commit(next, kind, direction);
    }

    public bool GoBack()
    {
        var stack = _gameStack.Count > 0 ? _gameStack : _globalStack;
        if (stack.Count == 0) return false;
        RequireHost();
        var entry = stack.Peek();
        var next = entry.Page;
        stack.Pop();
        _region = ReferenceEquals(stack, _gameStack) ? NavRegion.Game : NavRegion.Global;
        // Route metadata coalesces repeated destinations; it never supplies business game state.
        _route = entry.Route;
        Commit(next, PageTransitionKind.Back);
        return true;
    }

    public void SwitchGame(AppId gameId)
    {
        ArgumentNullException.ThrowIfNull(gameId);
        _gameStack.Clear();
        _route = null;
        CommandManager.InvalidateRequerySuggested();
    }

    /// <summary>Caller-owned sphere/detail choreography: mount immediately without competing clocks.</summary>
    public void SwapDirect(PageBase page, bool keepInStack = true) => SwapCore(page, null, keepInStack);
    public void SwapDirect(PageBase page, AppId gameId, bool keepInStack = true)
    {
        ArgumentNullException.ThrowIfNull(gameId);
        SwapCore(page, gameId, keepInStack);
    }
    private void SwapCore(PageBase page, AppId? gameId, bool keepInStack)
    {
        ArgumentNullException.ThrowIfNull(page);
        RequireHost();
        if (ReferenceEquals(page, _current)) return;
        PushSource(keepInStack);
        _region = gameId is null ? NavRegion.Global : NavRegion.Game;
        _route = new RouteKey(page.GetType(), gameId?.Value);
        Commit(page, PageTransitionKind.Immediate);
    }

    public void Initialize<T>(Func<T>? factory = null) where T : PageBase, new()
    {
        RequireHost();
        var page = factory is null ? new T() : factory();
        _region = NavRegion.Global;
        _route = new RouteKey(page.GetType(), null);
        // Home owns its two scene groups (sphere/card); don't double-transform them.
        Commit(page, page is SphereHomePage ? PageTransitionKind.Immediate : PageTransitionKind.Initial);
    }

    private void PushSource(bool keep)
    {
        if (!keep || _current is null) return;
        var snapshot = _current;
        (_region == NavRegion.Game ? _gameStack : _globalStack).Push(new RouteSnapshot(snapshot, _route));
    }

    private void Commit(PageBase next, PageTransitionKind kind, int direction = 1)
    {
        var host = RequireHost();
        var transferFocus = _current?.IsKeyboardFocusWithin == true;
        if (!ReferenceEquals(_current, next))
        {
            if (transferFocus) Keyboard.ClearFocus();
            _current?.SetNavigationActive(false); // Stop scene clocks immediately, before visual exit.
            _current?.RunExit(); // Cancel page requests now; shell-owned downloads continue.
        }
        _current = next;
        next.RestoreContentState();
        next.RunEnter();
        if (host is TransitionPresenter presenter) presenter.Present(next, kind, direction);
        else host.Content = next; // Plain containers keep the same synchronous route contract.
        next.SetNavigationActive(true);
        if (transferFocus)
            next.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
            {
                if (ReferenceEquals(_current, next)) next.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
            }));
        CommandManager.InvalidateRequerySuggested();
    }

    private ContentControl RequireHost() => _host ?? throw new InvalidOperationException("PageNavigationService 未 Attach 页面容器");
    private static int NavigationPosition(PageBase? page) => page?.GetType().Name switch
    {
        "DownloadsPage" => 1,
        "LibraryPage" => 2,
        "SettingsPage" => 3,
        _ => 0,
    };
}
