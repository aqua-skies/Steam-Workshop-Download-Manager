# SA1 抽取笔记 · PCL2 顶层页面与 PageTools（18 源文件，11 页面）

基准：`C:\tmp\PCL2\PCL-Community_PCL2\Plain Craft Launcher 2\Pages`
阅读范围：A 组 8 个顶层页面（HomepageNewsView / HelpDetail / LogLeft+Right / SpeedLeft+Right / SelectLeft+Right），B 组 PageTools 3 个页面（Left / GameLink / Test）。每个文件均从头读到尾。

**给抄 UI 的人的第一结论**：这 18 个文件里**没有任何 XAML 内的 Storyboard / PlaneProjection / DoubleAnimation / easing**。PCL2 的页面切换动画全部在 C# 代码里通过自研 `ModAnimation` 助手函数实现（`AaCode` / `AaGridLengthWidth` / `AniStart` / `AniStop` / `AniDispose`），唯一一处 XAML 内的 RenderTransform 是 GameLink 里一根竖分隔线的 `ScaleTransform`。要抄"页面切换动画"必须去抄 `ModAnimation`（不在本组文件内），本组文件提供的是**动画的调用姿态**和**页面生命周期钩子**（`PageOnEnter` / `PageOnExit` / `PageEnter` 事件 / `PanScroll` 绑定）。

---

## 全局：自定义控件（Coms）用法与资源键汇总

### 本组文件出现的自定义控件

| 控件 | 命名空间 | 出现文件与典型属性 |
|---|---|---|
| `MyPageRight` | `local:PCL` | 所有右页面的根元素。关键附加属性：`PanScroll="{Binding ElementName=PanBack}"`（PageHelpDetail.xaml:5 / PageSpeedRight.xaml:8 / PageSelectRight.xaml:7 / PageLogRight 未设但有内部滚动器），`MinWidth="150"`（NewsView:11） |
| `MyPageLeft` | `local:PCL` | 所有左页面根元素。关键附加属性：`AnimatedControl="{Binding ElementName=PanList, Mode=OneWay}"`（PageLogLeft.xaml:5 / PageSelectLeft.xaml:5），PageToolsLeft 在 cs 里 `AnimatedControl = PanItem`（PageToolsLeft.xaml.cs:16） |
| `MyScrollViewer` | `local:PCL` | 几乎所有滚动容器。常用属性组合：`VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled" DeltaMult="0.7" MaxWidth="300" MinWidth="250" Style="{StaticResource ScrollViewerFullMargin}"`（PageLogLeft.xaml:13-15 / PageSelectLeft.xaml:13-15） |
| `MyCard` | `local:PCL` | 卡片容器。属性：`Title`、`Margin`、`CanSwap="True"`、`IsSwapped="True"`、`UseAnimation="False"`、`HasMouseAnimation="True"`、`x:Name`。cs 里 `MyCard.SwapedHeight` 常量用于内容 StackPanel 的上边距（PageSelectRight.xaml.cs:262） |
| `MyListItem` | `local:PCL` | 列表行（本组大量在 cs 里 new 出来）。属性：`Title`、`Info`、`Type`（`MyListItem.CheckType.RadioBox` / `Clickable`）、`Height`、`MinPaddingRight`、`IsScaleAnimationEnabled = false`、`LogoScale`、`SvgIcon`、`Logo`、`Tags`、`ContextMenu`、`Buttons`、`ContentHandler`、`Tag` |
| `MyIconButton` | `local:PCL` | 列表行内小按钮。属性：`SvgIcon`（`lucide/xxx` 字符串）、`LogoScale`、`Height/Width`、`Theme="Black"`、`ToolTip` |
| `MyIconTextButton` | `local:PCL` | 图标+文字按钮（PageLogRight.xaml:47-66、PageToolsGameLink.xaml:333-344） |
| `MyTextButton` | `local:PCL` | 文字链接按钮（NewsView:98、GameLink 页脚） |
| `MyButton` | `local:PCL` | 主按钮。属性：`Text`、`ColorType="Highlight"|"Normal"|"Red"`、`MinWidth`、`Width`、`Height`、`Padding="13,0"` / `"13,8"` |
| `MyCheckBox` | `local:PCL` | `Text`、`Checked="True"`、`Margin="5,0,5,0"`（PageLogRight.xaml:45） |
| `MySlider` | `local:PCL` | `MaxValue="29" Value="13" Tag="SystemMaxLog" Change="SliderMaxLog_ValueChanged"`、`getHintText` 回调（PageLogRight.xaml:75-78） |
| `MySearchBox` | `local:PCL` | `HintText`、`ToolTip`、`TextChanged`（PageSelectRight.xaml:14） |
| `MyTextBox` | `local:PCL` | `HintText`、`MaxLines="1"`、`ValidateRules`（`val:HttpAndUncValidator` / `FolderPathValidator` / `FileNameValidator` / `RegexValidator` / `NullOrEmptyValidator`）、`ValidatedTextChanged`、`ForceShowAsSuccess()` |
| `MyComboBox` | `local:PCL` | `DropDownWidthSync="False"`、`Height="26"`、`SelectedIndex="0"` |
| `MyHint` | `local:PCL` | `Theme="Blue"|"Yellow"|"Red"`、`MinHeight="36" MaxHeight="64"`、`Text`（PageToolsGameLink.xaml:75） |
| `MyLoading` | `local:PCL` | `Text`、`AutoRun="False"`、`IsHitTestVisible="False"`、`Margin="20,20,20,17"` |
| `MyImage` | `local:PCL` | `CornerRadius="6"`、`Stretch="UniformToFill"`、`Source`、`ToolTip`（NewsView:48-55） |
| `MyMenuItem` | `local:PCL` | 右键菜单项：`Name`、`Header`、`SvgIcon`、`Padding`（PageSelectLeft.xaml.cs:80-86） |
| `core:WaterfallPanel` | `PCL.Core.UI.Controls` | 瀑布流面板（**NewsView 独有**）：`ColumnSpacing="14" RowSpacing="14" LayoutMode="AutoFit" MaxItemWidth="240" Margin="0,0,0,10"` + 虚拟化（NewsView.xaml:21-29） |
| `svgIcon:SvgIcon` | `PCL.Core.UI.Controls.SvgIcon` | `Width="14" Stretch="Uniform" IconBrush="{DynamicResource ColorBrushGray1}" Icon="lucide/ethernet-port"`（GameLink:111-115） |
| `local:MinecraftServerQuery` | `local:PCL` | 封装的服务器查询控件（PageToolsTest.xaml:125） |
| `local:CustomEventService` | 附加属性 | `local:CustomEventService.EventType="OpenUrl" EventData="https://..."`（GameLink:85-86 等多处）——声明式事件绑定，替代 Click |

### 资源字典 / MergedDictionaries

本组 18 个文件**没有一处 `MergedDictionaries`**。`ResourceDictionary` 只有两处局部定义：
- PageSpeedLeft.xaml:10-27（`Grid.Resources` 内 `x:Key="Split"` 的 TextBlock 样式， LinearGradientBrush 分隔线）
- PageToolsTest.xaml:33-37（`Grid.Resources` 内 TextBlock 样式，`BasedOn="{StaticResource BasedOnTextBlock}"`）

### StaticResource / DynamicResource 键（全部收集）

**StaticResource**：`ScrollViewerFullMargin`、`ColorBrushGray3`、`ColorBrushGray1`、`ColorBrushSemiTransparent`、`BasedOnTextBlock`、`LocalizationFormatConverter`、`NullToVisibilityConverter`、`BooleanToVisibilityConverter`
**DynamicResource**：`ColorBrushBackground`、`ColorBrush1`、`ColorBrush3`、`ColorBrushGray2`、`ColorBrushGray4`、`ColorBrushRedLight`、`ColorBrushDebug` / `ColorBrushInfo` / `ColorBrushInfoDark` / `ColorBrushWarn` / `ColorBrushError` / `ColorBrushFatal`（PageLogRight.xaml.cs:33-53 在 cs 里取）、`ColorObjectBg1`、`ColorObject3`、`Split`（PageSpeedLeft）
本地化键全部走 `DynamicResource`（如 `Tools.GameLink.xxx`、`Select.Instance.xxx`、`LogPage.xxx`），cs 里走 `Lang.Text("...")`。

---

## A 组 · 顶层页面

### 1. PageHomepageNewsView（主页新闻瀑布流）

**布局骨架**（PageHomepageNewsView.xaml）：
- 根 `MyPageRight`，`MinWidth="150"`（:11），DataContext 设为 `vm:NewsViewModel`（:13-15，PCL.Core.ViewModel.Homepage）
- 单层 `Grid`（:17）内放三样东西，全部堆叠（无行列）：
  1. `ItemsControl ItemsSource="{Binding NewsItems}"`（:18）
     - ItemsPanel：`core:WaterfallPanel`，`Margin="0,0,0,10" ColumnSpacing="14" RowSpacing="14" LayoutMode="AutoFit" MaxItemWidth="240"` + `VirtualizingPanel.IsVirtualizing="True" VirtualizationMode="Recycling" CacheLengthUnit="Item"`（:21-29）
     - ItemTemplate：`local:MyCard` > `Grid Margin="12"`，5 行 RowDefinition 全为 `Height="Auto"`（图片/标题/作者时间/简介/阅读更多，:36-46）
  2. 错误 TextBlock `Foreground="{DynamicResource ColorBrushRedLight}"` + `NullToVisibilityConverter`（:119-122）
  3. 加载卡片 `MyCard Margin="32"` 居中 + `MyLoading Margin="20,20,20,17"`，`Visibility` 绑 `IsLoading` + `BooleanToVisibilityConverter`（:124-130）
- **无 ScrollViewer**（滚动由 `MyPageRight` 基类的 `PanScroll` 机制在父级提供，本页未设 PanScroll）

**列表项 UI**（DataTemplate，:34-114）：
```xml
<local:MyCard>
    <Grid Margin="12">
        <local:MyImage HorizontalAlignment="Stretch" CornerRadius="6" SnapsToDevicePixels="True"
                       Source="{Binding Image}" Stretch="UniformToFill" ToolTip="{Binding ImageAltText}" />
        <Border Grid.Row="1" Margin="0,5,0,0" Background="{DynamicResource ColorBrushBackground}"
                ClipToBounds="True" CornerRadius="6" Padding="5,3">
            <TextBlock FontSize="16" FontWeight="Bold" Foreground="{DynamicResource ColorBrush1}" Text="{Binding Title}" TextWrapping="Wrap" />
        </Border>
        <Grid Grid.Row="2" Margin="0,5,0,0">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="*" /> <ColumnDefinition Width="Auto" />
            </Grid.ColumnDefinitions>
            <TextBlock Grid.Column="0" Foreground="{DynamicResource ColorBrushGray2}" Text="{Binding Author}" />
            <TextBlock Grid.Column="1" Foreground="{DynamicResource ColorBrushGray2}"
                       Text="{Binding PublishDate, Converter={StaticResource LocalizationFormatConverter}, ConverterParameter=g}" />
        </Grid>
        <TextBlock Grid.Row="3" Margin="0,5,0,0" Foreground="{DynamicResource ColorBrushGray4}" Text="{Binding Description}" TextWrapping="Wrap" />
        <local:MyTextButton Grid.Row="4" Margin="0,5,5,0" HorizontalAlignment="Right"
                            Foreground="{DynamicResource ColorBrushGray2}" Text="{DynamicResource Launch.Homepage.News.ViewDetail}">
            <i:Interaction.Triggers>
                <i:EventTrigger EventName="Click">
                    <i:InvokeCommandAction Command="{Binding DataContext.OpenReadCommand, RelativeSource={RelativeSource AncestorType=local:MyPageRight}}"
                                            CommandParameter="{Binding Url}" />
                </i:EventTrigger>
            </i:Interaction.Triggers>
        </local:MyTextButton>
    </Grid>
</local:MyCard>
```
注意用 `xmlns:i="http://schemas.microsoft.com/xaml/behaviors"` 的 Interaction.Triggers 把 Click 路由到父级 DataContext 的命令（:104-111）——抄 MVVM 按钮路由时照这个写。

**动画**：无（本页零动画）。
**导航**：无返回按钮、无 PageBack；点击"查看详情"只是 `OpenReadCommand` 开 URL。cs（12 行）仅 `InitializeComponent()` + `DataContext = new NewsViewModel()`（:9-10）。

**尺寸清单**：MinWidth 150；卡片内 Grid Margin 12；图片 CornerRadius 6；标题 Border Margin 0,5,0,0 / CornerRadius 6 / Padding 5,3；标题 FontSize 16 Bold；作者/时间行 Margin 0,5,0,0；简介 Margin 0,5,0,0；按钮 Margin 0,5,5,0；加载卡片 Margin 32、内载 Margin 20,20,20,17；WaterfallPanel 列间距 14 / 行间距 14 / Marg 0,0,0,10 / 单列最大 240。

**一句话**：主页新闻页 = `ItemsControl` + 自研 `WaterfallPanel` 瀑布流（AutoFit/MaxItemWidth 240/间距 14），卡片模板是"图片+标题底色条+作者时间+简介+查看更多"五行 Auto 行，纯 MVVM 绑定零动画。

---

### 2. PageHelpDetail（帮助详情页，动态 XAML 注入）

**布局骨架**（PageHelpDetail.xaml，仅 24 行）：
- 根 `MyPageRight`，`PanScroll="{Binding ElementName=PanBack}"`（:5）——**这是把外层页面滚动交给内部 MyScrollViewer 的标准写法**
- `MyScrollViewer x:Name="PanBack" VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled"`（:6-8）
- 内层 `StackPanel x:Name="PanCustom" Margin="25,25,25,10"`（:9），其 `StackPanel.Resources` 定义三条隐式样式（:10-21）：
```xml
<Style TargetType="TextBlock" BasedOn="{StaticResource BasedOnTextBlock}">
    <Setter Property="TextWrapping" Value="Wrap" />
</Style>
<Style TargetType="local:MyCard">
    <Setter Property="Margin" Value="0,0,0,15" />
</Style>
<Style TargetType="Image">
    <Setter Property="RenderOptions.BitmapScalingMode" Value="HighQuality" />
    <Setter Property="HorizontalAlignment" Value="Center" />
</Style>
```
**这个模式值得抄**：详情页正文容器用隐式 Style 统一所有子元素的边距/换行/图像质量，而不是每个元素重复写。

**动态内容注入**（PageHelpDetail.xaml.cs:49-69）：
```csharp
private void ApplyContent(HelpContent content)
{
    var xaml = ModMain.ArgumentReplace(content.Xaml);
    while (xaml.Contains("xmlns"))
        xaml = xaml.RegexReplace("xmlns[^\"']*(\"|')[^\"']*(\"|')", "").Replace("xmlns", "");
    xaml =
        $"<StackPanel xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" ... xmlns:local=\"clr-namespace:PCL;assembly=Plain Craft Launcher 2\">{xaml}</StackPanel>";
    var element = (UIElement)ModBase.GetObjectFromXML(xaml, out var sanitizeResult);
    foreach (var unsupported in sanitizeResult.UnsupportedTypesFound)
        HintService.Hint(Lang.Text("Event.Sanitize.UnsupportedTypeHint", unsupported), HintType.Error);
    _content = content;
    PanCustom.Children.Clear();
    PanCustom.Children.Add(element);
    if (ModMain.frmMain?.pageCurrent.page == FormMain.PageType.HelpDetail)
        ModMain.frmMain.PageNameRefresh();
}
```
帮助内容由 JSON + 同名 XAML 文件对组成（`LoadContent`，:26-47），剥掉外部 xmlns 后包一层 StackPanel 再 `ModBase.GetObjectFromXML` 解析；`sanitizeResult` 对不支持的类型弹 Hint。

**导航/生命周期**：
- 构造函数 `internal PageHelpDetail(HelpContent content)`（:16-21）——**页面参数通过构造函数注入**（不是 PageArg 字典），`Loaded += (_, _) => PanBack.ScrollToHome();`（:19）每次进入滚回顶部
- `IRefreshable.Refresh()`（:71-85）重新读盘并重渲染
- `ModMain.frmMain.PageNameRefresh()`（:67-68）刷新页头标题

**动画**：无。
**尺寸清单**：PanCustom Margin 25,25,25,10；隐式 MyCard Margin 0,0,0,15。（正文内尺寸由外部 XAML 片段自带。）

**一句话**：动态 XAML 注入的详情页壳——MyScrollViewer + 带三条隐式样式的 StackPanel 容器，内容是从磁盘读到的 XAML 片段经消毒后 `GetObjectFromXML` 解析塞进去，参数走构造函数注入。

---

### 3. PageLogLeft + PageLogRight（游戏实时日志，左右栏）

#### PageLogLeft（左栏：游戏实例列表）
**布局骨架**（PageLogLeft.xaml，20 行）：
- 根 `MyPageLeft`，`AnimatedControl="{Binding ElementName=PanList, Mode=OneWay}"`（:5）——**左栏列表整体作为动画载体**
- `AdornerDecorator` > `Grid`，3 行：`Auto / *（默认 star）/ 5`（:8-12）
- 行 1 放 `MyScrollViewer DeltaMult="0.7" MaxWidth="300" MinWidth="250" VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled" Style="{StaticResource ScrollViewerFullMargin}"`（:13-15），内含 `StackPanel x:Name="PanList"`（:16）

**列表项 UI**（全部在 cs 里动态构建，PageLogLeft.xaml.cs:48-74）：
```csharp
ModMain.frmLogLeft.PanList.Children.Add(new TextBlock
    { Text = Lang.Text("LogPage.Left.InstancesTitle"), Margin = new Thickness(13d, 18d, 5d, 4d), Opacity = 0.6d, FontSize = 12d });
foreach (var item in shownLogs)
{
    var newItem = new MyListItem
    {
        IsScaleAnimationEnabled = false, Type = MyListItem.CheckType.RadioBox, MinPaddingRight = 30,
        Title = version.Name, Info = $"{version.Info} - {Lang.Date(proc.StartTime, \"T\")}", Height = 40d, Tag = uuid
    };
    newItem.Changed += ModMain.frmLogLeft.Version_Change;
    var removeButton = new MyIconButton { SvgIcon = "lucide/trash-2", LogoScale = 1.1d };
    removeButton.Click += (a, b) => ModMain.frmLogLeft.Remove_Click(a, (RoutedEventArgs)b);
    newItem.Buttons = new[] { removeButton };
    if (uuid == currentUuid) newItem.Checked = true;
    ModMain.frmLogLeft.PanList.Children.Add(newItem);
}
```
**右键菜单**：本页无（右键功能在 PageSelectLeft）。

**导航**：`Reload()` 里若 `shownLogs.Count == 0` 则 `ModMain.frmMain.PageChange((FormMain.PageType)ModMain.frmMain.PageCurrentSub)`（:42）自动切走。`Loaded/Unloaded` 都调 `BtnExtraLog.ShowRefresh()`（:28、:33）刷新主窗额外按钮。

**动画**：无直接动画调用（列表项 `IsScaleAnimationEnabled = false` 显式关掉缩放动画——**左栏列表项一律关缩放动画，这是 PCL2 的统一习惯**，三个左栏页全部如此）。

**尺寸清单**：行定义 Auto / * / 5；MyScrollViewer MaxWidth 300 MinWidth 250 DeltaMult 0.7；分类标题 TextBlock Margin 13,18,5,4 Opacity 0.6 FontSize 12；MyListItem Height 40 MinPaddingRight 30；删除按钮 LogoScale 1.1。

#### PageLogRight（右栏：日志正文 + 操作浮层卡片）
**布局骨架**（PageLogRight.xaml，83 行）：
- 根 `MyPageRight`（**无 PanScroll**，因为内部是 RichTextBox 自管滚动）
- `Grid` > `Grid x:Name="PanAllBack"`（:8）内含：
  1. `MyCard Margin="16,16,16,100" x:Name="PanLogCard"`（:9），内嵌 `MyScrollViewer Margin="12,40,12,20" VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled" x:Name="PanBack"`（:10-13）> `RichTextBox x:Name="PanLog" FontSize="14" FontFamily="Consolas" BorderThickness="0" Background="Transparent" IsReadOnly="True"` + 一整套虚拟化开关（:14-26）：
```xml
<RichTextBox x:Name="PanLog" FontSize="14" FontFamily="Consolas"
             HorizontalAlignment="Stretch" VerticalAlignment="Stretch"
             BorderThickness="0" Background="Transparent" IsReadOnly="True"
             VirtualizingPanel.IsVirtualizing="True"
             VirtualizingPanel.VirtualizationMode="Recycling"
             VirtualizingPanel.IsContainerVirtualizable="True"
             VirtualizingPanel.IsVirtualizingWhenGrouping="True"
             VirtualizingPanel.ScrollUnit="Pixel" />
```
  2. 底部操作浮层卡片 `MyCard x:Name="CardOperation" Visibility="Visible" Opacity="0" HorizontalAlignment="Center" VerticalAlignment="Bottom" Margin="0,15,0,10" UseAnimation="False" HasMouseAnimation="True"`（:39-41）——**默认 `Opacity="0"`，靠 `HasMouseAnimation` 悬停才显形**，这是"工具栏浮层"的实现方式。内含 `StackPanel Margin="0,6,0,6"` > 横排 `StackPanel x:Name="OperationsContainer" Orientation="Horizontal" Margin="10,8,10,8"`（:43）四个操作控件 + 一个滑块行 Grid（:68-79）

**操作栏控件**（:45-78）：
```xml
<local:MyCheckBox x:Name="CheckAutoScroll" Margin="5,0,5,0" Text="{DynamicResource LogPage.Action.Scroll}" Checked="True" />
<local:MyIconTextButton x:Name="BtnOperationExport" Margin="5,0,0,0" Text="..." Click="BtnOperationExport_Click" LogoScale="1" SvgIcon="lucide/save" />
<local:MyIconTextButton x:Name="BtnOperationClear" ... LogoScale="1.1" SvgIcon="lucide/trash-2" />
<local:MyIconTextButton x:Name="BtnOperationKill" ... LogoScale="0.85" SvgIcon="lucide/x" />
<local:MyIconTextButton x:Name="BtnOperationExportStackDump" ... LogoScale="0.85" SvgIcon="lucide/package" />
...
<local:MySlider x:Name="SliderMaxLog" Grid.Column="1" HorizontalAlignment="Stretch" Change="SliderMaxLog_ValueChanged"
                Tag="SystemMaxLog" MaxValue="29" Value="13" ToolTip="..." />
```

**标题行（五级计数器）在 cs 里拼**（PageLogRight.xaml.cs:27-55）：`PanLogCard.Inlines` 依次加 标题 Run、" | "、Debug/Info/Warn/Error/Fatal 五个 Run，颜色从 `Application.Current.Resources["ColorBrushDebug" / "ColorBrushInfo" / "ColorBrushWarn" / "ColorBrushError" / "ColorBrushFatal"]` 取（Info 根据 `ThemeManager.IsDarkMode` 选 `ColorBrushInfoDark`）。

**动画**（cs 侧）：
```csharp
private void PageLogRight_Loaded(object sender, RoutedEventArgs e)
{
    ModAnimation.AniControlEnabled += 1;   // 进入页面时临时关动画
    Reload();
    ModAnimation.AniControlEnabled -= 1;
}
```
（PageLogRight.xaml.cs:57-62）——**`AniControlEnabled` 计数器是"本次装载不要播动画"的标准手法**（引用计数式开关）。

**导航**：`Reload()` 开头若 `currentLog is null || currentUuid <= 0 || shownLogs.Count == 0` → `ModMain.frmMain.PageChange(ModMain.frmMain.pageCurrent)`（:67-72）切走；`OnLogOutput` 里 `CheckAutoScroll.Checked == true` 时 `PanBack.ScrollToBottom()`（:118）。

**尺寸清单**：PanLogCard Margin 16,16,16,100；其内 MyScrollViewer Margin 12,40,12,20；RichTextBox FontSize 14 Consolas；CardOperation Margin 0,15,0,10 Opacity 0；内 StackPanel Margin 0,6,0,6；按钮行 Margin 10,8,10,8；MyCheckBox Margin 5,0,5,0；按钮们 Margin 5,0,0,0；滑块行 Grid Margin 12,0,12,4、标签 Margin 0,0,25,0；SliderMaxLog MaxValue 29 Value 13。

**一句话（合并）**：左栏是 MyScrollViewer+StackPanel 的 RadioBox 式游戏实例列表（Height 40、右侧带 trash 图标按钮、无右键菜单、无动画），右栏是 Consolas 14px 的只读虚拟化 RichTextBox 日志流 + 底部 `Opacity=0` 悬停浮现的操作卡片（复选框/四个图标文字按钮/日志行数滑块 0-29）。

---

### 4. PageSpeedLeft + PageSpeedRight（任务管理器/下载速度页）

#### PageSpeedLeft（左栏：四项指标仪表盘）
**布局骨架**（PageSpeedLeft.xaml，64 行）：
- 根 `MyPageLeft`，`d:DesignHeight="450" Width="200" HorizontalAlignment="Left"`（:8）——**唯一显式给 Width 的左页**
- `Grid.Resources` 里定义 `x:Key="Split"` 的分隔线样式（:11-26）：
```xml
<Style TargetType="TextBlock" x:Key="Split">
    <Setter Property="UseLayoutRounding" Value="True" />
    <Setter Property="SnapsToDevicePixels" Value="True" />
    <Setter Property="Height" Value="2" />
    <Setter Property="Margin" Value="25,7" />
    <Setter Property="Background">
        <Setter.Value>
            <LinearGradientBrush EndPoint="1,0.5" StartPoint="0,0.5">
                <GradientStop Color="{DynamicResource ColorObjectBg1}" Offset="0" />
                <GradientStop Color="{DynamicResource ColorObject3}" Offset="0.02" />
                <GradientStop Color="{DynamicResource ColorObject3}" Offset="0.98" />
                <GradientStop Color="{DynamicResource ColorObjectBg1}" Offset="1" />
            </LinearGradientBrush>
        </Setter.Value>
    </Setter>
</Style>
```
（两端 0/1 透明、0.02/0.98 实色的横向渐变 2px 分隔线——抄分隔线直接抄这段。）
- **17 行 RowDefinitions**（:29-47）：`1* / Auto / Auto / Auto / 0.6* / Auto / Auto / Auto / 0.6* / Auto / Auto / Auto / 0.6* / Auto / Auto / Auto / 1*`
- 内容：四组"标题 FontSize 14 + Split 分隔线 + 数值 FontSize 20"，Grid.Row 1-15 交替（:48-63）：`LabProgress`（"00.00 %"）、`LabSpeed`（"0 B/s"）、`LabFile`、`LabThread`

**cs 侧行折叠**（PageSpeedLeft.xaml.cs:43-49）：非调试模式把 Row 12-15 的 Height 全设成 `GridLength(0d)`，隐藏"剩余线程数"一栏：
```csharp
if (!ModBase.modeDebug)
{
    RowDefinitions[12].Height = new GridLength(0d);
    RowDefinitions[13].Height = new GridLength(0d);
    RowDefinitions[14].Height = new GridLength(0d);
    RowDefinitions[15].Height = new GridLength(0d);
}
```

**返回主页（重要）**：`TryReturnToHome()`（:407-411）+ `Page_Loaded` 一进来就调（:31）：
```csharp
private void TryReturnToHome()
{
    if (ModMain.frmSpeedRight.PanMain.Children.Count == 0 &&
        ModMain.frmMain.pageCurrent == FormMain.PageType.TaskManager) ModMain.frmMain.PageBack();
}
```
取消按钮点击里也调（:347-360）：
```csharp
cancel.Click += (sender, e) =>
{
    ModAnimation.AniDispose((MyIconButton)sender, false);
    ModAnimation.AniDispose(card, true, _ =>
    {
        if (ModMain.frmSpeedRight.PanMain.Children.Count == 0 &&
            ModMain.frmMain.pageCurrent == FormMain.PageType.TaskManager)
            ModMain.frmMain.PageBack();
    });
    rightCards.Remove(loader.name);
    ModLoader.loaderTaskbar.Remove(loader);
    ModBase.RunInThread(() => loader.Abort());
};
```
（**动画式退场 + 回调里 PageBack** = "任务清空自动返回" 模式。）

**动画**（cs 侧）：
- `ModAnimation.AniDispose((MyCard)card.Parent, true, _ => TryReturnToHome())`（:167）——任务完成时卡片播退场动画再返回主页
- `ModAnimation.AniDispose((MyIconButton)sender, false)` + `AniDispose(card, true, ...)`（:349-350）
- XAML 无动画。

**列表项 UI（任务卡片，XAML 字符串拼装）**（:274-321）：**本页的卡片不是 XAML 声明的，而是 cs 里拼 XAML 字符串再 `ModBase.GetObjectFromXML(cardXAML)` 解析**：
```csharp
var cardXAML = $@"
    <local:MyCard xmlns=""..."" Tag=""{loader.Progress + (double)loader.State}"" Title=""{ModBase.EscapeXML(loader.name)}"" Margin=""0,0,0,15"">
        <Grid Margin=""14,40,15,10"">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width=""50""/>
                <ColumnDefinition/>
            </Grid.ColumnDefinitions>
            <Grid.RowDefinitions>";
foreach (var SubTask in loaderList)
    cardXAML += "<RowDefinition Height=\"26\"/>";
```
即 `MyCard Title=任务名 Margin 0,0,0,15` > `Grid Margin 14,40,15,10`，两列（50 + 剩余），每子任务一行 `Height="26"`：左列是状态图标/百分比（等待=三点 Path Width 18 Height 6 Margin 0,7,0,0；进行中=百分比 TextBlock；完成=对勾 Path Height 16 Width 15 Margin 0,3,0,0；失败=X Path 15x15 Margin 0,1,0,0），右列是子任务名 TextBlock。取消按钮再单独 new（:339-345）：`MyIconButton { SvgIcon = "lucide/x", Height = 25d, Width = 25d, Margin = new Thickness(0d, 10d, 10d, 0d), LogoScale = 1.1d, HorizontalAlignment = Right, VerticalAlignment = Top }`。
卡片插入位置：`PanMain.Children.Insert(0, card)`（:335，新卡片插最上）。

**尺寸清单**：MyPageLeft Width 200；17 行 RowDefinition（1*/Auto×3/0.6* 交替×4/1*）；Split 分隔线 Height 2 Margin 25,7；组标题 FontSize 14（ColorBrush3）；数值 FontSize 20；卡片 Grid Margin 14,40,15,10；子任务行高 26；图标 18/6、15、16/15；取消按钮 25x25 Margin 0,10,10,0 LogoScale 1.1。

#### PageSpeedRight（右栏：任务卡片宿主）
**布局骨架**（PageSpeedRight.xaml，12 行，全文件最短）：
```xml
<local:MyPageRight ... PanScroll="{Binding ElementName="PanBack}">
    <local:MyScrollViewer VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled" x:Name="PanBack">
        <StackPanel x:Name="PanMain" Margin="25,25,25,10" Grid.IsSharedSizeScope="True" />
    </local:MyScrollViewer>
</local:MyPageRight>
```
cs（15 行）只有 `Loaded += (_, _) => Init();` 里 `PanBack.ScrollToHome();`（:8-14）。

**`Grid.IsSharedSizeScope="True"`** 在 SpeedRight/SelectRight/ToolsTest 的 PanMain 上都出现——配合卡片内 `SharedSizeGroup` 使用（ToolsTest 里有 `SharedSizeGroup="Name"`）。

**一句话（合并）**：左栏是 200px 宽的 17 行垂直仪表盘（1*/0.6* 弹性空白 + 4 组"14px 标题/2px 渐变分隔线/20px 数值"），右栏是极简的 ScrollViewer+StackPanel（Margin 25,25,25,10），任务卡片由左栏 cs 拼 XAML 字符串动态生成（MyCard>Grid 双列行高 26），任务全部完成时 `AniDispose` 卡片后 `PageBack()` 自动返回主页。

---

### 5. PageSelectLeft + PageSelectRight（选择 Minecraft 文件夹与实例）

#### PageSelectLeft（左栏：文件夹列表 + 右键菜单 + 拖拽排序）
**布局骨架**（PageSelectLeft.xaml，20 行）：与 PageLogLeft **完全同构**——`MyPageLeft` + `AnimatedControl="{Binding ElementName=PanList}"` + `AdornerDecorator` > `Grid`（3 行 Auto/*/5）+ `MyScrollViewer DeltaMult="0.7" MaxWidth="300" MinWidth="250" Style="{StaticResource ScrollViewerFullMargin}"` > `StackPanel x:Name="PanList"`。

**列表项 UI**（PageSelectLeft.xaml.cs:47-292，全部 cs 动态构建）：
```csharp
// 文件夹列表标题
ModMain.frmSelectLeft.PanList.Children.Add(new TextBlock
{
    Text = Lang.Text("Select.Folder.ListTitle"),
    Margin = new Thickness(13, 18, 5, 4), Opacity = 0.6, FontSize = 12
});

for (var i = 0; i < ModFolder.mcFolderList.Count; i++)
{
    // 创建 ContextMenu（见下）
    var newItem = new MyListItem
    {
        IsScaleAnimationEnabled = false,
        Type = MyListItem.CheckType.RadioBox,
        MinPaddingRight = 30,
        Title = folder.Name,
        Info = folder.Location,
        Height = 40,
        ContextMenu = contMenu,
        Tag = folder
    };
    newItem.Changed += (a, b) => ModMain.frmSelectLeft.Folder_Change((MyListItem)a, b);
    // 拖拽
    newItem.AllowDrop = true;
    newItem.MouseMove += ModMain.frmSelectLeft.Item_MouseMove;
    newItem.DragEnter += ...; newItem.DragOver += ...; newItem.DragLeave += ...; newItem.Drop += ...;
    // 图标按钮（齿轮 → 打开右键菜单）
    var newIconButton = new MyIconButton { SvgIcon = "lucide/settings", LogoScale = 1.1 };
    newIconButton.Click += (_, _) =>
    {
        contMenu.PlacementTarget = newItem;
        contMenu.IsOpen = true;
    };
    newItem.Buttons = [newIconButton];
    ModMain.frmSelectLeft.PanList.Children.Add(newItem);
}
```
**注意：PCL2 的"右键菜单"其实是点齿轮按钮弹 ContextMenu**（`contMenu.PlacementTarget = newItem; contMenu.IsOpen = true;`，:199-200），ContextMenu 本身按 folder.type 分三种组合（:101-156）：
```csharp
void AddMenuItem(string name, string header, string svgIcon = null, Thickness? padding = null,
    RoutedEventHandler clickHandler = null)
{
    var item = new MyMenuItem
    {
        Name = name, Header = header, SvgIcon = svgIcon, Padding = padding ?? new Thickness(0)
    };
    if (clickHandler is not null) item.Click += clickHandler;
    contMenu.Items.Add(item);
}
const string iconRestore = "lucide/rotate-ccw";
const string iconRename = "lucide/pencil";
const string iconMoveup = "lucide/move-up";
// ... lucide/move-down, lucide/folder-open, lucide/refresh-cw, lucide/trash-2, lucide/list-x
```
- `Original`：重命名/上移/下移/打开/刷新/删除（首个文件夹且是默认 .minecraft 时文案改"清理"）
- `RenamedOriginal`：还原名称/重命名/上移/下移/打开/刷新/删除
- `Custom`：重命名/上移/下移/打开/刷新/从列表移除/删除
- 首项隐藏上移、末项隐藏下移（:163-166）

列表底部三个固定项（:218-265，`Type = Clickable`、Height 34、SvgIcon 分别 `lucide/folder-plus` / `lucide/folder-input` / `lucide/package-plus`，`ToolTipService.SetPlacement(item, PlacementMode.Right)`），外加一个 `Height=10` 的纯占位 FrameworkElement（:265）。

**拖拽排序**（:741-898）：`DragDrop.DoDragDrop(item, item.Tag, DragDropEffects.Move)`；DragEnter 时 `item.Opacity = 0.7d`、DragLeave/Drop 时还原 1.0；Drop 里重排 `mcFolderList` 后 `UpdateFolderOrder()` → `States.Game.Folders` 持久化 + `McFolderListUI()` 重建。

**导航**：`Folder_Change`（:722-739）切换文件夹并 `LoaderFolderRun` 刷新实例列表；本页无 PageBack。

**动画**：无（`IsScaleAnimationEnabled = false`）。

**尺寸清单**：同 PageLogLeft（Auto/*/5 行；SV MaxWidth 300 MinWidth 250 DeltaMult 0.7）；标题 Margin 13,18,5,4 Opacity 0.6 FontSize 12；MyListItem Height 40 MinPaddingRight 30；齿轮按钮 LogoScale 1.1；底部 Clickable 项 Height 34 LogoScale 0.9/默认；占位 Height 10。

#### PageSelectRight（右栏：实例卡片列表 + 搜索 + 空态）
**布局骨架**（PageSelectRight.xaml，56 行）：
- 根 `MyPageRight`，`PanScroll="{Binding ElementName=PanBack}"`（:7）
- `Grid` > `Grid x:Name="PanAllBack"`（:9）2 行：`Auto / *`（:11-13）
- 行 0：`local:MySearchBox x:Name="PanVerSearchBox" Margin="25,15,25,12" VerticalAlignment="Top" Grid.Row="0"`（:14-15）
- 行 1：`MyScrollViewer VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled" x:Name="PanBack" Grid.Row="1"`（:16-17）> `StackPanel Name="PanMain" Margin="25,2,25,10" Grid.IsSharedSizeScope="True"`（:18）
- 行 1 还叠了两个空态卡片（与 PanBack 同 Grid.Row=1，靠 Visibility 切换）：
  - `PanEmpty`（:20-36）：`MyCard Margin="40" UseAnimation="False"`，内 `StackPanel Margin="20,17"`：标题 TextBlock `FontSize="19" Margin="0,0,0,9"`、`Rectangle Height="2" Fill=ColorBrush3`、内容 `Margin="10,15,10,5"`、`MyButton Height="35" MinWidth="140" Padding="13,0" Margin="0,10,0,0" ColorType="Highlight"`
  - `PanEmptySearch`（:37-47）：同构但无按钮
- `PanLoad`（:49-54）：`MyCard Margin="40"` + `MyLoading Margin="20,20,20,17"`

**实例卡片 + 列表项 UI**（PageSelectRight.xaml.cs:126-373，cs 动态构建）：
```csharp
var newCard = new MyCard { Title = cardTitle, Margin = new Thickness(0d, 0d, 0d, 15d) };
var newStack = new StackPanel
{
    Margin = new Thickness(20d, MyCard.SwapedHeight, 18d, 0d),
    VerticalAlignment = VerticalAlignment.Top, RenderTransform = new TranslateTransform(0d, 0d),
    Tag = filteredInstances
};
newCard.Children.Add(newStack);
newCard.SwapControl = newStack;
PanMain.Children.Add(newCard);
```
**`newCard.SwapControl = newStack` + StackPanel 预置 `TranslateTransform`**——这是 MyCard 折叠/展开动画的接线方式（展开动画由 MyCard 内部驱动这个 RenderTransform）。`Rubbish/Error/Fool` 卡默认折叠（`IsSwapped = true` + `InstallMethod = PutMethod`），其它走 `MyCard.StackInstall(ref newStack, PutMethod)`（:278-288）；**只有一个卡片时强制展开**（:292-293）。

实例行（:377-422）：
```csharp
var newItem = new MyListItem
{
    Title = mcInstance.Name, Info = mcInstance.Desc, Height = 42d, Tag = mcInstance, SnapsToDevicePixels = true,
    Type = MyListItem.CheckType.Clickable
};
// tags: VanillaName + "Forge x.x" / "NeoForge ..." / "Fabric ..." / "OptiFine ..." 等组合
newItem.Tags = tags;
newItem.Logo = mcInstance.Logo;   // 兜底: "pack://application:,,,/images/Blocks/RedstoneBlock.png"
newItem.ContentHandler = McVersionListContent;
```
行内按钮（:424-499，`ContentHandler` 懒加载回调里 new）：收藏（`lucide/heart` / `heart-filled`，LogoScale 1.1）、打开文件夹（`folder-open`）、删除（`trash-2`）、设置（`settings`，错误实例改 `folder-open`）。**每个按钮都设三件套**：
```csharp
ToolTipService.SetPlacement(btnStar, PlacementMode.Center);
ToolTipService.SetVerticalOffset(btnStar, 30d);
ToolTipService.SetHorizontalOffset(btnStar, 2d);
```
行按钮集合 `sender.Buttons = new[] { btnStar, btnOpenFolder, btnDel, btnCont }`（:486/497）；右键（`MouseRightButtonUp`）= 打开实例设置页（:481-485）。

**搜索防抖**（:22-97）：`normalDelay = 75` / `quickDelay = 50` 两种 DispatcherTimer 间隔；输入时记录 `lastInputTime`，Tick 里判断 elapsed >= currentDelay 才 `Dispatcher.BeginInvoke(McInstanceListUI)`。

**空态/搜索无结果切换矩阵**（:296-363）：四种组合分别显隐 PanEmpty / PanEmptySearch / PanBack / PanVerSearchBox 并改文案（含 `showHidden` 模式）。

**导航**：
```csharp
public static void Item_Click(MyListItem sender, EventArgs e)
{
    var instance = (McInstance)sender.Tag;
    if (new McInstance(instance.PathInstance).Check())
    {
        ModInstanceList.McMcInstanceSelected = instance;
        States.Game.SelectedInstance = ...;
        ModMain.frmMain.PageBack();          // 选中实例 → 返回上一页
    }
    else { PageInstanceOverall.OpenVersionFolder(instance); }
}
```
（:506-521）**这是"选择后返回"的典型实现**。空态下载按钮 → `ModMain.frmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadInstall)`（:523-526）。行内设置按钮 → `PageInstanceLeft.McInstance = version; ModMain.frmMain.PageChange(FormMain.PageType.InstanceSetup);`（:478-479）。

**LoaderInit**（:110-115）：`PageLoaderInit(Load, PanLoad, PanAllBack, null, mcInstanceListLoader, a => McInstanceListUI(...), autoRun: false)`——**标准的"加载圈/内容/失败重试"三态接线**（Load 控件 + PanLoad 覆盖层 + PanAllBack 正文 + loader 回调）。

**动画**：无显式动画调用（`RenderTransform = new TranslateTransform(0d, 0d)` 是给 MyCard 内部动画用的占位）。

**尺寸清单**：PanVerSearchBox Margin 25,15,25,12；PanMain Margin 25,2,25,10；卡片 Margin 0,0,0,15、内 Stack Margin 20,MyCard.SwapedHeight,18,0；实例行 Height 42；空态卡片 Margin 40、内 Stack Margin 20,17、标题 FontSize 19 Margin 0,0,0,9、分割线 Height 2、内容 Margin 10,15,10,5、按钮 Height 35 MinWidth 140 Padding 13,0 Margin 0,10,0,0；加载圈 Margin 20,20,20,17；右键菜单一律无显式 Padding（`new Thickness(0)`，首项 `0,2,0,0`、末项 `0,0,0,2`）。

**一句话（合并）**：左栏与 LogLeft 逐字同构（RadioBox 列表 Height 40 + 齿轮按钮弹 ContextMenu 替代右键 + 底部三个 Height 34 可点击项 + 拖拽排序 Opacity 0.7 反馈），右栏是搜索框 + 卡片化实例列表（MyCard 标题带数量、折叠态接线 `SwapControl`、行 Height 42 带四枚图标按钮与三件套 ToolTip 偏移），点击实例 `PageBack()` 返回、空态按钮 `PageChange` 去下载页。

---

## B 组 · PageTools

### 6. PageToolsLeft（工具箱左栏：两个 RadioBox 入口 + 子页面切换器）

**布局骨架**（PageToolsLeft.xaml，50 行）：
- 根 `MyPageLeft`（:1-7）
- `StackPanel Orientation="Vertical" x:Name="PanItem" Margin="0,12,0,0"`（:8）
- 两组"分类标题 + MyListItem"：
```xml
<TextBlock Text="{DynamicResource Tools.Left.Multiplayer}" Margin="13,5,5,3" Opacity="0.6" FontSize="12"
           x:Name="TextGameLinkCategory" />
<local:MyListItem x:Name="ItemGameLink" IsScaleAnimationEnabled="False"
                  Type="RadioBox" Tag="1" Check="PageCheck"
                  MinPaddingRight="35" Height="36" VerticalAlignment="Top"
                  Title="{DynamicResource Tools.Left.Lobby}" LogoScale="0.85" SvgIcon="lucide/link-2">
    <local:MyListItem.Buttons>
        <x:Array Type="{x:Type local:MyIconButton}">
            <local:MyIconButton Tag="1" ToolTip="{DynamicResource Common.Action.Refresh}"
                                ToolTipService.Placement="Right" ToolTipService.InitialShowDelay="200"
                                ToolTipService.VerticalOffset="-1" LogoScale="0.85"
                                Click="Refresh" SvgIcon="lucide/refresh-cw" />
        </x:Array>
    </local:MyListItem.Buttons>
</local:MyListItem>
<TextBlock Text="{DynamicResource Tools.Left.Utilities}" Margin="13,5,5,3" Opacity="0.6" FontSize="12" />
<local:MyListItem x:Name="ItemTest" IsScaleAnimationEnabled="False" Type="RadioBox" Tag="3"
                  MinPaddingRight="35" Height="36" VerticalAlignment="Top"
                  Title="{DynamicResource Tools.Left.Utilities.Title}" Check="PageCheck"
                  LogoScale="0.9" SvgIcon="lucide/tool-case" />
```
**`MyListItem.Buttons` 用 `x:Array` 在 XAML 里声明**（:24-35）——cs 里动态 new 之外的另一种写法。`Check="PageCheck"` 事件 + `Tag="1"/"3"` 携带页面编号。

**页面切换动画（本组唯一真正的"页面切换动画"代码）**（PageToolsLeft.xaml.cs:143-165）：
```csharp
private static void PageChangeRun(MyPageRight target)
{
    ModAnimation.AniStop("FrmMain PageChangeRight"); // 停止主页面的右页面切换动画，防止它与本动画一起触发多次 PageOnEnter
    if (target.Parent is not null)
        target.SetValue(ContentPresenter.ContentProperty, null);
    ModMain.frmMain.pageRight = target;
    ((MyPageRight)ModMain.frmMain.PanMainRight.Child).PageOnExit();
    ModAnimation.AniStart(new[]
    {
        ModAnimation.AaCode(() =>
        {
            ((MyPageRight)ModMain.frmMain.PanMainRight.Child).PageOnForceExit();
            ModMain.frmMain.PanMainRight.Child = ModMain.frmMain.pageRight;
            ModMain.frmMain.pageRight.Opacity = 0d;
        }, 130),
        ModAnimation.AaCode(() =>
        {
            // 延迟触发页面通用动画，以使得在 Loaded 事件中加载的控件得以处理
            ModMain.frmMain.pageRight.Opacity = 1d;
            ModMain.frmMain.pageRight.PageOnEnter();
        }, 30, true)
    }, "PageLeft PageChange");
}
```
**动画数值**：两段 `AaCode`，第一段 **130ms**（旧页 `PageOnForceExit` + 换 Child + 新页 `Opacity = 0`），第二段 **30ms**（`Opacity = 1` + `PageOnEnter`，第三个参数 `true` = 在 UI 线程/延迟触发）。命名 `"PageLeft PageChange"` 供 `AniStop` 管理。**整个右页面切换 = 130ms 淡出 + 换容器 + 30ms 淡入 + PageOnEnter 钩子。** 这就是抄 PCL2 子页面切换要照搬的核心代码。

**切换入口与中介**（:72-141）：
```csharp
public FormMain.PageSubType pageID = FormMain.PageSubType.ToolsGameLink;

private void PageCheck(object senderRaw, ModBase.RouteEventArgs e)
{
    var sender = (MyListItem)senderRaw;
    if (sender.Tag is not null)
        PageChange((FormMain.PageSubType)ModBase.Val(sender.Tag));
}

public object PageGet(FormMain.PageSubType? id = null)
{
    var targetID = id ?? pageID;
    switch (id)
    {
        case FormMain.PageSubType.ToolsGameLink:
            if (ModMain.frmToolsGameLink is null) ModMain.frmToolsGameLink = new PageToolsGameLink();
            return ModMain.frmToolsGameLink;
        case FormMain.PageSubType.ToolsTest:
            if (ModMain.frmToolsGameLink is null) ModMain.frmToolsTest = new PageToolsTest();
            return ModMain.frmToolsTest;
        ...
    }
}

public void PageChange(FormMain.PageSubType id)
{
    if (pageID == id) return;
    ModAnimation.AniControlEnabled += 1;   // 切换期间关动画计数
    isPageSwitched = true;
    try { PageChangeRun((MyPageRight)PageGet(id)); pageID = id; }
    finally { ModAnimation.AniControlEnabled -= 1; }
}
```
**页面缓存**：`PageGet` 里 `if (frmToolsXxx is null) new`——子页面单例缓存在 `ModMain`，不重复构造。

**隐藏子页面机制**（:21-46）：`PageLinkLeft_Loaded` 按 `Config.Preference.Hide.ToolsGameLink / ToolsTest` 判断是否该页被隐藏；加载时 `PageSetupUI.HiddenRefresh()` 后选第一个未禁用项 `ItemGameLink.SetChecked(true, false, false)`（**模拟勾选触发 PageCheck，是 XAML 声明的 RadioBox 列表的自动选中方式**）。`isPageSwitched` 防止 Loaded 前切换导致的二次触发（:11、:37-38、:48-51）。

**Refresh**（:53-70）：点 ItemGameLink 的刷新按钮 → `new PageToolsGameLink()`（若为 null）+ `Reload()` + `ItemGameLink.Checked = true`。

**导航**：无 PageBack；隐式"返回"由主窗体的 RadioBox 选中状态承载。

**尺寸清单**：PanItem Margin 0,12,0,0；分类标题 Margin 13,5,5,3 Opacity 0.6 FontSize 12；两个 MyListItem Height 36 MinPaddingRight 35；图标 LogoScale 0.85（link-2）/ 0.9（tool-case）；刷新按钮 LogoScale 0.85 ToolTipService InitialShowDelay 200 VerticalOffset -1。

**一句话**：Vertical StackPanel 左栏（两组 12px 分类标题 + Height 36 RadioBox 项，XAML 里用 x:Array 声明按钮），核心是 `PageCheck`→`PageChange`→`PageChangeRun` 的子页面切换链：130ms 淡出换容器 + 30ms 淡入触发 `PageOnEnter`，子页面单例缓存于 ModMain。

---

### 7. PageToolsGameLink（联机大厅页：三态子页面 + 进度条动画）

**布局骨架**（PageToolsGameLink.xaml，357 行，本组最长 XAML）：
- 根 `MyPageRight`，`d:DesignWidth="800" d:DesignHeight="800"`（:8）
- 顶层 `Grid`（:9）内**两个并列根**：
  1. `Grid x:Name="PanLoad" Visibility="Collapsed"`（:10-67）：加载层
     - `MyCard x:Name="CardLoad" HorizontalAlignment="Center" VerticalAlignment="Center" MouseLeftButtonUp="CardLoad_MouseLeftButtonUp" SizeChanged="CardResized"`（:11-13）
     - 内 `Grid` 7 列 `30 / Auto / 25 / Auto / 1* / Auto / 20`（:15-23），5 行 `18 / Auto / Auto / 1* / 23`（:24-30）
     - `MyLoading`（Grid.Column=1, Row=1, RowSpan=3, Margin 0,0,0,-30）（:31-34）
     - `LabLoadTitle` FontSize 19（:35-39）、`LabLoadDesc` FontSize 14 LineHeight 19 MaxWidth 400 MaxHeight 220（:40-44）
     - `BtnLoadCancel`：`MyIconButton Height="28" Width="28" Theme="Black" Opacity="0.5" LogoScale="0.72" SvgIcon="lucide/x"`（:45-53）
     - **底部进度条**（:54-64）：
```xml
<Grid Height="12" VerticalAlignment="Bottom" Grid.ColumnSpan="100" Grid.RowSpan="100" Margin="0,0,0,-0.6">
    <Grid.ColumnDefinitions>
        <ColumnDefinition Width="0*" x:Name="ColumnProgressA" />
        <ColumnDefinition Width="1*" x:Name="ColumnProgressB" />
    </Grid.ColumnDefinitions>
    <Grid.Clip>
        <RectangleGeometry RadiusX="6" RadiusY="6" x:Name="RectProgressClip" />
    </Grid.Clip>
    <Rectangle Fill="{Binding Foreground, ElementName=Load}" VerticalAlignment="Bottom" Height="2" />
</Grid>
```
**进度条 = 两列 Grid（0* vs 1*）+ RectangleGeometry 裁剪 + 2px 底部 Rectangle**，`Grid.ColumnSpan="100" RowSpan="100"` 是跨整卡片的写法。
  2. `MyScrollViewer x:Name="PanContent"`（:68，**未显式设 ScrollBarVisibility**，本组唯一）
     - 内 `Grid Margin="10"`，3 行 `Auto / * / Auto`（:70-74）
     - 行 0：`MyHint x:Name="HintAnnounce" Margin="10" MinHeight="36" MaxHeight="64" Theme="Blue"`（:75-77）
     - 行 1：三个互斥子面板（Visibility 切换）：
       - `PanEula`（:78-101）：`MyCard Title=协议 Margin="10"` > `StackPanel Margin="20,40,18,18"`，含两个 `MyListItem Type="Clickable"` + `local:CustomEventService.EventType="OpenUrl"` + `Logo="pack://application:,,,/images/Blocks/Grass.png"`，底部 `MyButton ColorType="Highlight" HorizontalAlignment="Center" Padding="13,8" Margin="0,10,0,0"`
       - `PanSelect`（:102-186）：选择大厅
         - 顶右横排两个伪按钮卡片（:103-140）：`MyCard x:Name="BtnNatTest" Margin="12,0"` > 横 StackPanel（`Background="{StaticResource ColorBrushSemiTransparent}"` + `MouseLeftButtonUp`）> `svgIcon:SvgIcon Width="14" Icon="lucide/ethernet-port" Margin="12,0,7,0"` + TextBlock `Margin="0,0,12,0"`；BtnNatayarkUserName 同构（`lucide/user`）
         - `BtnSelectJoin`（:141-163）：`MyCard Title Margin="10"` > `StackPanel Margin="10,30,10,10"` > 说明 TextBlock（LineHeight 23 FontSize 14）+ `DockPanel Margin="10" Height="28"`：三个 `MyButton`（`DockPanel.Dock="Right" Width="50" Margin="10,0,0,0"`，Join 为 Highlight）+ `MyTextBox x:Name="TextJoinLobbyId" MaxLines="1"`
         - `BtnSelectCreate`（:165-185）：同构，`CanSwap="True"`；按钮 Width 50/50/80 + `MyComboBox x:Name="ComboWorldList" DropDownWidthSync="False"`
       - `PanFinish`（:218-353）：完成态，`Grid` 6 行 `Auto×5 + *`（:219-226）2 列 `Auto + *`（:227-230）
         - `HintEasyTierVersion`（MyHint Theme="Yellow" Margin 0,0,0,16）
         - `PanNetInfo`（:238-292）：`MyCard Title Margin="10" Grid.Row="2"` > `StackPanel Margin="10,35,10,10"`，内 4 个"伪按钮 StackPanel"（Margin 5、`Background=ColorBrushSemiTransparent`、`ToolTipService.Placement="MousePoint" VerticalOffset="-35"`），每个 = `Path Width="14" Stretch="Uniform" Fill=ColorBrushGray1 Margin="0,0,7,0"` + TextBlock `Margin="0,0,12,0"`（图标是内联 Path Data 矢量图）
         - 用户信息卡（:294-328）：横 StackPanel，含 `SplitLineBeforeUserType`——本组**唯一的 XAML RenderTransform**（:308-314）：
```xml
<TextBlock x:Name="SplitLineBeforeUserType" Text="|" Opacity="0.3" Margin="0,8.8,0,8"
           RenderTransformOrigin="0.5,0.5"
           Visibility="{Binding ElementName=LabConnectUserType,Path=Visibility}">
    <TextBlock.RenderTransform>
        <ScaleTransform ScaleX="1" ScaleY="2.75" CenterX="0.5" CenterY="0.5" />
    </TextBlock.RenderTransform>
</TextBlock>
```
（一个 "|" 字符用 ScaleTransform 2.75 拉长当竖分隔线。）
         - `PanOperation`（:330-346）：三个 `MyIconTextButton Margin="-2,1" HorizontalAlignment="Left"`（copy / copy / power）
         - `CardPlayerList`（:348-352）：`MyCard Title Margin="10" MinWidth="300" Grid.Row="1" Grid.RowSpan="4" Grid.Column="1"` > `StackPanel x:Name="StackPlayerList" Margin="5,35,6,8"`
     - 行 2：`PanFooter`（:187-217）页脚链接卡：`MyCard Margin="10"` > StackPanel（Opacity 0.75 Margin 8）> 两行横排 MyTextButton + "|" 分隔

**子页面状态机**（PageToolsGameLink.xaml.cs:985-1017）：
```csharp
public enum Subpages { PanEula, PanSelect, PanFinish }

public Subpages CurrentSubpage
{
    get => field;
    set
    {
        if (field == value) return;
        field = value;
        ModBase.Log("[Link] 子页面更改为 " + ModBase.GetStringFromEnum(value));
        PageOnContentExit();
    }
} = States.Link.LinkEula ? Subpages.PanSelect : Subpages.PanEula;

private void PageLinkLobby_OnPageEnter()
{
    ModMain.frmToolsGameLink.PanEula.Visibility = CurrentSubpage == Subpages.PanEula ? Visibility.Visible : Visibility.Collapsed;
    ModMain.frmToolsGameLink.PanSelect.Visibility = CurrentSubpage == Subpages.PanSelect ? Visibility.Visible : Visibility.Collapsed;
    ModMain.frmToolsGameLink.PanFinish.Visibility = CurrentSubpage == Subpages.PanFinish ? Visibility.Visible : Visibility.Collapsed;
}
```
（`PageEnter += PageLinkLobby_OnPageEnter;` 在构造函数挂 :34；三态用 Visibility 互斥切换，**没有动画，纯切显隐**。）

**进度条动画（本组唯一的属性动画）**（:909-934）：
```csharp
private void UpdateProgress(double value = -1)
{
    if (value == -1) value = initLoader.Progress;
    var displayingProgress = ColumnProgressA.Width.Value;
    if (Math.Round(value - displayingProgress, 3) == 0d) return;
    if (displayingProgress > value)
    {
        ColumnProgressA.Width = new GridLength(value, GridUnitType.Star);
        ColumnProgressB.Width = new GridLength(1d - value, GridUnitType.Star);
        ModAnimation.AniStop("LobbyController Progress");
    }
    else
    {
        var newProgress = value == 1d ? 1d : (value - displayingProgress) * 0.2d + displayingProgress;
        ModAnimation.AniStart(
            new[]
            {
                ModAnimation.AaGridLengthWidth(ColumnProgressA, newProgress - ColumnProgressA.Width.Value, 300,
                    ease: new ModAnimation.AniEaseOutFluent()),
                ModAnimation.AaGridLengthWidth(ColumnProgressB, 1d - newProgress - ColumnProgressB.Width.Value, 300,
                    ease: new ModAnimation.AniEaseOutFluent())
            }, "LobbyController Progress");
    }
}
```
**动画数值**：`AaGridLengthWidth` 对两列各 **duration 300ms + `AniEaseOutFluent` 缓动**；目标值取 `(目标-当前)*0.2+当前`（**只追 20% 的差值，做出惯性减速的平滑进度条**）；倒退（新值 < 当前）不播动画直接赋值并 `AniStop`。`CardResized`（:936-939）里 `RectProgressClip.Rect = new Rect(0d, 0d, CardLoad.ActualWidth, 12d)` 同步裁剪矩形。

**玩家列表项**（:537-553）：
```csharp
var newItem = new MyListItem
{
    Title = info.Name,
    Info = details,
    Type = MyListItem.CheckType.Clickable,
    Tag = info
};
newItem.Click += onClick;
```
（房主行 Info 拼接 `Tools.GameLink.Player.Details` 含"房主"标签；点击弹 `MyMsgBox` 显示玩家信息。）

**公告轮播**（:302-362）：`while (!globalCancelToken.IsCancellationRequested)` 循环，`Task.Delay(10000, waiterCancelToken)` 10 秒一切换；Important→Red / Warning→Yellow / 其它→Blue 改 `HintAnnounce.Theme` 与 Text；集合变更时 `waiterCts.Cancel()` 立即跳到新公告。

**导航**：本页无 PageBack/返回按钮；`CurrentSubpage` 在 Eula/Select/Finish 间切换；`PageLinkLobby_OnPageEnter` 是**页面进入时同步子面板显隐**的钩子（从 PageToolsLeft 的 `PageOnEnter` 链触发）。

**尺寸清单**：PanLoad Grid 7 列（30/Auto/25/Auto/1*/Auto/20）5 行（18/Auto/Auto/1*/23）；LabLoadTitle FontSize 19 Margin 0,0,25,1；LabLoadDesc FontSize 14 LineHeight 19 MaxWidth 400 MaxHeight 220 Margin 0,5,10,-5；取消按钮 28x28 LogoScale 0.72 Opacity 0.5；进度条 Grid Height 12、Rectangle Height 2、RadiusX/Y 6、Margin 0,0,0,-0.6；PanContent Grid Margin 10；MyHint Margin 10 MinHeight 36 MaxHeight 64；Eula 卡内 Stack Margin 20,40,18,18、按钮 Padding 13,8 Margin 0,10,0,0；BtnNatTest Margin 12,0、SvgIcon Width 14 Margin 12,0,7,0、TextBlock Margin 0,0,12,0；BtnSelectJoin/Create Stack Margin 10,30,10,10、说明 LineHeight 23 FontSize 14 Margin 10,10,10,-2、DockPanel Margin 10 Height 28、按钮 Width 50/50/80 Margin 10,0,0,0；PanNetInfo Stack Margin 10,35,10,10、伪按钮 Margin 5、Path Width 14（UserType 的 13x13）Margin 12,0,7,0、TextBlock Margin 0,0,12,0；分隔线 Opacity 0.3 Margin 0,8.8,0,8 ScaleY 2.75；PanOperation Stack Margin 10,35,10,10、按钮 Margin -2,1；CardPlayerList MinWidth 300、Stack Margin 5,35,6,8；PanFooter Stack Opacity 0.75 Margin 8、行 Margin 15,6。

**一句话**：最复杂的一页——双根（加载层 + 滚动内容层）三态子页面（Eula/Select/Finish 纯 Visibility 切换），加载卡片用 7 列 5 行 Grid + 双列 Grid 进度条（300ms AniEaseOutFluent + 20% 追差平滑算法），内容用大量"卡片套横排 StackPanel 伪按钮 + 内联 Path 矢量图标 + MousePoint ToolTip"的组合。

---

### 8. PageToolsTest（实用工具页：表单卡片集合）

**布局骨架**（PageToolsTest.xaml，235 行）：
- 根 `MyPageRight`，`PanScroll="{Binding ElementName=PanBack}"`（:7）
- `MyScrollViewer VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled" x:Name="PanBack"`（:8）
- `StackPanel x:Name="PanMain" Margin="25,10" Grid.IsSharedSizeScope="True"`（:9），内 6 张 `MyCard` 纵向排列：
  1. **测试工具卡**（:10-27）：`Margin="0,15" Title=...` > `WrapPanel Margin="25,40,21,5" ItemHeight="50"`，5 个 `MyButton`（MinWidth 120/100/100/120/120，`Margin="0,0,15,15"`，Crash 按钮 `ColorType="Red" Visibility="Collapsed"`）
  2. **自定义下载卡**（:28-97）：`Margin="0,0,0,15"` > `StackPanel Orientation="Vertical" Margin="25,40,25,20"` > 说明 TextBlock + 表单 Grid（3 列 Auto/*/Auto，4 行 Auto/Auto/Auto/star，:32-49）+ 按钮行 Grid（2 列，行高 35，:80-95）：
```xml
<local:MyButton x:Name="BtnDownloadStart" Grid.Column="0" Width="140"
                Text="..." ColorType="Highlight" Margin="0,0,15,0" HorizontalAlignment="Right" Click="..." />
<local:MyButton x:Name="BtnDownloadOpen" Grid.Column="1" Width="140"
                Text="..." Margin="0,0,15,0" HorizontalAlignment="Left" Click="..." />
```
  3. **皮肤保存卡**（:98-123）：`Margin="0,0,0,15"` > `StackPanel Margin="25,40,25,15"` > `Grid x:Name="PanSkinID" Margin="0,14,0,2"`（2 列 Auto `SharedSizeGroup="Name"` + star，2 行）+ 按钮行（行高 35，`SharedSizeGroup="Button"`）
  4. **服务器查询卡**（:124-126）：`Margin="0,0,0,15"` 直接塞 `local:MinecraftServerQuery Margin="15,40,15,15"`
  5. **成就生成卡**（:127-194）：`Margin="0,0,0,15" CanSwap="True" IsSwapped="True"`（**默认折叠**）> `StackPanel Margin="25,30,25,15"` > 表单 Grid（3 列，5 行）+ 预览图 `Image Width="320" Height="64" Stretch="Uniform" Visibility="Collapsed"`
  6. **头像生成卡**（:195-232）：`Margin="0,0,0,15" CanSwap="True" IsSwapped="True"` > `StackPanel Orientation="Vertical" Margin="25,40,25,20"` > 尺寸行（`MyComboBox Height="26" SelectedIndex="0"`，64x64/96x96/128x128）+ 按钮行（4 列 `* / Auto / Auto / *`，两按钮 Width 140 Height 35）+ 预览 `Border Padding="10" Visibility="Collapsed"` > `Grid Width="80" Height="80"` 双层 Image（`ImgFace` / `ImgHair`，`RenderOptions.BitmapScalingMode="NearestNeighbor"`）

**表单模式（值得抄）**：
```xml
<local:MyTextBox x:Name="TextDownloadUrl" ...>
    <local:MyTextBox.ValidateRules>
        <val:HttpAndUncValidator />
    </local:MyTextBox.ValidateRules>
</local:MyTextBox>
```
`xmlns:val="https://ce.pclc.cc/core/utils/validate"`（:5），验证器有 `HttpAndUncValidator` / `FolderPathValidator` / `FileNameValidator` / `RegexValidator Pattern="^[a-z0-9_]+$"` / `NullOrEmptyValidator` / `IntValidator(65535,1024)`（cs:745）；按钮启用状态统一由 `StartButtonRefresh()` 检查各 `ValidateResult` 字符串（:61-76）。

**cs 逻辑**（761 行）：`StartCustomDownload`（:118-171，建 `LoaderDownload` / `LoaderDownloadUnc` + `LoaderTaskbarAdd` + `BtnExtraDownload.Ribble()`）、`RubbishClear`（:186-300，清理垃圾后 `Process.Start` 重启 + `FormMain.EndProgramForce()`）、`Jrrp`（今日人品，DJB2Hash 日期+LauncherId 生成种子）、成就预览/保存（`LoadImageAsync` / `DownloadImageToLocalAsync`）、头像生成（`GenerateHeadFromSkin`，`InterpolationMode.NearestNeighbor` 像素级绘制 8x8 脸/头发层）。

**动画**：无。
**导航**：无 PageBack（只有 `#if DEBUG` 下显示崩溃按钮，:40-42）。

**尺寸清单**：PanMain Margin 25,10；卡片 Margin 0,15 / 0,0,0,15；WrapPanel Margin 25,40,21,5 ItemHeight 50；按钮 MinWidth 100-120 Margin 0,0,15,15；表单卡 Stack Margin 25,40,25,20 / 25,40,25,15 / 25,30,25,15；表单标签 TextBlock Margin 0,0,25,0；输入框 Margin 0,10（部分）；操作按钮 Width 140 Height 35 Margin 0,0,15,0；MyComboBox Height 26；预览图 320x64；头像预览 Grid 80x80、Border Padding 10；SkinID Grid Margin 0,14,0,2、按钮行 Margin 0,14,0,0。

**一句话**：6 张纵向 MyCard 组成的工具表单页（WrapPanel 按钮组 / 三列表单 Grid / 默认折叠的 CanSwap 卡片 / 双层 Image 像素头像预览），表单全靠 MyTextBox+ValidateRules 验证器链驱动按钮启用态，零动画零导航。

---

## 交叉汇总（给抄代码的人按主题索引）

### A. 页面切换动画（本组仅 2 处真实动画调用）
| 位置 | 代码 | 数值 |
|---|---|---|
| PageToolsLeft.xaml.cs:150-164 | `ModAnimation.AniStart(new[]{ AaCode(...,130), AaCode(...,30,true) }, "PageLeft PageChange")` | 旧页淡出 130ms → 换 Child+Opacity=0 → 30ms 淡入并触发 `PageOnEnter` |
| PageToolsGameLink.xaml.cs:925-932 | `ModAnimation.AniStart(new[]{ AaGridLengthWidth(...,300, ease: AniEaseOutFluent()), ... }, "LobbyController Progress")` | 进度条 300ms，目标=(差值*0.2)+当前 |

动画相关支撑调用（非动画本体）：
- `ModAnimation.AniStop("FrmMain PageChangeRight")`（PageToolsLeft.xaml.cs:145）
- `ModAnimation.AniControlEnabled += 1 / -= 1`（PageLogRight.xaml.cs:59-61；PageToolsLeft.xaml.cs:122、139）
- `ModAnimation.AniDispose(card, true, _ => TryReturnToHome())`（PageSpeedLeft.xaml.cs:167、349-350）
- XAML 内唯一 RenderTransform：PageToolsGameLink.xaml:311-313（ScaleTransform ScaleY 2.75）
- 为 MyCard 内部动画预置的占位：PageSelectRight.xaml.cs:263 `RenderTransform = new TranslateTransform(0d, 0d)`

**Storyboard / PlaneProjection / DoubleAnimation / PowerEase / CubEase：本组 18 文件中 0 处。**

### B. 返回 / 导航
| 位置 | 代码 | 场景 |
|---|---|---|
| PageSpeedLeft.xaml.cs:407-410 | `TryReturnToHome()` → `ModMain.frmMain.PageBack()` | 任务全清时自动返回主页 |
| PageSpeedLeft.xaml.cs:354 | `ModMain.frmMain.PageBack()`（嵌在 AniDispose 回调里） | 取消最后一个任务 |
| PageSelectRight.xaml.cs:514 | `ModMain.frmMain.PageBack()` | 选中实例后返回 |
| PageLogLeft.xaml.cs:42 | `ModMain.frmMain.PageChange((FormMain.PageType)PageCurrentSub)` | 无日志实例时切走 |
| PageLogRight.xaml.cs:70 | `ModMain.frmMain.PageChange(ModMain.frmMain.pageCurrent)` | 无当前日志时切走 |
| PageSelectRight.xaml.cs:525 | `PageChange(PageType.Download, PageSubType.DownloadInstall)` | 空态"下载"按钮 |
| PageSelectRight.xaml.cs:479 | `PageChange(PageType.InstanceSetup)` | 实例设置按钮 |
| PageToolsLeft.xaml.cs:91-113 | `PageGet`（子页面单例工厂） | 联机/工具页懒构造 |
| PageHelpDetail.xaml.cs:67-68 | `ModMain.frmMain.PageNameRefresh()` | 动态标题刷新 |
| **PageArg 机制** | **本组 18 文件未出现** | 页面参数一律走构造函数注入（PageHelpDetail:16）或全局状态（`PageInstanceLeft.McInstance`、`ModMain.frmLogLeft`） |

### C. 列表行（MyListItem）规格统一表
| 页面 | Height | Type | MinPaddingRight | 按钮 | 右键菜单 |
|---|---|---|---|---|---|
| PageLogLeft | 40 | RadioBox | 30 | trash-2 (1.1) | 无 |
| PageSelectLeft | 40 | RadioBox | 30 | settings (1.1) → 弹 ContextMenu | 是（3 种组合，MyMenuItem） |
| PageSelectLeft 底部项 | 34 | Clickable | — | 无 | 无（ToolTip Right） |
| PageSelectRight 实例行 | 42 | Clickable | — | heart/folder-open/trash-2/settings (各 1.1) | MouseRightButtonUp 开设置 |
| PageToolsLeft | 36 | RadioBox | 35 | refresh-cw (0.85) XAML x:Array | 无 |
| PageToolsGameLink 玩家行 | 默认 | Clickable | — | 无 | 无 |

统一关闭缩放动画：`IsScaleAnimationEnabled = false`（LogLeft、SelectLeft、ToolsLeft 全部）。

### D. 重复出现的"标准边距"
- 右页面正文 StackPanel：`Margin="25,25,25,10"`（SpeedRight）或 `25,2,25,10`（SelectRight）或 `25,10`（ToolsTest）
- MyCard 标题占位：内容 StackPanel `Margin` 顶边恒为 `MyCard.SwapedHeight` 或硬编码 `40` / `35`（`25,40,...` / `10,30,...` / `10,35,10,10`），卡片间距 `Margin="0,0,0,15"`
- 左栏列表：`MyScrollViewer DeltaMult="0.7" MaxWidth="300" MinWidth="250" Style="ScrollViewerFullMargin"`，分类标题 `Margin 13,18,5,4 / 13,5,5,3` FontSize 12 Opacity 0.6
- 空态卡片：`MyCard Margin="40" UseAnimation="False"` + Stack `20,17` + 标题 FontSize 19 + `Rectangle Height=2` + 内容 `10,15,10,5` + 按钮 Height 35 MinWidth 140 Padding 13,0

### E. 11 页面一句话总览
1. **PageHomepageNewsView**：WaterfallPanel 瀑布流新闻卡片（MVVM 绑定）
2. **PageHelpDetail**：动态 XAML 注入的帮助详情壳（隐式样式三件套）
3. **PageLogLeft**：RadioBox 游戏实例列表（带 trash 按钮）
4. **PageLogRight**：Consolas 日志 RichTextBox + 悬停浮现操作浮层（Opacity 0）
5. **PageSpeedLeft**：200px 宽 17 行指标仪表盘（0.6* 弹性空白 + 2px 渐变分隔线）
6. **PageSpeedRight**：最简滚动列表宿主 + SharedSizeScope
7. **PageSelectLeft**：RadioBox 文件夹列表 + ContextMenu 三组合 + 拖拽排序
8. **PageSelectRight**：搜索防抖 + 卡片化实例列表 + 双空态切换
9. **PageToolsLeft**：双 RadioBox 左栏 + 130/30ms 子页面切换动画链
10. **PageToolsGameLink**：三态子页面（Eula/Select/Finish）+ 300ms 平滑进度条
11. **PageToolsTest**：六张 MyCard 表单集合（验证器链驱动）
