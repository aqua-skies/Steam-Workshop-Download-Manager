using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Queue;
using Xunit;

namespace Swdm2.UiTests.Tests.Downloads;

/// <summary>
/// M-IA5 §1.1 下载队列任务行游戏名副标题（行为级+几何量化，driver 反射跑）：
/// - 断言 1：GameNameText=GameAliasTable.KnownGames 别名解析（与 RebuildCategories
///   @DownloadsPageViewModel.cs:119-120 同源同口径，不造第二名）；
/// - 断言 2：未知游戏 fallback "AppId {id}"（两例）；
/// - 断言 3：默认筛选=全部（未调 SelectCategory ⇒ FilteredRows=Rows 全量）+
///   副标题文本与类别树游戏层节点 Display 同源一致；
/// - 几何量化：行模板两行文本（FileName+GameName）竖排不溢出不重叠
///   （StackPanel 垂直求和=两文本块高度；渲染宽≤首列实际宽，CharacterEllipsis 兜底）。
/// 行 VM 属 App 域展示派生量，core/downloads 契约零改（DownloadTask 不加字段）。
/// 变异红点（截真后立即还原零残留）：GameNameText 恒返常量→断言 1 红；
/// 去 fallback 分支→断言 2 红；默认筛选改非空种子→断言 3 红。
/// </summary>
public sealed class DownloadRowSubtitleTests
{
    private static readonly AppId GameGmod = new(4000);
    private static readonly AppId GameDontStarve = new(219740);
    private static readonly AppId UnknownA = new(999999);
    private static readonly AppId UnknownB = new(12345);

    private sealed class FakeProvider : Swdm2.Downloads.Providers.IDownloadProvider
    {
        public Task PauseAsync(DownloadTaskId id) => Task.CompletedTask;
        public Task CancelAsync(DownloadTaskId id) => Task.CompletedTask;
        public Task<bool> ExecuteAsync(DownloadTaskEntry entry, CancellationToken ct)
            => Task.FromResult(true);
    }

    private static DownloadScheduler MakeScheduler()
        => new DownloadScheduler(new DownloadQueue(), (_, _) => Task.FromResult(true), 1);

    private static DownloadTaskRowViewModel MakeRow(AppId app, string dir, string title)
    {
        var item = new WorkshopItem(new PublishedFileId(1), app, title);
        var task = new DownloadTask(new DownloadTaskId(Guid.NewGuid()), item, app, dir);
        return new DownloadTaskRowViewModel(task, new FakeProvider(), MakeScheduler());
    }

    private static DownloadsPageViewModel MakeVm(params DownloadTaskRowViewModel[] rows)
    {
        var vm = new DownloadsPageViewModel(new DownloadEventBus(1));
        foreach (var row in rows) vm.RegisterRow(row);
        return vm;
    }

    [WpfFact]
    public void Subtitle_Resolves_Known_Game_Alias()
    {
        Assert.Equal("Garry's Mod", MakeRow(GameGmod, @"C:\g", "gmod addon").GameNameText);
        Assert.Equal("Don't Starve", MakeRow(GameDontStarve, @"C:\d", "dst mod").GameNameText);
    }

    [WpfFact]
    public void Subtitle_Falls_Back_To_AppId_For_Unknown_Game()
    {
        Assert.Equal("AppId 999999", MakeRow(UnknownA, @"C:\x", "a").GameNameText);
        Assert.Equal("AppId 12345", MakeRow(UnknownB, @"C:\y", "b").GameNameText);
    }

    [WpfFact]
    public void Default_Filter_Is_All_Rows_And_Subtitle_Same_Source_As_Category_Node()
    {
        var rowKnown = MakeRow(GameGmod, @"C:\g", "gmod addon");
        var rowUnknown = MakeRow(UnknownA, @"C:\x", "unknown");
        var vm = MakeVm(rowKnown, rowUnknown);

        // 默认筛选=全部：未调 SelectCategory（_selectedCategory==null）⇒ FilteredRows 序列=Rows
        Assert.Equal(vm.Rows, vm.FilteredRows);

        // 副标题与类别树游戏层节点同源（同一 GameAliasTable 解析口径）
        Assert.Equal("Garry's Mod", vm.Categories.Single(c => c.AppId == GameGmod).Display);
        Assert.Equal(rowKnown.GameNameText, vm.Categories.Single(c => c.AppId == GameGmod).Display);
        Assert.Equal("AppId 999999", vm.Categories.Single(c => c.AppId == UnknownA).Display);
        Assert.Equal(rowUnknown.GameNameText, vm.Categories.Single(c => c.AppId == UnknownA).Display);
    }

    private const string PageXamlPath = "swdm2/src/Swdm2.App/Views/DownloadsPage.xaml";

    private static DirectoryInfo ResolveRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && dir.Name != "swdm2" && dir.Parent is not null) dir = dir.Parent;
        return dir?.Parent ?? new DirectoryInfo(Directory.GetCurrentDirectory());
    }

    /// <summary>加载页面 XAML 为对象树（剥 x:Class；clr-namespace 补程序集提示；
    /// 根换 UserControl=PageBase 抽象不可 XamlReader 直构；同 WorkshopBrowsePageVirtualizationTests
    /// 的 LoadPage 范式 D5.5 t44，真 App markup 同源）。</summary>
    private static FrameworkElement LoadPage()
    {
        var path = Path.Combine(ResolveRoot().FullName, PageXamlPath);
        var xaml = File.ReadAllText(path);
        xaml = Regex.Replace(xaml, @"\s+x:Class=""[^""]*""", string.Empty);
        // 无程序集提示的 clr-namespace 在 XamlReader.Parse（无 BAML 上下文）下按调用
        // 程序集解析=App 类型不可达 → 补 ;assembly=Swdm2.App（D5.3 工具链同族模式）
        xaml = Regex.Replace(xaml, "clr-namespace:([\\w.]+)(?<!;assembly=Swdm2.App)(?=\")",
            "clr-namespace:$1;assembly=Swdm2.App");
        xaml = Regex.Replace(xaml, @"<pages:PageBase(?=[\s>/.])", "<UserControl");
        xaml = Regex.Replace(xaml, @"</pages:PageBase\.Resources>", "</UserControl.Resources>");
        xaml = Regex.Replace(xaml, @"</pages:PageBase>", "</UserControl>");
        return (FrameworkElement)XamlReader.Parse(xaml);
    }

    /// <summary>逻辑树按 AutomationProperties.AutomationId 查找（模板内外均覆盖；
    /// XamlReader 树未布局=无可视子，逻辑树遍历同 WorkshopBrowsePageVirtualizationTests）。</summary>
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

    /// <summary>drain DataBind 优先级队列（绑定传输），driver STA 同步处理。</summary>
    private static void FlushDataBind()
        => Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }), System.Windows.Threading.DispatcherPriority.DataBind);

    /// <summary>几何量化：行模板两行文本（FileName+GameName）竖排不溢出不重叠。
    /// Measure/Arrange 手动布局（无需 Dispatcher 帧，driver STA 同步跑）；
    /// StackPanel 垂直方向 DesiredHeight=两文本块高度之和=竖排零重叠的布局级证据。</summary>
    [WpfFact]
    public void Row_Template_Two_Lines_No_Overflow_Or_Overlap()
    {
        var vm = MakeRow(GameGmod, @"C:\g", "GMOD addon with a long title for ellipsis check");
        var page = LoadPage();
        // XamlReader.Parse 路径 DataTemplate 隐式键=DataTemplateKey（非裸 Type），
        // 两路取：裸 Type 键 → 枚举兜底（本页唯一 DataTemplate=任务行模板）
        object? tmplObj = page.Resources[typeof(DownloadTaskRowViewModel)];
        if (tmplObj is null)
        {
            foreach (System.Collections.DictionaryEntry kv in page.Resources)
            {
                if (kv.Value is DataTemplate dt) { tmplObj = dt; break; }
            }
        }
        var template = Assert.IsType<DataTemplate>(tmplObj);

        var rowRoot = (FrameworkElement)template.LoadContent();
        rowRoot.DataContext = vm;
        // driver STA 无 Dispatcher 帧：绑定传输停在 DataBind 队列——同优先级 Invoke
        // flush（STA 线程内同步处理队列项，无 PushFrame 重入风险）
        FlushDataBind();
        const double availableWidth = 960;
        rowRoot.Measure(new Size(availableWidth, double.PositiveInfinity));
        rowRoot.Arrange(new Rect(0, 0, availableWidth, rowRoot.DesiredSize.Height));
        FlushDataBind();

        var fileNameTb = FindByAutomationId<TextBlock>(rowRoot, "DownloadsPage_TaskList_Item_FileNameText");
        var gameNameTb = FindByAutomationId<TextBlock>(rowRoot, "Downloads_TaskList_Item_GameName");
        Assert.NotNull(fileNameTb);
        Assert.NotNull(gameNameTb); // 副标题 TextBlock 存在于行模板（断言锚点）
        Assert.Equal("Garry's Mod", gameNameTb!.Text); // 绑定解析与 VM 同源展示

        // 竖排两行不重叠：垂直 StackPanel DesiredHeight=两文本块高度之和
        var panel = gameNameTb.Parent as StackPanel;
        Assert.NotNull(panel);
        Assert.Equal(fileNameTb!.DesiredSize.Height + gameNameTb.DesiredSize.Height,
            panel!.DesiredSize.Height, 2);
        Assert.True(fileNameTb.DesiredSize.Height > 0);
        Assert.True(gameNameTb.DesiredSize.Height > 0);
        // 行根容纳双行（竖向不溢出）
        Assert.True(rowRoot.RenderSize.Height >= panel.DesiredSize.Height);
        // 水平不溢出：两文本渲染宽≤首列实际宽（CharacterEllipsis 兜底）
        var grid = Assert.IsType<Grid>(rowRoot);
        var col0 = grid.ColumnDefinitions[0].ActualWidth;
        Assert.True(gameNameTb.RenderSize.Width <= col0,
            $"gameName overflow: {gameNameTb.RenderSize.Width} > col0 {col0}");
        Assert.True(fileNameTb.RenderSize.Width <= col0,
            $"fileName overflow: {fileNameTb.RenderSize.Width} > col0 {col0}");
    }
}
