using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Swdm2.App.Boot;
using Swdm2.App.Ui.Controls;
using Swdm2.App.Ui.Controls.HomeSphere;
using Swdm2.App.Ui.Navigation;
using Swdm2.App.Ui.Pages;
using Swdm2.App.ViewModels;
using Swdm2.App.Views;
using Swdm2.Core.Domain;

namespace Swdm2.App.Ui.Pages;

/// <summary>
/// Full-scene network console with the existing default-game, settings and GameHub entry points.
/// </summary>
public partial class SphereHomePage : PageBase
{
    private ICommand? _vmTileCommand;

    // Retained for legacy transition profile compatibility; the page no longer delays command dispatch.
    internal const int ForwardPhaseBudgetMs = 550;
    private DelegateTileCommand? _tileCommand;
    private readonly DefaultGameCardMotion _cardMotion = new();
    private Window? _window;
    private ButtonBase? _pressedButton;
    private Point _pointer;
    private bool _navigating;
    private bool _sceneEstablished;
    private readonly TranslateTransform _sphereEntry = new();
    private readonly TranslateTransform _cardEntry = new();

    private static readonly DependencyProperty EmptyActionsVisibilityProperty = DependencyProperty.Register(
        "EmptyActionsVisibility", typeof(Visibility), typeof(SphereHomePage),
        new PropertyMetadata(Visibility.Visible, (owner, args) =>
        {
            var page = (SphereHomePage)owner;
            var bound = (Visibility)args.NewValue == Visibility.Collapsed;
            page.StartGameButton.SetResourceReference(StyleProperty, bound ? "swdm-PrimaryButtonStyle" : "swdm-ButtonStyle");
            page.ChooseGameButton.SetResourceReference(StyleProperty, bound ? "swdm-ButtonStyle" : "swdm-PrimaryButtonStyle");
        }));

    private void UpdateCardHeight() =>
        LeftTabStrip.MaxHeight = Math.Max(120, ActualHeight - 56 - SphereHostControl.HintSlot.ActualHeight);

    public SphereHomePage()
    {
        InitializeComponent();
        SetBinding(EmptyActionsVisibilityProperty, new Binding(nameof(Visibility)) { Source = EmptyActions });
        SphereHostControl.HintSlot.SizeChanged += (_, _) => UpdateCardHeight();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        SizeChanged += (_, _) =>
        {
            UpdateCardHeight();
            UpdateDetailExclusion();
        };
        LeftTabStrip.SizeChanged += (_, _) =>
        {
            var margin = LeftTabStrip.Margin;
            SphereHostControl.HintSlot.Margin = new Thickness(margin.Left, margin.Top + LeftTabStrip.ActualHeight, 0, 0);
            UpdateDetailExclusion();
        };
        LeftTabStrip.MouseMove += (_, e) => _pointer = e.GetPosition(LeftTabStrip);
        LeftTabStrip.MouseLeave += (_, _) => _pressedButton = null;
        LeftTabStrip.PreviewMouseLeftButtonDown += (_, e) => _pressedButton = FindButton(e.OriginalSource as DependencyObject);
        LeftTabStrip.PreviewMouseLeftButtonUp += (_, _) => _pressedButton = null;
        LeftTabStrip.LostMouseCapture += (_, _) => _pressedButton = null;
        LeftTabStrip.PreviewKeyDown += (_, e) =>
        {
            if (!e.IsRepeat && e.Key is Key.Space or Key.Enter)
                _pressedButton = FindButton(e.OriginalSource as DependencyObject);
        };
        LeftTabStrip.PreviewKeyUp += (_, e) => { if (e.Key is Key.Space or Key.Enter) _pressedButton = null; };
        LeftTabStrip.LostKeyboardFocus += (_, _) => _pressedButton = null;
        IsVisibleChanged += (_, _) => { if (!IsVisible) ResetCardMotion(); };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _navigating = false;
        _window = Window.GetWindow(this);
        if (_window is not null) _window.StateChanged += OnWindowStateChanged;
        MotionPreferences.Changed += OnMotionPreferenceChanged;
        ResetCardMotion();
        UpdateCardHeight();
        UpdateDetailExclusion();
        SphereHostControl.StartAnimation();
        if (_tileCommand is null)
        {
            _vmTileCommand = SphereHostControl.GameTileClicked;
            _tileCommand = new DelegateTileCommand(OnGameTileClicked);
        }
        SphereHostControl.GameTileClicked = _tileCommand;
        SphereHostControl.FrameRendered -= SphereFrameRendered;
        SphereHostControl.FrameRendered += SphereFrameRendered;
    }
    public override void RunEnter()
    {
        base.RunEnter();
        if (_sceneEstablished) { SettleSceneEntry(); return; }
        _sceneEstablished = true;
        if (MotionPreferences.ReduceMotion) return;
        SphereHostControl.RenderTransform = _sphereEntry;
        LeftTabStrip.RenderTransform = _cardEntry;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        SphereHostControl.BeginAnimation(OpacityProperty, new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(260)) { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
        _sphereEntry.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(12,0,TimeSpan.FromMilliseconds(260)) { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
        var fade = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        fade.KeyFrames.Add(new DiscreteDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.Zero)));
        fade.KeyFrames.Add(new DiscreteDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(35))));
        fade.KeyFrames.Add(new EasingDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(355))) { EasingFunction = ease });
        LeftTabStrip.BeginAnimation(OpacityProperty,fade);
        var entry = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(35), FillBehavior = FillBehavior.Stop };
        entry.KeyFrames.Add(new DiscreteDoubleKeyFrame(14,KeyTime.FromTimeSpan(TimeSpan.Zero)));
        entry.KeyFrames.Add(new EasingDoubleKeyFrame(-1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(260))) { EasingFunction = ease });
        entry.KeyFrames.Add(new EasingDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(320))) { EasingFunction = ease });
        _cardEntry.BeginAnimation(TranslateTransform.YProperty,entry);
    }

    private void SettleSceneEntry()
    {
        SphereHostControl.BeginAnimation(OpacityProperty,null);
        LeftTabStrip.BeginAnimation(OpacityProperty,null);
        _sphereEntry.BeginAnimation(TranslateTransform.XProperty,null);
        _cardEntry.BeginAnimation(TranslateTransform.YProperty,null);
        SphereHostControl.SetCurrentValue(OpacityProperty,1d);
        LeftTabStrip.SetCurrentValue(OpacityProperty,1d);
        _sphereEntry.X = 0; _cardEntry.Y = 0;
    }

    private void FreezeSceneEntry()
    {
        var sphereAlpha = SphereHostControl.Opacity; var cardAlpha = LeftTabStrip.Opacity;
        var sphereX = _sphereEntry.X; var cardY = _cardEntry.Y;
        SphereHostControl.BeginAnimation(OpacityProperty,null);
        LeftTabStrip.BeginAnimation(OpacityProperty,null);
        _sphereEntry.BeginAnimation(TranslateTransform.XProperty,null);
        _cardEntry.BeginAnimation(TranslateTransform.YProperty,null);
        SphereHostControl.SetCurrentValue(OpacityProperty,sphereAlpha);
        LeftTabStrip.SetCurrentValue(OpacityProperty,cardAlpha);
        _sphereEntry.X = sphereX; _cardEntry.Y = cardY;
    }

    public override void SetNavigationActive(bool active)
    {
        base.SetNavigationActive(active);
        if (active) SphereHostControl.StartAnimation();
        else { FreezeSceneEntry(); SphereHostControl.SuspendAnimation(); }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        SettleSceneEntry();
        SphereHostControl.FrameRendered -= SphereFrameRendered;
        MotionPreferences.Changed -= OnMotionPreferenceChanged;
        if (_window is not null) _window.StateChanged -= OnWindowStateChanged;
        _window = null;
        ResetCardMotion();
    }
    private void SphereFrameRendered(object? sender, EventArgs e)
    {
        if (_navigating) return;
        if (!IsVisible || _window?.WindowState == WindowState.Minimized || MotionPreferences.ReduceMotion)
        {
            ResetCardMotion();
            return;
        }
        _cardMotion.SetInteraction(LeftTabStrip.IsMouseOver, LeftTabStrip.IsKeyboardFocusWithin,
            _pressedButton?.IsEnabled == true,
            LeftTabStrip.ActualWidth > 0 ? _pointer.X / LeftTabStrip.ActualWidth * 2 - 1 : 0,
            LeftTabStrip.ActualHeight > 0 ? _pointer.Y / LeftTabStrip.ActualHeight * 2 - 1 : 0);
        _cardMotion.Advance(SphereHostControl.FrameDelta);
        CardFloatTransform.X = _cardMotion.X;
        CardFloatTransform.Y = _cardMotion.Y;
        CardPressScale.ScaleX = CardPressScale.ScaleY = _cardMotion.Scale;
        UpdateDetailExclusion();
    }

    private static ButtonBase? FindButton(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is ButtonBase button) return button.IsEnabled ? button : null;
            source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
        }
        return null;
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (_window?.WindowState == WindowState.Minimized) ResetCardMotion();
        else UpdateDetailExclusion();
    }

    private void OnMotionPreferenceChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(() => { if (MotionPreferences.ReduceMotion) { SettleSceneEntry(); ResetCardMotion(); } }));
            return;
        }
        if (MotionPreferences.ReduceMotion) { SettleSceneEntry(); ResetCardMotion(); }
    }

    private void ResetCardMotion()
    {
        _cardMotion.Reset();
        _pressedButton = null;
        CardFloatTransform.X = CardFloatTransform.Y = 0;
        CardPressScale.ScaleX = CardPressScale.ScaleY = 1;
        UpdateDetailExclusion();
    }
    private void UpdateDetailExclusion()
    {
        if (LeftTabStrip.ActualWidth <= 0 || LeftTabStrip.ActualHeight <= 0) return;
        var bounds = LeftTabStrip.TransformToVisual(SphereHostControl)
            .TransformBounds(new Rect(0,0,LeftTabStrip.ActualWidth,LeftTabStrip.ActualHeight));
        bounds.Union(CardVisual.TransformToVisual(SphereHostControl)
            .TransformBounds(new Rect(0,0,CardVisual.ActualWidth,CardVisual.ActualHeight)));
        SphereHostControl.DetailExclusionBounds = bounds;
    }
    private void OnGameTileClicked(SphereGameTile tile)
    {
        if (!TryResolveGameHubTarget(tile, out var gameId))
        {
            if (_vmTileCommand?.CanExecute(tile.AppId) == true) _vmTileCommand.Execute(tile.AppId);
            return;
        }
        _navigating = true;
        // Navigation owns the shared 90/220ms transition; dispatch immediately without the former 550ms wait.
        AppHost.Navigation.Navigate<GameHubPage>(gameId,
            () => new GameHubPage { GameId = gameId, GameName = tile.Title });
    }

    /// <summary>
    /// 贴图→GameHub 目标解析（M-IA2 测试钩子；AppId ctor 守卫 C5-1 在此归因）：
    /// tile.AppId&gt;0=有效游戏身份→out GameId（GameHubPage 参数化）；
    /// tile null / AppId&lt;=0=未绑定占位贴图→false=回退旧链（VM 命令→选游戏页）。
    /// </summary>
    internal static bool TryResolveGameHubTarget(SphereGameTile tile, out AppId gameId)
    {
        gameId = default!;
        if (tile is null || tile.AppId <= 0) return false;
        gameId = new AppId(tile.AppId);
        return true;
    }

    /// <summary>§2.9 空态「前往设置」入口=跳设置页（D5.18 落地）。</summary>
    private void EmptyHint_Click(object sender, RoutedEventArgs e)
    {
        AppHost.Navigation.Navigate<Ui.Pages.Settings.SettingsPage>(
            () => new Ui.Pages.Settings.SettingsPage
            {
                DataContext = AppHost.Shell.Settings,
            });
    }

    /// <summary>
    /// M-IA2 空态引导（g_ia_plan §3 / R12 后半）：无默认游戏时引导「选择游戏」
    /// =进 GameSelectPage（新链：确认→GameHubPage；无 GameId 导航=全局区，
    /// 选游戏动作不归属游戏区）。「前往设置添加」（EmptyHint）保留同卡。
    /// </summary>
    private void ChooseGame_Click(object sender, RoutedEventArgs e)
    {
        AppHost.Navigation.Navigate<GameSelectPage>(
            () => new GameSelectPage { DataContext = AppHost.Shell.GameSelect });
    }

    /// <summary>贴图命令包装（非泛型 ICommand;RelayCommand 非泛型不接参数）。</summary>
    private sealed class DelegateTileCommand : ICommand
    {
        private readonly Action<SphereGameTile> _action;
        public DelegateTileCommand(Action<SphereGameTile> action) => _action = action;
        public bool CanExecute(object? parameter) => parameter is SphereGameTile;
        public void Execute(object? parameter)
        {
            if (parameter is SphereGameTile t) _action(t);
        }
        public event EventHandler? CanExecuteChanged { add { } remove { } }
    }
}

/// <summary>Visual state only. Input changes targets, never the displayed position or velocity.</summary>
internal sealed class DefaultGameCardMotion
{
    private SpringSample _idle, _lift, _x, _y, _press;
    private double _phase;
    private bool _hover, _focus, _pressed;
    private double _pointerX, _pointerY;
    internal double X => _x.Position;
    internal double Y => _idle.Position + _lift.Position + _y.Position + 0.6 * _press.Position;
    internal double Scale => 1 - 0.008 * _press.Position;
    internal double VerticalVelocity => _idle.Velocity + _lift.Velocity + _y.Velocity + 0.6 * _press.Velocity;

    internal void SetInteraction(bool hover, bool focus, bool pressed, double pointerX, double pointerY)
    {
        _hover = hover;
        _focus = focus;
        _pressed = pressed;
        _pointerX = double.IsFinite(pointerX) ? Math.Clamp(pointerX, -1, 1) : 0;
        _pointerY = double.IsFinite(pointerY) ? Math.Clamp(pointerY, -1, 1) : 0;
    }

    internal void Advance(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0) return;
        _phase = (_phase + seconds * 2 * Math.PI / 7) % (2 * Math.PI);
        var resting = _hover || _focus;
        _idle = Step(_idle, resting ? 0 : 1.5 * Math.Sin(_phase), 5.5, 1, seconds);
        _lift = Step(_lift, resting ? -1.2 : 0, 16, 1, seconds);
        // Keyboard reading stays still; pointer motion is deliberately smaller than idle travel.
        _x = Step(_x, _hover && !_focus ? _pointerX * 1.2 : 0, 14, 1, seconds);
        _y = Step(_y, _hover && !_focus ? _pointerY * 0.6 : 0, 14, 1, seconds);
        _press = Step(_press, _pressed ? 1 : 0, _pressed ? 30 : 18, _pressed ? 1 : 0.78, seconds);
    }

    private static SpringSample Step(SpringSample current, double target, double frequency, double damping, double seconds)
        => SpringMotion.Sample(current.Position, current.Velocity, target, frequency, damping, seconds);

    internal void Reset()
    {
        _idle = _lift = _x = _y = _press = default;
        _phase = _pointerX = _pointerY = 0;
        _hover = _focus = _pressed = false;
    }
}
