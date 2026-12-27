using System.Windows;
using System.ComponentModel;
using System.Windows.Controls;
using Swdm2.App.Boot;
using Swdm2.App.Logging;
using Swdm2.App.Views;

namespace Swdm2.App;

/// <summary>
/// Interaction logic for MainWindow.xaml（D5.3:t2 §2.4 窗口 chrome）。
/// 路线=fallback 条款（WindowChrome+自绘标题栏；弃 WPF-UI FluentWindow/TitleBar
/// ——沙箱 UIA 零子的实证见 MainWindow.xaml 头注）。
/// </summary>
public partial class MainWindow : Window
{
    private readonly ShutdownCoordinator _shutdown;
    private bool _systemEnding;
    private Ui.Controls.CloseVisualSession? _closeVisual;

    public MainWindow()
    {
        InitializeComponent();
        var appAssembly = typeof(MainWindow).Assembly;
        var version = System.Reflection.CustomAttributeExtensions
            .GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(appAssembly)
            ?.InformationalVersion.Split('+')[0] ?? appAssembly.GetName().Version?.ToString(3);
        Title = $"SWDM {version}";
        _shutdown = new ShutdownCoordinator(AppHost.StopAsync, Close,
            ex => SwdmLogging.Warning(ex, "ApplicationShutdown"),
            beginVisualClose: BeginVisualClose, finishVisualClose: FinishVisualCloseAsync);
        Closing += (_, e) => _shutdown.OnClosing(e);
        if (Application.Current is { } application)
        {
            SessionEndingCancelEventHandler ending = (_, _) => { _systemEnding = true; _closeVisual?.Cancel(); };
            application.SessionEnding += ending;
            Closed += (_, _) => application.SessionEnding -= ending;
        }
        Closed += (_, _) => _closeVisual?.Cancel();
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized) _closeVisual?.Cancel(); };
        Ui.Chrome.MonitorWorkAreaChrome.Attach(this);
        // AppHost.Start() runs before window construction (App.OnStartup order;
        // the shell VM is the page host + download chain owner).
        DataContext = AppHost.Shell;

        // Route/history commit immediately; the dedicated presenter owns navigation motion.
        // D5.15（用户 2026-10-03 亲定）：默认页=球体主页（进入即球体主页；
        // t54 验收①）。ModDetail 改由贴图点击/导航钮进入。
        AppHost.Navigation.Attach(PageHost);
        AppHost.Navigation.Initialize<Ui.Pages.SphereHomePage>(() => new Ui.Pages.SphereHomePage
        {
            DataContext = AppHost.Shell.SphereHome,
        });
        var descriptor = DependencyPropertyDescriptor.FromProperty(ContentControl.ContentProperty, typeof(ContentControl))
            ?? throw new InvalidOperationException("页面容器缺少内容属性。");
        EventHandler changed = (_, _) => UpdateNavigationSelection();
        descriptor.AddValueChanged(PageHost, changed);
        Closed += (_, _) => descriptor.RemoveValueChanged(PageHost, changed);
        UpdateNavigationSelection();
    }

    private void UpdateNavigationSelection()
    {
        var section = PageHost.Content switch
        {
            DownloadsPage => "Downloads",
            LibraryPage => "Library",
            Ui.Pages.Settings.SettingsPage => "Settings",
            _ => "Home"
        };
        NavHome.Tag = section == "Home" ? "Current" : null;
        NavDownloads.Tag = section == "Downloads" ? "Current" : null;
        NavLibrary.Tag = section == "Library" ? "Current" : null;
        NavSettings.Tag = section == "Settings" ? "Current" : null;
    }

    private void BeginVisualClose()
    {
        if (_systemEnding) return;
        AppHost.Navigation.Current?.SetNavigationActive(false);
        ClosingStatus.Visibility = Visibility.Visible;
        PageHost.IsHitTestVisible = false;
        if (!Ui.Controls.MotionPreferences.ReduceMotion && IsVisible && WindowState != WindowState.Minimized
            && Content is UIElement visual)
            _closeVisual = new Ui.Controls.CloseVisualSession(visual, PageHost.BeginClose, PageHost.Settle, diagnostic: SwdmLogging.Information);
    }

    private Task FinishVisualCloseAsync()
    {
        if (_systemEnding || Ui.Controls.MotionPreferences.ReduceMotion || !IsVisible || WindowState == WindowState.Minimized)
            _closeVisual?.Cancel();
        return _closeVisual?.FinishAsync() ?? Task.CompletedTask;
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

    private void BtnMin_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
}
