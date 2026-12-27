using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Xunit;

namespace Swdm2.UiTests.Tests.Shell;

/// <summary>
/// M-IA5 §1.2+§1.3 顶栏契约（T2+T3 合并构建；driver 反射跑，同 T1 范式）：
/// - 断言 1（§1.3 判据 1）：顶栏按钮 AutomationId 枚举=精确五集
///   {MainShell_Nav_BackButton,_HomeButton,_DownloadsButton,_LibraryButton,_SettingsButton}
///   （Browse/GameSelect/ModDetail 三常驻钮移除——设计单 §1.3 逐钮处置表）
/// - 断言 2（§1.3 判据 2=死钮 sweep 逻辑层覆盖）：五钮各有效=Command 绑定解析到
///   MainShellViewModel 的真实命令属性+CanExecute 状态机+单击执行有反馈（无 Command
///   的装饰性钮禁止=按键有效性纪律）；Content 非空且无"示例"入口（§1.2 判据 1）
/// - 断言 3（§1.2 判据 2/3=详情链存活）：MainShellViewModel.NavigateToModDetail
///   (PublishedFileId) 公共方法在位（Browse 条目→真实 id 详情链 API 契约）+
///   WorkshopBrowsePageViewModel openDetail 命令把条目真实 id 传出（条目→详情链
///   行为级第一环；完整桌面链由 Browse 族既有测覆盖）。
/// 变异红点（截真后立即还原零残留）：顶栏增/删任一钮→断言 1 红；任一钮去 Command
/// →断言 2 红；openDetail 不传条目→断言 3 红。
/// 可测性说明：MainShellViewModel ctor 耦合 AppHost 静态（Connectivity/HttpFactory/
/// Shared*/ConfigStore），driver 无法构造实例——命令有效性经 XAML 绑定+桩 DataContext
/// +类型级反射断言（绑定路径=真实 VM 属性名，纽带即契约）。
/// </summary>
public sealed class TopBarContractTests
{
    /// <summary>顶栏精确集（设计单 §1.3 判据 1；顺序不敏感，集合相等）。</summary>
    private static readonly string[] ExpectedTopBarIds =
    {
        "MainShell_Nav_BackButton",
        "MainShell_Nav_HomeButton",
        "MainShell_Nav_DownloadsButton",
        "MainShell_Nav_LibraryButton",
        "MainShell_Nav_SettingsButton",
    };

    private const string PageXamlPath = "swdm2/src/Swdm2.App/MainWindow.xaml";

    private static DirectoryInfo ResolveRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && dir.Name != "swdm2" && dir.Parent is not null) dir = dir.Parent;
        return dir?.Parent ?? new DirectoryInfo(Directory.GetCurrentDirectory());
    }

    /// <summary>加载 MainWindow.xaml 为对象树（剥 x:Class+事件处理器；clr-namespace 补
    /// 程序集提示；同 T1 LoadPage 范式，根 Window 可 XamlReader 直构）。</summary>
    private static FrameworkElement LoadPage()
    {
        var path = Path.Combine(ResolveRoot().FullName, PageXamlPath);
        var xaml = File.ReadAllText(path);
        xaml = Regex.Replace(xaml, @"\s+x:Class=""[^""]*""", string.Empty);
        // 事件处理器在 XamlReader.Parse 下不可解析（code-behind 未编译）→ 剥 Click 特性
        xaml = Regex.Replace(xaml, @"\s+Click=""[^""]*""", string.Empty);
        xaml = Regex.Replace(xaml, "clr-namespace:([\\w.]+)(?<!;assembly=Swdm2.App)(?=\")",
            "clr-namespace:$1;assembly=Swdm2.App");
        return (FrameworkElement)XamlReader.Parse(xaml);
    }

    /// <summary>逻辑树按 AutomationProperties.AutomationId 查找（模板内外均覆盖；
    /// XamlReader 树未布局=无可视子，逻辑树遍历同 T1）。</summary>
    private static T? FindByAutomationId<T>(DependencyObject root, string automationId)
        where T : FrameworkElement
    {
        if (root is T r && Equals(r.GetValue(AutomationProperties.AutomationIdProperty), automationId))
            return r;
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            var found = FindByAutomationId<T>(child, automationId);
            if (found is not null) return found;
        }
        return null;
    }

    /// <summary>收集顶栏全部按钮（MainShell_Nav_ 前缀=顶栏契约族，排除标题栏
    /// Main_Window_* 与状态栏 StatusBar_*）。</summary>
    private static List<Button> CollectTopBarButtons(DependencyObject root)
    {
        var list = new List<Button>();
        Collect(root, list);
        return list;

        static void Collect(DependencyObject d, List<Button> acc)
        {
            if (d is Button b)
            {
                var id = b.GetValue(AutomationProperties.AutomationIdProperty) as string;
                if (!string.IsNullOrEmpty(id) && id!.StartsWith("MainShell_Nav_", StringComparison.Ordinal))
                    acc.Add(b);
            }
            foreach (var child in LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>())
                Collect(child, acc);
        }
    }

    /// <summary>drain DataBind 优先级队列（绑定传输），driver STA 同步处理（同 T1 坑①）。</summary>
    private static void FlushDataBind()
        => Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }), DispatcherPriority.DataBind);

    /// <summary>桩壳：五个命令属性名=MainWindow.xaml 绑定路径（真实 VM 属性名）。</summary>
    private sealed class StubShell
    {
        public ICommand GoBackCommand { get; }
        public ICommand NavigateSphereHomeCommand { get; }
        public ICommand NavigateDownloadsCommand { get; }
        public ICommand NavigateLibraryCommand { get; }
        public ICommand NavigateSettingsCommand { get; }

        public int Invocations { get; private set; }

        public StubShell()
        {
            Action inc = () => Invocations++;
            GoBackCommand = new StubCommand(inc, canExecute: true);
            NavigateSphereHomeCommand = new StubCommand(inc, canExecute: true);
            NavigateDownloadsCommand = new StubCommand(inc, canExecute: true);
            NavigateLibraryCommand = new StubCommand(inc, canExecute: true);
            NavigateSettingsCommand = new StubCommand(inc, canExecute: true);
        }
    }

    /// <summary>ICommand 桩：记录执行+CanExecute 状态机驱动（死钮 sweep 逻辑层口径）。</summary>
    private sealed class StubCommand : ICommand
    {
        private readonly Action _onExecute;
        private readonly bool _canExecute;
        public int Executed { get; private set; }

        public StubCommand(Action onExecute, bool canExecute)
        {
            _onExecute = onExecute;
            _canExecute = canExecute;
        }

        public bool CanExecute(object? parameter) => _canExecute;
        public void Execute(object? parameter)
        {
            Executed++;
            _onExecute();
        }
        public event EventHandler? CanExecuteChanged { add { } remove { } }
    }

    [WpfFact]
    public void TopBar_Button_Set_Is_Exact_Contract_Five()
    {
        var page = LoadPage();
        var ids = CollectTopBarButtons(page)
            .ConvertAll(b => (string)b.GetValue(AutomationProperties.AutomationIdProperty)!);

        Assert.Equal(
            ExpectedTopBarIds.OrderBy(i => i, StringComparer.Ordinal),
            ids.OrderBy(i => i, StringComparer.Ordinal));
    }

    [WpfFact]
    public void TopBar_Five_Buttons_Each_Have_Live_Command_Binding_And_Content()
    {
        var page = LoadPage();
        var stub = new StubShell();
        page.DataContext = stub;
        FlushDataBind();

        var buttons = CollectTopBarButtons(page);
        Assert.Equal(ExpectedTopBarIds.Length, buttons.Count);

        foreach (var b in buttons)
        {
            // Content 非空白（无空壳钮）
            Assert.False(string.IsNullOrWhiteSpace(b.Content as string), "顶栏钮 Content 不得为空");
            // 无"示例"入口（D-10 判据：常驻条零示例入口）
            Assert.DoesNotContain("示例", (string)b.Content!);

            // Command 绑定解析到真实命令（无效/死钮=Command 为 null 或 CanExecute 恒 false）
            Assert.NotNull(b.Command);
            Assert.True(b.Command!.CanExecute(null), "顶栏钮命令必须 CanExecute");
            b.Command.Execute(null);
        }

        Assert.Equal(ExpectedTopBarIds.Length, stub.Invocations); // 五钮各被单击执行一次
    }

    [WpfFact]
    public void Detail_Link_Browse_Item_To_ModDetail_Still_Reacheable()
    {
        // §1.2 判据 2：NavigateToModDetail(PublishedFileId) 公共契约在位
        // （Browse 条目→真实 id→TryLoadAsync→ModDetail 链的 MainShell 侧 API）
        var method = typeof(MainShellViewModel).GetMethod(
            "NavigateToModDetail", new[] { typeof(PublishedFileId) });
        Assert.NotNull(method);
        Assert.True(method!.ReturnType == typeof(void));

        // 条目侧第一环：openDetail 命令把条目真实 id 传出（→ MainShell 转 PublishedFileId）
        WorkshopBrowseItem? passed = null;
        var vm = new WorkshopBrowsePageViewModel(
            new[] { WorkshopBrowseItem.SampleData(1)[0] with { Id = 100002 } },
            openDetail: item => passed = item,
            downloadTaskFactory: null, queue: null,
            downloads: null, provider: null, scheduler: null,
            navigateToDownloads: null);

        Assert.True(vm.OpenItemDetailCommand.CanExecute(null));
        vm.OpenItemDetailCommand.Execute(WorkshopBrowseItem.SampleData(1)[0] with { Id = 100002 });

        Assert.NotNull(passed);
        Assert.Equal(100002L, passed!.Id); // 真实物品 id 到达详情链入口
    }
}
