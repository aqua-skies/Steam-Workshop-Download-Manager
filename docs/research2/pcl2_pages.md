# PCL2 Pages 目录源码研究：页面布局、过渡动画与列表交互设计

> 源码路径：`C:\tmp\PCL2\PCL-Community_PCL2\Plain Craft Launcher 2\Pages\`
> 研究范围：Pages 目录下的全部 XAML 与代码后置（137 个文件，含 PageDownload / PageHomepage / PageInstance / PageLaunch / PageSetup / PageTools 六个子目录与根目录的公共页）。
> 本文每条结论均附 **文件名 + 行号 + 关键片段**，行号以源码实际行为准。

---

## 0. 总体架构结论

PCL2 的 UI 采用 **左导航 + 右内容** 的双栏页面架构，所有页面都继承自两个基类：

- `MyPageLeft`：左侧导航页，宽度受限（200–300px），承载 `MyListItem` 单选项。
- `MyPageRight`：右侧内容页，通过 `PanScroll` 附加属性把内部滚动容器注册给基类，使基类能在页面进入/退出时统一控制滚动位置与进入动画。

左侧导航的每一项是一个 `MyListItem`（`Type=RadioBox` 单选语义），右侧内容页承载真正的业务列表。整套界面**不使用 ListBox/ListView 的选择机制**，而是用 `StackPanel + 自绘列表项` 的方式手工构建列表（唯一例外是日志页的 `RichTextBox` 虚拟化）。这是 PCL2 列表设计最核心的决策：**放弃原生 ItemsControl 的数据绑定与虚拟化，换取对每一行交互（悬停、勾选、滑动多选、右键菜单、内嵌按钮）的完全控制**。

关键证据：

```xml
<!-- PageSelectLeft.xaml:1-20，左侧导航页骨架 -->
<local:MyPageLeft ... x:Class="PCL.PageSelectLeft"
    AnimatedControl="{Binding ElementName=PanList, Mode=OneWay}">
    <AdornerDecorator>
        <Grid>
            <Grid.RowDefinitions>
                <RowDefinition Height="Auto" />
                <RowDefinition />
                <RowDefinition Height="5" />
            </Grid.RowDefinitions>
            <local:MyScrollViewer DeltaMult="0.7" Grid.Row="1" MaxWidth="300" MinWidth="250"
                                  VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled"
                                  Style="{StaticResource ScrollViewerFullMargin}">
                <StackPanel x:Name="PanList" />
            </local:MyScrollViewer>
        </Grid>
    </AdornerDecorator>
</local:MyPageLeft>
```

- `PageSelectLeft.xaml:5` — `AnimatedControl` 绑定 `PanList`：告诉基类"进入页面时对哪个容器播放进入动画"。
- `PageSelectLeft.xaml:13-14` — `DeltaMult="0.7"`（滚轮速度调慢 30%）、`MaxWidth="300" MinWidth="250"`：左栏宽度约束。
- `PageSelectRight.xaml:7` — `PanScroll="{Binding ElementName=PanBack}"`：右页把内部 `MyScrollViewer` 注册给基类，使 `PanBack.ScrollToHome()` 能在 `Loaded` 时被调用（`PageSelectRight.xaml.cs:49`）。

---

## 1. 页面布局设计

### 1.1 左侧导航：分组单选列表

左侧导航有两种形态：**窄列文件夹/日志列表**（PageSelectLeft / PageLogLeft）与**分组功能导航**（PageInstanceLeft / PageDownloadLeft）。

#### 窄列形态（PageSelectLeft）

XAML 只是一个空壳（20 行），真正的列表项在代码后置中动态生成（`PageSelectLeft.xaml.cs:47-292` 的 `McFolderListUI()`）：

```csharp
// PageSelectLeft.xaml.cs:169-179，构建一个文件夹列表项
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
```

- `PageSelectLeft.xaml.cs:171` — `IsScaleAnimationEnabled = false`：左栏项禁用缩放动画（避免狭窄空间内的视觉抖动），与右栏项形成对照。
- `PageSelectLeft.xaml.cs:172` — `Type = MyListItem.CheckType.RadioBox`：单选语义，同组内只能勾选一个。
- `PageSelectLeft.xaml.cs:173` — `MinPaddingRight = 30`：给右侧的齿轮按钮预留点击区域。
- `PageSelectLeft.xaml.cs:61-67` — 分组标题用透明度 0.6、字号 12 的 `TextBlock`：

```csharp
// PageSelectLeft.xaml.cs:61-67
ModMain.frmSelectLeft.PanList.Children.Add(new TextBlock
{
    Text = Lang.Text("Select.Folder.ListTitle"),
    Margin = new Thickness(13, 18, 5, 4),
    Opacity = 0.6,
    FontSize = 12
});
```

底部固定三个操作项：新建文件夹（条件出现，`PageSelectLeft.xaml.cs:219-234`）、添加已有文件夹（237-248）、导入整合包（251-262），均以 `CheckType.Clickable`（纯点击无勾选态）+ `lucide/*` SVG 图标实现。

#### 分组功能导航形态（PageInstanceLeft / PageDownloadLeft）

`PageInstanceLeft.xaml` 是标准的分组单选导航，每个条目带一个右侧"刷新"图标按钮：

```xml
<!-- PageInstanceLeft.xaml:9-29，典型导航项 -->
<local:MyListItem x:Name="ItemOverall" IsScaleAnimationEnabled="False" Checked="True" Type="RadioBox"
                  Check="PageCheck"
                  Tag="0" MinPaddingRight="35" Height="36" VerticalAlignment="Top"
                  Title="{DynamicResource Instance.Left.Overview}"
                  SvgIcon="lucide/layout-dashboard" />
<!-- ... -->
<local:MyListItem x:Name="ItemSetup" ... Tag="1" ... Title="...Settings" SvgIcon="lucide/settings">
    <local:MyListItem.Buttons>
        <x:Array Type="{x:Type local:MyIconButton}">
            <local:MyIconButton Tag="1" ToolTip="{DynamicResource Common.Action.Initialize}"
                                ToolTipService.Placement="Right"
                                ToolTipService.InitialShowDelay="200" ToolTipService.VerticalOffset="-1"
                                Click="Reset"
                                SvgIcon="lucide/rotate-ccw" LogoScale="0.9" />
        </x:Array>
    </local:MyListItem.Buttons>
</local:MyListItem>
```

设计要点：

- `PageInstanceLeft.xaml:9` — 首项 `Checked="True"`：页面打开时默认选中"概览"。
- `PageInstanceLeft.xaml:11` — `Check="PageCheck"` + `Tag="0"`：勾选即触发页面切换，`Tag` 是子页面枚举值（`PageInstanceLeft.xaml.cs:195-198` 的 `PageCheck` 把 `Tag` 转成 `FormMain.PageSubType` 后调用 `PageChange`）。
- `PageInstanceLeft.xaml:20-27` — 每个导航项的 `Buttons` 数组内嵌一个 `MyIconButton`（刷新/重置），`ToolTipService.InitialShowDelay="200"` + `Placement="Right"`：工具提示在右侧 200ms 后出现，避免遮挡导航文字。
- `PageInstanceLeft.xaml:8` / `:61` — 分组标题 (`Opacity="0.6" FontSize="12"`)，例如"游戏"与"资源"两组。
- `PageInstanceLeft.xaml:1` — `AnimatedControl="{Binding ElementName=PanItem, ...}"`：进入动画作用于整个导航容器。

`PageDownloadLeft.xaml` 是同一模式的更大版本（287 行、17 个导航项、3 个分组），例如：

```xml
<!-- PageDownloadLeft.xaml:25-42，"社区资源"分组下的 Mod 项 -->
<TextBlock Text="{DynamicResource Download.Left.CommunityResources}" Margin="13,10,5,4" Opacity="0.6" FontSize="12" />
<local:MyListItem x:Name="ItemMod" Type="RadioBox" IsScaleAnimationEnabled="False" Tag="2"
                  Check="PageCheck" MinPaddingRight="35" Height="36" VerticalAlignment="Top"
                  Title="{DynamicResource Download.Left.Mod}" LogoScale="0.97" SvgIcon="lucide/puzzle">
    <local:MyListItem.Buttons>
        <x:Array Type="{x:Type local:MyIconButton}">
            <local:MyIconButton Tag="2" ToolTip="{DynamicResource Common.Action.Refresh}"
                                ToolTipService.Placement="Right" Click="RefreshButton_Click"
                                ToolTipService.InitialShowDelay="200" ToolTipService.VerticalOffset="-1"
                                LogoScale="0.85" SvgIcon="lucide/refresh-cw" />
        </x:Array>
    </local:MyListItem.Buttons>
</local:MyListItem>
```

`LogoScale`（0.81–1.15 不等，见 `PageDownloadLeft.xaml:80/96/161/194/273`）**按图标视觉重量逐个微调**，保证不同 SVG 图标在 36px 行高内看起来一样大——这是手工列表才有的精细度。

导航与内容页的对应关系由代码维护（懒加载单例模式）：

```csharp
// PageInstanceLeft.xaml.cs:201-285（节选），PageGet 懒加载子页面
case FormMain.PageSubType.VersionOverall:
{
    if (ModMain.frmInstanceOverall is null)
        ModMain.frmInstanceOverall = new PageInstanceOverall();
    return ModMain.frmInstanceOverall;
}
```

`PageDownloadLeft.xaml.cs:253-352` 的 `PageGet` 用同样模式管理 17 个下载子页。

### 1.2 右侧内容页：搜索框 + 卡片堆叠 + 多态空态

`PageSelectRight.xaml`（56 行）是右页布局的教科书案例：

```xml
<!-- PageSelectRight.xaml:8-55 -->
<Grid>
    <Grid x:Name="PanAllBack">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
        </Grid.RowDefinitions>
        <local:MySearchBox x:Name="PanVerSearchBox" Margin="25,15,25,12" VerticalAlignment="Top"
                            Grid.Row="0" ToolTip="..." />
        <local:MyScrollViewer ... x:Name="PanBack" Grid.Row="1">
            <StackPanel Name="PanMain" Margin="25,2,25,10" Grid.IsSharedSizeScope="True" />
        </local:MyScrollViewer>
        <local:MyCard HorizontalAlignment="Center" VerticalAlignment="Center" Margin="40" x:Name="PanEmpty"
                      UseAnimation="False" Grid.Row="1"> ... </local:MyCard>
        <local:MyCard ... x:Name="PanEmptySearch" UseAnimation="False" Grid.Row="1"> ... </local:MyCard>
    </Grid>
    <local:MyCard ... x:Name="PanLoad" Margin="40">
        <local:MyLoading Text="..." ... Click="Load_Click" IsHitTestVisible="False" AutoRun="False" />
    </local:MyCard>
</Grid>
```

布局要点：

- `PageSelectRight.xaml:14-15` — 搜索框固定在顶部（`Row="0" Auto`），列表在 `Row="1" *` 滚动：**搜索控件不随列表滚动**。
- `PageSelectRight.xaml:18` — `Grid.IsSharedSizeScope="True"`：卡片内所有列表项共享列宽（后面 `MyCompItem` 的 `SharedSizeGroup` 依赖此特性使版本号/下载量列对齐）。
- `PageSelectRight.xaml:20-21` / `:37-38` — 两个空态卡片 `PanEmpty`（完全无实例）与 `PanEmptySearch`（搜索无结果）**居中覆盖在列表位置上**，且 `UseAnimation="False"`（空态卡片本身不播卡片进入动画，避免与列表切换动画叠加）。
- `PageSelectRight.xaml:49-53` — 加载态 `PanLoad` 是最上层卡片，内含 `MyLoading`；`Load` 的 `Click="Load_Click"` 在加载失败时变成"点击重试"（`PageSelectRight.xaml.cs:117-122`：仅当 `State == Failed` 才强制重跑加载器）。

**四态切换**逻辑在 `PageSelectRight.xaml.cs:297-363`：

```csharp
// PageSelectRight.xaml.cs:297-303，完全无实例
if (!hasAnyResults)
{
    if (!originalHasInstances)
    {
        PanEmpty.Visibility = Visibility.Visible;
        PanBack.Visibility = Visibility.Collapsed;
```

共四种显示组合：空列表（`PanEmpty`）、搜索无结果（`PanEmptySearch` 且 `PanBack` 可见，`:347-352`）、隐藏模式空态（`:335-344`，隐藏实例开关下的特殊文案）、正常列表（`:358-363`）。每个分支还会单独控制搜索框可见性（`:295/326/348`）。

`PageInstanceCompResource.xaml`（137 行）是更复杂的右页：搜索框 + 管理按钮卡 + 筛选条 + 列表 + **底部悬浮多选操作栏**：

```xml
<!-- PageInstanceCompResource.xaml:12-13 -->
<StackPanel x:Name="PanMain" Margin="25,10,25,10" Grid.IsSharedSizeScope="True"> <!-- 若显示多选模块则为 92 -->
    <local:MySearchBox Margin="0,15" HintText="..." x:Name="SearchBox" />
```

- `:12` 的注释揭示了布局联动：显示底部多选栏时，列表底部需要预留 92px 间距（代码里是 `PanListBack.Margin = Thickness(0,0,0, selected ? 95 : 15)`，`PageInstanceCompResource.xaml.cs:862`）。
- `:35-58` — 列表卡片 `PanListBack` 内部有三层：筛选 `MyRadioButton` 横排（`:37-51`）、右侧排序按钮（`:52-56`）、真正 的 `PanList`（`:57`）。
- `:105-135` — 底部多选操作栏 `CardSelect`，含 7 个 `MyIconTextButton`（更新/启用/禁用/收藏/分享/删除/取消选择），默认 `Visibility="Collapsed" Opacity="0"`，带 `TranslateTransform Y="-10"`（`:107-109`）。

### 1.3 启动页：双态切换的 Grid 布局

`PageLaunchLeft.xaml`（157 行）是唯一非列表型的左页，它用**两个同尺寸 Grid 叠加**实现"输入态 ⇄ 启动中态"的整页切换：

```xml
<!-- PageLaunchLeft.xaml:9-52（输入态 PanInput） -->
<Grid Name="PanInput" RenderTransformOrigin="0.5,0.5">
    <Grid.RenderTransform>
        <ScaleTransform />
    </Grid.RenderTransform>
    <!-- 5 列：Auto | 20 | 1* | Auto | 10 -->
    <local:MyButton Grid.Row="3" Grid.Column="2" x:Name="BtnInstance" Height="35" ... IsEnabled="False" />
    <local:MyButton Grid.Row="3" Grid.Column="3" x:Name="BtnMore" Visibility="Collapsed" Height="35" ... />
    <Grid Grid.ColumnSpan="5" Grid.Row="1" ... x:Name="PanLogin" />   <!-- 登录子页面挂载点 -->
    <Grid Grid.ColumnSpan="5" Grid.Row="2" RenderTransformOrigin="0.5,0.5">
        <Grid.RenderTransform>
            <TransformGroup>
                <ScaleTransform x:Name="AprilScaleTrans" />
                <TranslateTransform x:Name="AprilPosTrans" />
            </TransformGroup>
        </Grid.RenderTransform>
        <local:MyButton x:Name="BtnLaunch" Height="54" ... ColorType="Highlight" Padding="30,0,30,15" IsEnabled="False" />
        <TextBlock x:Name="LabVersion" ... RenderTransformOrigin="0.5,-0.2">
            <TextBlock.RenderTransform>
                <ScaleTransform ScaleX="{Binding RealRenderTransform.ScaleX, ElementName=BtnLaunch, Mode=OneWay}"
                                ScaleY="{Binding RealRenderTransform.ScaleY, ElementName=BtnLaunch, Mode=OneWay}" />
            </TextBlock.RenderTransform>
        </TextBlock>
    </Grid>
</Grid>
```

- `PageLaunchLeft.xaml:24-26` — `PanInput` 带 `ScaleTransform`（初始值默认 1），供启动时放大消失动画使用。
- `PageLaunchLeft.xaml:33-39` — 启动按钮外层 Grid 有独立的 `ScaleTransform + TranslateTransform`（`AprilScaleTrans/AprilPosTrans`）：愚人节彩蛋用，平时复位为 0（`PageLaunchLeft.xaml.cs:70-71`）。
- `PageLaunchLeft.xaml:46-49` — `LabVersion` 的缩放**绑定到启动按钮的 `RealRenderTransform`**：按钮按压缩放时版本号跟着缩，保持视觉一体。

启动中态 `PanLaunching`（`:53-156`）默认隐藏：

```xml
<!-- PageLaunchLeft.xaml:53-56 -->
<Grid Name="PanLaunching" RenderTransformOrigin="0.5,0.5" Visibility="Collapsed" Opacity="0">
    <Grid.RenderTransform>
        <ScaleTransform ScaleX="0.8" ScaleY="0.8" />
    </Grid.RenderTransform>
```

进度条用两列 `Grid` + 渐变实现（`:83-97`）：

```xml
<!-- PageLaunchLeft.xaml:83-97 -->
<Grid Height="4" Margin="30,12,30,27" SnapsToDevicePixels="True">
    <Grid.ColumnDefinitions>
        <ColumnDefinition Name="ProgressLaunchingFinished" Width="69.28*" />
        <ColumnDefinition Name="ProgressLaunchingUnfinished" Width="30.72*" />
    </Grid.ColumnDefinitions>
    <Rectangle Grid.Column="0">
        <Rectangle.Fill>
            <LinearGradientBrush EndPoint="1,0" StartPoint="0,0">
                <GradientStop Color="{DynamicResource ColorObject4}" Offset="0" />
                <GradientStop Color="{DynamicResource ColorObject3}" Offset="0.6" />
            </LinearGradientBrush>
        </Rectangle.Fill>
    </Rectangle>
    <Rectangle Grid.Column="1" Fill="{DynamicResource ColorBrush6}" Opacity="0.6" />
</Grid>
```

进度动画通过**动画化两个 `ColumnDefinition.Width` 的 GridLength** 实现（`PageLaunchLeft.xaml.cs:452-460`），比动画 `Rectangle.Width` 更稳定（进度条边界即布局边界）：

```csharp
// PageLaunchLeft.xaml.cs:452-460
var animList = new List<ModAnimation.AniData>
{
    ModAnimation.AaGridLengthWidth(ProgressLaunchingFinished,
        showProgress - ProgressLaunchingFinished.Width.Value, 260,
        ease: new ModAnimation.AniEaseOutFluent()),
    ModAnimation.AaGridLengthWidth(ProgressLaunchingUnfinished,
        1d - showProgress - ProgressLaunchingUnfinished.Width.Value, 260,
        ease: new ModAnimation.AniEaseOutFluent())
};
```

进度信息区 `PanLaunchingInfo`（`:98-151`）是一个 5 列 4 行的表格：左列标签（`Opacity="0.5"` 弱化）+ 右列数值；`PanLaunchingHint`（`:130-150`）是"你知道吗"小贴士卡片，用 `CombinedGeometry GeometryCombineMode="Exclude"`（`:134-143`）在边框上挖出一个缺口给上方箭头——纯几何实现气泡指针。

### 1.4 下载社区资源页：表单卡片 + 分页栏

`PageComp.xaml`（146 行）把筛选表单做成卡片内嵌的 Grid：

```xml
<!-- PageComp.xaml:16-117（节选） -->
<local:MyCard Margin="0,0,0,15">
    <Grid Margin="7" HorizontalAlignment="Stretch">
        <Grid.ColumnDefinitions>
            <ColumnDefinition Width="Auto" /><ColumnDefinition Width="1.0*" />
            <ColumnDefinition Width="Auto" /><ColumnDefinition Width="1.3*" />
            <ColumnDefinition Width="Auto" /><ColumnDefinition Width="1.0*" />
            <ColumnDefinition Width="Auto" />
        </Grid.ColumnDefinitions>
        <Grid.RowDefinitions>
            <RowDefinition Height="28" /><RowDefinition Height="8" /><RowDefinition Height="28" />
        </Grid.RowDefinitions>
        <!-- 来源 / 标签 / 排序（第一行）；版本 / 加载器（第三行） -->
        <local:MyComboBox x:Name="ComboSearchSource" Grid.Row="0" Grid.Column="1"> ... </local:MyComboBox>
        <local:MyComboBox x:Name="ComboSearchTag" Grid.Column="3" MaxDropDownHeight="320" />
        ...
```

- `PageComp.xaml:17-26` — 标签-控件交替列（`Auto | 1.0* | Auto | 1.3* | Auto | 1.0* | Auto`），下拉框宽度随窗口弹性伸缩。
- `PageComp.xaml:37-41` — 来源下拉项的可见性直接绑到控件的布尔属性（`SupportCurseForge`/`SupportModrinth`），用 `BooleanToVisibilityConverter`（`:11`）：**不同资源类型支持的数据源不同，在 XAML 里声明式表达**。
- `PageComp.xaml:64` — 版本输入框 `IsEditable="True"`：可编辑下拉（自由输入版本号 + 预设）。
- `PageComp.xaml:126-138` — 分页栏 `CardPages`：首页/上一页/下一页三个 `MyIconButton` + 页码 `TextBlock`。
- `PageComp.xaml:123-125` — 结果卡片 `CardProjects` 显式 `UseAnimation="False"`：内容每次翻页都整体重建，卡片本身的进入动画被关掉，只保留列表项动画。

分页逻辑（`PageComp.xaml.cs:15-129`）：

```csharp
// PageComp.xaml.cs:15
public const int pageSize = 40;

// PageComp.xaml.cs:40-55，页码按钮的启用与视觉弱化
CardPages.Visibility = storage.results.Count > 40 || ... ? Visibility.Visible : Visibility.Collapsed;
LabPage.Text = Lang.Number(page + 1, "N0");
BtnPageFirst.IsEnabled = page > 1;
BtnPageFirst.Opacity = page > 1 ? 1d : 0.2d;
BtnPageLeft.IsEnabled = page > 0;
BtnPageLeft.Opacity = page > 0 ? 1d : 0.2d;
var isRightEnabled = storage.results.Count > pageSize * (page + 1) || ...;
BtnPageRight.IsEnabled = isRightEnabled;
BtnPageRight.Opacity = isRightEnabled ? 1d : 0.2d;
```

不可用按钮**同时禁用并降到 0.2 透明度**（而非隐藏），保持分页栏形状稳定。

翻页时先回顶再加载（`PageComp.xaml.cs:117-129`）：`CardPages.IsEnabled = false` 防止连点，`BackToTop()` 滚动，线程里 `Thread.Sleep(100)` 等回滚动画结束后再恢复按钮并启动加载器。

### 1.5 日志页：虚拟化 RichTextBox + 底部操作栏

```xml
<!-- PageLogRight.xaml:9-28 -->
<local:MyCard Margin="16,16,16,100" x:Name="PanLogCard">
    <local:MyScrollViewer Margin="12,40,12,20" ... x:Name="PanBack">
        <RichTextBox x:Name="PanLog" FontSize="14" FontFamily="Consolas"
                     IsReadOnly="True" BorderThickness="0" Background="Transparent"
                     VirtualizingPanel.IsVirtualizing="True"
                     VirtualizingPanel.VirtualizationMode="Recycling"
                     VirtualizingPanel.IsContainerVirtualizable="True"
                     VirtualizingPanel.IsVirtualizingWhenGrouping="True"
                     VirtualizingPanel.ScrollUnit="Pixel" />
    </local:MyScrollViewer>
</local:MyCard>
```

- `PageLogRight.xaml:9` — 卡片 `Margin="16,16,16,100"`：底部 100px 预留给悬浮操作栏。
- `PageLogRight.xaml:22-26` — 日志唯一的真虚拟化控件：`Recycling` 回收容器 + `ScrollUnit="Pixel"` 像素级滚动（文本行高非整数时必备）。
- `PageLogRight.xaml:39-81` — 底部操作栏 `CardOperation`（`HasMouseAnimation="True"`）：自动滚动复选框 + 导出/清空/杀进程/导出堆栈 + 日志上限滑块。
- `PageLogRight.xaml:75-78` — 滑块 `Tag="SystemMaxLog" MaxValue="29" Value="13"`，文案用分段函数（`PageLogRight.xaml.cs:80-92`：50–100 / 100–500 / 500–2000 / 无限）。

### 1.6 速度测试页：仪表盘式数据面板

`PageSpeedLeft.xaml`（64 行）用 17 行均分网格摆出五行"标题-分隔线-数值"：

```xml
<!-- PageSpeedLeft.xaml:48-63（节选） -->
<TextBlock Text="{DynamicResource Speed.Progress.Total}" Grid.Row="1" HorizontalAlignment="Center" FontSize="14"
           Foreground="{DynamicResource ColorBrush3}" />
<TextBlock Grid.Row="2" Style="{DynamicResource Split}" />
<TextBlock Text="00.00 %" Grid.Row="3" Name="LabProgress" HorizontalAlignment="Center" FontSize="20" />
```

分隔线是渐变线条样式（`PageSpeedLeft.xaml:11-26`）：两端淡出（`ColorObjectBg1`）中间亮色（`ColorObject3`），形成"发光分隔线"效果。

### 1.7 列表项控件布局

#### 本地资源项 MyLocalCompItem（mod/资源包/光影）

`MyLocalModItem.xaml`（113 行）是一个 6 列 4 行的 Grid，高 44：

```xml
<!-- MyLocalModItem.xaml:11-24 -->
<Grid.ColumnDefinitions>
    <ColumnDefinition Width="6" />      <!-- 勾选条预留 -->
    <ColumnDefinition Width="34" />     <!-- Logo -->
    <ColumnDefinition Width="7" />
    <ColumnDefinition Width="Auto" />   <!-- 标题/标签 -->
    <ColumnDefinition Width="1*" />     <!-- 详情 -->
    <ColumnDefinition x:Name="ColumnPaddingRight" Width="4" />  <!-- 悬停时给按钮组腾位 -->
</Grid.ColumnDefinitions>
<Grid.RowDefinitions>
    <RowDefinition Height="1*" /><RowDefinition Height="20" /><RowDefinition Height="18" /><RowDefinition Height="1*" />
</Grid.RowDefinitions>
```

- `MyLocalModItem.xaml:26-39` — 圆角 6px 的 `MyImage`，带 `FallbackSource`（无图标时显示占位图）。
- `MyLocalModItem.xaml:50-55` — 标题行内部再分 4 列（`ColumnTitle | ColumnSubtitle | 按钮 | ColumnExtend`），配合 `PanTitle_SizeChanged` 的三级压缩（见 §3.4）。
- 勾选条 `RectCheck`、背景 `RectBack`、按钮组 `buttonStack` **都在代码后置里动态创建**（`MyLocalModItem.xaml.cs:781-883`），XAML 里没有它们：

```csharp
// MyLocalModItem.xaml.cs:786-802，悬停背景（懒创建）
var rect = new Border
{
    Name = "RectBack",
    CornerRadius = new CornerRadius(3d),
    RenderTransform = new ScaleTransform(0.8d, 0.8d),
    RenderTransformOrigin = new Point(0.5d, 0.5d),
    BorderThickness = new Thickness(ModBase.GetWPFSize(1d)),
    SnapsToDevicePixels = true,
    IsHitTestVisible = false,
    Opacity = 0d
};
rect.SetResourceReference(Border.BackgroundProperty, "ColorBrush7");
rect.SetColumnSpan(rect, 999);
rect.SetRowSpan(rect, 999);
Children.Insert(0, rect);
```

`ColumnSpan/RowSpan = 999` + `Insert(0, ...)`：让背景覆盖整个项并位于最底层，懒创建避免上千个 mod 项同时实例化 Border。

#### 社区资源项 MyCompItem

`MyCompItem.xaml`（145 行）高 64，5 行结构（Logo 50px 圆角裁剪 + 标题 + 标签/详情 + 下边栏元数据 + 右侧按钮组）：

```xml
<!-- MyCompItem.xaml:25-33，Logo 圆角裁剪 -->
<Border Grid.Column="1" Grid.Row="1" Grid.RowSpan="3" ... Width="50" Height="50">
    <Border.Clip>
        <RectangleGeometry Rect="0,0,50,50" RadiusX="6" RadiusY="6" />
    </Border.Clip>
    <local:MyImage x:Name="PathLogo" ... FallbackSource="pack://application:,,,/images/Icons/NoIcon.png" />
</Border>

<!-- MyCompItem.xaml:60-78，下边栏 4 组元数据，SharedSizeGroup 跨项对齐 -->
<Grid.ColumnDefinitions>
    <ColumnDefinition x:Name="ColumnVersion1" Width="Auto" />
    <ColumnDefinition x:Name="ColumnVersion2" Width="Auto" SharedSizeGroup="CompItemVersion" />
    <ColumnDefinition x:Name="ColumnVersion3" Width="0.25*" />
    ...（下载量、更新时间、来源各一组，共 11 列）
</Grid.ColumnDefinitions>
```

`SharedSizeGroup="CompItemVersion" / "LabDownload" / "CompItemTime" / "CompItemSource"`（`:64/68/72/76`）：**同一列表内所有项的版本列、下载量列、时间列、来源列分别对齐**（依赖外层 `Grid.IsSharedSizeScope="True"`，见 `PageComp.xaml` 父链或 `PageSelectRight.xaml:18`）。这种"表格级对齐"是 StackPanel 手工列表相对 ListBox 的主要视觉收益之一。

元数据每组前导一个 12px 的 SVG 小图标（`:79-128`：`layout-list`/`download`/`arrow-up-from-line`/`globe`），灰阶颜色逐级弱化（`ColorBrushGray3` → `Gray4`）。

`MyCompItem.xaml:50-54` — 详情文本的 ToolTip 用 `Placement="Relative"` + 自定义 `PlacementRectangle`，让长文本的提示框固定出现在文本左下方，而不是跟随鼠标。

---

## 2. 过渡动画设计

所有动画都通过框架内部的 `ModAnimation.AniStart(AniData[], "动画名")` API 驱动（补间 + 缓动 + 名称去重），命名动画可被 `AniStop("动画名")` 打断。

### 2.1 右侧页面切换：PageChangeRun（核心通用动画）

`PageInstanceLeft.xaml.cs:314-336`（`PageDownloadLeft.xaml.cs:381-403` 有完全相同的实现）：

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

设计要点：

1. **先 `PageOnExit()` 再交换子页**：旧页面先播放自己的退出动画，130ms 后才真正从容器里换掉。
2. **新页面先 `Opacity = 0` 挂载，再延迟 30ms 淡入**：注释明确说明延迟是为了让 `Loaded` 事件中加载的控件完成布局后再播进入动画——避免动画播到一半控件位置跳变。
3. **动画名隔离**：进入动画注册名 `"PageLeft PageChange"`，开头先 `AniStop("FrmMain PageChangeRight")` 防止主级页面切换动画与子页切换动画叠加导致 `PageOnEnter` 被多次触发。
4. **防雪崩**：`PageChange` 外层用 `ModAnimation.AniControlEnabled += 1; ... finally -= 1;`（`PageInstanceLeft.xaml.cs:294-311`）把切换期间的属性变更全部标记为"非动画"，避免重建列表时的属性变化触发意外动画。

### 2.2 启动页双态切换：缩放 + 淡出 + 回弹

切到"启动中"（`PageLaunchLeft.xaml.cs:564-636`）：

```csharp
// PageLaunchLeft.xaml.cs:620-635
PanInput.IsHitTestVisible = false;
PanLaunching.IsHitTestVisible = false;
LoadLaunching.State.LoadingState = MyLoading.MyLoadingState.Run;
PanLaunching.Visibility = Visibility.Visible;
ModAnimation.AniStart(
    new[]
    {
        ModAnimation.AaOpacity(PanInput, 0d, 50),
        ModAnimation.AaOpacity(PanInput, -PanInput.Opacity, 110, ease: new ModAnimation.AniEaseInFluent(),
            after: true),
        ModAnimation.AaScaleTransform(PanInput, 1.2d - ((ScaleTransform)PanInput.RenderTransform).ScaleX, 160),
        ModAnimation.AaOpacity(PanLaunching, 1d - PanLaunching.Opacity, 150, 100),
        ModAnimation.AaScaleTransform(PanLaunching, 1d - ((ScaleTransform)PanLaunching.RenderTransform).ScaleX,
            500, 100, new ModAnimation.AniEaseOutBack(ModAnimation.AniEasePower.Weak)),
        ModAnimation.AaCode(() => PanLaunching.IsHitTestVisible = true, 150)
    }, "Launch State Page"); // 略作延迟，这样如果预检测失败，不会出现奇怪的弹一下的动画
```

动画序列解读：

- 输入面板：50ms 淡出 + 160ms 放大到 1.2 倍（**向外膨胀消失**，配合 XAML 里 `:53-55` 的初始 0.8 倍缩放，形成方向相反的对称运镜）。
- 启动面板：延迟 100ms 后 150ms 淡入 + 500ms **回弹缓动 `AniEaseOutBack(Weak)`** 从 0.8 缩到 1.0（略带回弹的"落定"感）。
- **`IsHitTestVisible` 手动开关**：动画期间两面板都先关闭命中测试，150ms 后再打开——防止用户在动画途中点击造成状态错乱。
- 动画名 `"Launch State Page"`，还被 `LaunchingRefresh()` 检查（`PageLaunchLeft.xaml.cs:421-422`：`if (ModAnimation.AniIsRun("Launch State Page")) isLaunched = false;`）——**进度刷新会等切换动画结束才认为"已启动"**，避免动画与进度文案互相打架。

切回登录态（`PageLaunchLeft.xaml.cs:641-660`）是镜像序列：启动面板 150ms 淡出+缩到 0.8，输入面板延迟 50ms 后 250ms 淡入 + 300ms 回弹放大到 1.0。

### 2.3 登录子页面切换：淡出 → 换内容 → 淡入

`PageLaunchLeft.xaml.cs:728-773`（`PanLogin` 容器内的五种子页面 Auth/Ms/Profile/ProfileSkin/Offline）：

```csharp
// PageLaunchLeft.xaml.cs:753-764
Dispatcher.Invoke(() => ModAnimation.AniStart(new[]
{
    ModAnimation.AaOpacity(PanLogin, -PanLogin.Opacity, 100, ease: new ModAnimation.AniEaseOutFluent()),
    ModAnimation.AaCode(() =>
    {
        ModAnimation.AniControlEnabled += 1;
        PanLogin.Children.Clear();
        PanLogin.Children.Add((UIElement)pageNew);
        ModAnimation.AniControlEnabled -= 1;
    }, 100),
    ModAnimation.AaOpacity(PanLogin, 1d, 100, 120, new ModAnimation.AniEaseInFluent())
}, "FrmLogin PageChange"), DispatcherPriority.Render);
```

要点：100ms 淡出 → 容器清空并装入新页（**此步临时 `AniControlEnabled += 1` 禁用动画**，防止挂载子页触发其内部动画）→ 120ms 延迟后再 100ms 淡入。开始前先 `AniStop("FrmLogin PageChange")` 使快速来回切换干净利落。`Dispatcher.Invoke(..., DispatcherPriority.Render)` 保证在渲染优先级上执行。

### 2.4 进度数字的"追逐式"平滑

`PageLaunchLeft.xaml.cs:389-511`（每 0.2s 执行一次的 `LaunchingRefresh`）：

```csharp
// PageLaunchLeft.xaml.cs:424-430
var actualProgress = ModLaunch.mcLaunchLoaderReal.Progress;
if (actualProgress >= showProgress)
    showProgress += (actualProgress - showProgress) * 0.2d + 0.005d; // 向实际进度靠一点
if (actualProgress <= showProgress)
    showProgress = actualProgress; // 原来或处理后变得比实际进度高，直接回退
if (isLaunched)
    showProgress = 1d; // 如果已经完成了，就不卖关子
```

显示进度**永远滞后于真实进度**（每帧追 20% + 0.5%），让进度条看起来在"持续努力"而非跳变；只有真实进度倒退（如取消任务）时才立即回退。之后再用 260ms `AniEaseOutFluent` 把两个 `ColumnDefinition` 宽度动画到目标值（§1.3 已引）。

下载速度行的显隐也是动画化的（`PageLaunchLeft.xaml.cs:461-482`）：状态变化时先设 `Visibility = Visible`，再 100ms 淡入（显示）或 110ms 后改回 `Collapsed`（隐藏）——**先可见再淡入、淡出后再折叠**，是 WPF 里 `Visibility` 与 `Opacity` 配合的标准正确顺序。

### 2.5 尺寸变化动画：让布局重排不突兀

`PanLaunchingInfo` 的宽高变化被包成动画（`PageLaunchLeft.xaml.cs:513-551`）：

```csharp
// PageLaunchLeft.xaml.cs:513-531
private void PanLaunchingInfo_SizeChangedW(object sender, SizeChangedEventArgs e)
{
    var deltaWidth = e.NewSize.Width - e.PreviousSize.Width;
    if (e.PreviousSize.Width == 0d || isWidthAnimating || Math.Abs(deltaWidth) < 1d ||
        PanLaunchingInfo.ActualWidth == 0d)
        return;
    ModAnimation.AniStart(new[]
    {
        ModAnimation.AaWidth(PanLaunchingInfo, deltaWidth, 180, ease: new ModAnimation.AniEaseOutFluent()),
        ModAnimation.AaCode(() =>
        {
            isWidthAnimating = false;
            PanLaunchingInfo.Width = actualUsedWidth;
        }, after: true)
    }, "Launching Info Width");
    isWidthAnimating = true;
    actualUsedWidth = PanLaunchingInfo.Width;
    PanLaunchingInfo.Width = e.PreviousSize.Width;  // 先钉回旧宽度，再动画到新宽度
}
```

手法：先记录新宽度 → 把 `Width` 钉回旧值 → 180ms 动画到新值 → `after: true` 的回调里释放回 `double.NaN`（自然布局）。`isWidthAnimating` 守卫防止动画期间 `SizeChanged` 重入。

### 2.6 底部多选操作栏：出现 → 跳跃 → 落定

`PageInstanceCompResource.xaml.cs:859-921` 是全文最精细的动画之一：

```csharp
// PageInstanceCompResource.xaml.cs:862
PanListBack.Margin = new Thickness(0d, 0d, 0d, selected ? 95 : 15);
if (selected)
{
    // 仅在数量增加时播放出现/跳跃动画
    if (bottomBarShownCount >= newCount)
    {
        bottomBarShownCount = newCount;
        return;
    }
    bottomBarShownCount = newCount;
    // 出现/跳跃动画
    CardSelect.Visibility = Visibility.Visible;
    ModAnimation.AniStart(
        new[]
        {
            ModAnimation.AaOpacity(CardSelect, 1d - CardSelect.Opacity, 60),
            ModAnimation.AaTranslateY(CardSelect, -27 - TransSelect.Y, 120,
                ease: new ModAnimation.AniEaseOutFluent(ModAnimation.AniEasePower.Weak)),
            ModAnimation.AaTranslateY(CardSelect, 3d, 150, 120,
                new ModAnimation.AniEaseInoutFluent(ModAnimation.AniEasePower.Weak)),
            ModAnimation.AaTranslateY(CardSelect, -1, 90, 270,
                new ModAnimation.AniEaseInoutFluent(ModAnimation.AniEasePower.Weak))
        }, "Mod Sidebar");
}
else
{
    // 不重复播放隐藏动画
    if (bottomBarShownCount == 0) return;
    bottomBarShownCount = 0;
    ModAnimation.AniStart(new[]
    {
        ModAnimation.AaOpacity(CardSelect, -CardSelect.Opacity, 90),
        ModAnimation.AaTranslateY(CardSelect, -10 - TransSelect.Y, 90,
            ease: new ModAnimation.AniEaseInFluent(ModAnimation.AniEasePower.Weak)),
        ModAnimation.AaCode(() => CardSelect.Visibility = Visibility.Collapsed, after: true)
    }, "Mod Sidebar");
}
```

关键设计：

1. **`bottomBarShownCount` 状态机**：只有"选中数从 0 增加到 >0"才播放出现动画，"继续增加"只更新文案不重播；隐藏动画同理只在 0 边界播放一次。防止每点一项就重播整段动画。
2. **三段式 Y 轴关键帧**：0→-27（升起，OutFluent）→ +3 回弹（InoutFluent，120ms 后）→ -1 落定（270ms 后）——用三段连续补间模拟弹性关键帧。
3. **列表底部留白同步**（`:862`）：选中时 `PanListBack` 底边距 15→95，给悬浮栏腾位，防止最后一行被遮住。
4. **动画门控分支**（`:860` 与 `:904-919`）：若 `AniControlEnabled != 0`（正在批量重建），直接无动画设置终态——动画系统与批量操作严格隔离。

### 2.7 列表项勾选动画：两段式高度生长

`MyLocalModItem.xaml.cs:698-737`：

```csharp
// MyLocalModItem.xaml.cs:706-737
if (this.IsVisibleInWindow(ModMain.frmMain))
{
    var anim = new List<ModAnimation.AniData>();
    if (Checked)
    {
        // 由无变有
        var delta = 32d - RectCheck.ActualHeight;
        anim.Add(ModAnimation.AaHeight(RectCheck, delta * 0.4d, 200,
            ease: new ModAnimation.AniEaseOutFluent(ModAnimation.AniEasePower.Weak)));
        anim.Add(ModAnimation.AaHeight(RectCheck, delta * 0.6d, 300,
            ease: new ModAnimation.AniEaseOutBack(ModAnimation.AniEasePower.Weak)));
        anim.Add(ModAnimation.AaOpacity(RectCheck, 1d - RectCheck.Opacity, 30));
        RectCheck.VerticalAlignment = VerticalAlignment.Center;
        RectCheck.Margin = new Thickness(-3, 0d, 0d, 0d);
        anim.Add(ModAnimation.AaColor(LabTitle, TextBlock.ForegroundProperty,
            Entry.State == ... ? "ColorBrush2" : "ColorBrush5", 200));
    }
    ...
    ModAnimation.AniStart(anim, "MyLocalCompItem Checked " + Uuid);
}
else
{
    // 不在窗口上时直接设置
    ...
}
```

- 勾选条 `RectCheck`（宽 5px 的竖条，`:865-875`）从 0 长到 32：前 40% 用 200ms Fluent 缓动，后 60% 用 300ms **回弹缓动**——生长末段轻微过冲，像弹簧门。
- 标题颜色**同时**动画到强调色（启用）或警告色（不可用状态，`:721-724`）。
- 每个项用 `"MyLocalCompItem Checked " + Uuid`（`Uuid = ModBase.GetUuid()`，`:426`）作动画名，**实例级隔离**：上千个项的动画互不干扰，可独立打断。
- **不可见时直接设终值**（`:739-764`）：滚出视口的项不播动画，这是手工列表里唯一避免性能炸裂的兜底（注意：它判定的是"窗口内可见"，不是虚拟化——PCL2 列表全部存活，靠的是 `AniControlEnabled` 门控与懒创建控成本）。

### 2.8 悬停反馈：背景 + 按钮组渐现 + 按压缩放

本地资源项（`MyLocalModItem.xaml.cs:194-252`）：

```csharp
// MyLocalModItem.xaml.cs:198-220
var time = IsMouseOver ? 120 : 180;
var ani = new List<ModAnimation.AniData>();
if (buttonStack is not null)
{
    if (IsMouseOver)
    {
        ani.Add(ModAnimation.AaOpacity(buttonStack, 1d - buttonStack.Opacity, (int)Math.Round(time * 0.7d),
            (int)Math.Round(time * 0.3d)));   // 延迟 30% 时间再出现
        ani.Add(ModAnimation.AaDouble(
            i => ColumnPaddingRight.Width = new GridLength(Math.Max(0, ColumnPaddingRight.Width.Value + (double)i)),
            5 + Buttons.Count() * 25 - ColumnPaddingRight.Width.Value, (int)Math.Round(time * 0.3d),
            (int)Math.Round(time * 0.7d)));   // 按钮组占位展开
    }
    ...
}

// MyLocalModItem.xaml.cs:224-249
if (IsMouseOver || Checked)
{
    ani.AddRange(new[]
    {
        ModAnimation.AaColor(RectBack, Border.BackgroundProperty, isMouseDown ? "ColorBrush6" : "ColorBrushBg1",
            time),
        ModAnimation.AaOpacity(RectBack, 1d - RectBack.Opacity, time, ease: new ModAnimation.AniEaseOutFluent())
    });
    if (isMouseDown)
        ani.Add(ModAnimation.AaScaleTransform(RectBack, 0.996d - ..., (int)Math.Round(time * 1.2d), ...));
    else
        ani.Add(ModAnimation.AaScaleTransform(RectBack, 1d - ..., (int)Math.Round(time * 1.2d), ...));
}
```

要点：

1. **悬停时按钮组带延迟渐现**（先 70% 时间等、后 30% 时间现），同时 `ColumnPaddingRight` 从 4 展开到 `5 + 按钮数*25`——**文字先被推开、按钮再出现**，避免按钮覆盖标题。
2. **背景缩放 0.996 ⇄ 1.0**（`time * 1.2` 时长）：极轻微的呼吸式反馈；离开时 `AaScaleTransform(RectBack, -0.196d, 1, after: true)` 把缩放复位到 0.8 初始态。
3. **按下时背景色加深一档**（`ColorBrushBg1` → `ColorBrush6`）+ 缩放 target 变 0.996：按压态与悬停态有色与形两个维度的区分。
4. **勾选态与悬停态共用背景高亮**（`IsMouseOver || Checked`），离开时若已勾选则保持高亮。

下载项 `MyCompItem.xaml.cs:30-98` 是同一套逻辑的另一个实现（动画名 `"CompItem Color " + Uuid`，`:87`），区别是按钮组出现用 `time * 0.35` 的延迟比例（`:54-55`）。

---

## 3. 列表交互设计

### 3.1 实例选择左栏：右键菜单 + 拖拽排序

#### 类型化右键菜单

`PageSelectLeft.xaml.cs:73-156` 按文件夹类型生成不同菜单：

```csharp
// PageSelectLeft.xaml.cs:77-90，菜单项构建器
void AddMenuItem(string name, string header, string svgIcon = null, Thickness? padding = null,
    RoutedEventHandler clickHandler = null)
{
    var item = new MyMenuItem
    {
        Name = name, Header = header, SvgIcon = svgIcon,
        Padding = padding ?? new Thickness(0)
    };
    if (clickHandler is not null)
        item.Click += clickHandler;
    contMenu.Items.Add(item);
}
```

三种类型（Original / RenamedOriginal / Custom，`:101-155`）菜单组合不同：原始文件夹多一个"恢复名称"，自定义文件夹把"删除"换成"从列表移除"。图标用 `lucide/rotate-ccw | pencil | move-up | move-down | folder-open | refresh-cw | trash-2 | list-x`（`:92-99`）。

边界态处理（`:158-166`）：

```csharp
// PageSelectLeft.xaml.cs:159-166
var moveUpItem = contMenu.Items.OfType<MyMenuItem>().FirstOrDefault(x => x.Name == "MoveUp");
var moveDownItem = contMenu.Items.OfType<MyMenuItem>().FirstOrDefault(x => x.Name == "MoveDown");
// 如果是第一个项目，隐藏上移按钮
if (i == 0) moveUpItem.Visibility = Visibility.Collapsed;
// 如果是最后一个项目，隐藏下移按钮
if (i == ModFolder.mcFolderList.Count - 1) moveDownItem.Visibility = Visibility.Collapsed;
```

单项位置直接决定菜单项可见性——**列表边界处不提供无意义操作**。

齿轮按钮手动打开菜单（`:192-201`）：

```csharp
var newIconButton = new MyIconButton { SvgIcon = "lucide/settings", LogoScale = 1.1 };
newIconButton.Click += (_, _) =>
{
    contMenu.PlacementTarget = newItem;
    contMenu.IsOpen = true;
};
newItem.Buttons = [newIconButton];
```

#### 拖拽排序

五种事件全部挂到列表项上（`PageSelectLeft.xaml.cs:184-189`）：

```csharp
newItem.AllowDrop = true;
newItem.MouseMove += ModMain.frmSelectLeft.Item_MouseMove;
newItem.DragEnter += ModMain.frmSelectLeft.Item_DragEnter;
newItem.DragOver += ModMain.frmSelectLeft.Item_DragOver;
newItem.DragLeave += ModMain.frmSelectLeft.Item_DragLeave;
newItem.Drop += ModMain.frmSelectLeft.Item_Drop;
```

开始拖拽（`:744-757`）：

```csharp
private void Item_MouseMove(object sender, MouseEventArgs e)
{
    var item = (MyListItem)sender;
    // 当按住鼠标左键时开始拖拽操作
    if (e.LeftButton != MouseButtonState.Pressed) return;
    try { DragDrop.DoDragDrop(item, item.Tag, DragDropEffects.Move); }
    catch (Exception ex) { ModBase.Log(ex, "开始拖拽操作失败"); }
}
```

视觉反馈（`:760-782`）：`DragEnter` 时目标项 `Opacity = 0.7`，`DragLeave`/`Drop` 恢复 `1.0`——**用透明度而非边框/位移做拖拽指示**，实现极简且不与悬停动画冲突。

放下逻辑（`:819-898`）：数据校验（`GetDataPresent(typeof(McFolder.McFolder))`）、自拖检测（`ReferenceEquals`）、列表包含性检查、移除源项后重算插入索引、边界钳制、最后 `UpdateFolderOrder()` 持久化到 `States.Game.Folders`（`Name>Location` 以 `|` 连接的字符串，`:320-327`）并重建 UI。`:880-883` 还写调试日志记录拖拽方向（"在 X 后面/前面"）。

菜单的上移/下移（`:294-318`）是拖拽的键盘/菜单等价物，同一套 `UpdateFolderOrder` 持久化。

### 3.2 实例选择右栏：防抖搜索 + 折叠卡片 + 就地删除

#### 双档防抖搜索

```csharp
// PageSelectRight.xaml.cs:22-23
private const int normalDelay = 75; // 正常输入延迟0.075秒
private const int quickDelay = 50; // 清空搜索框延迟0.05秒

// PageSelectRight.xaml.cs:56-76
private void PanVerSearchBox_TextChanged(object sender, TextChangedEventArgs e)
{
    lastInputTime = DateTime.Now;
    isRefreshing = false;
    // 动态调整延迟时间
    if (string.IsNullOrWhiteSpace(PanVerSearchBox.Text))
    {
        if (reloadTimer.Interval.TotalMilliseconds != quickDelay)
            reloadTimer.Interval = TimeSpan.FromMilliseconds(quickDelay);
    }
    else if (reloadTimer.Interval.TotalMilliseconds != normalDelay)
    {
        reloadTimer.Interval = TimeSpan.FromMilliseconds(normalDelay);
    }
    if (!reloadTimer.IsEnabled) reloadTimer.Start();
}

// PageSelectRight.xaml.cs:78-97
private void ReloadTimer_Tick(object sender, EventArgs e)
{
    var elapsed = (DateTime.Now - lastInputTime).TotalMilliseconds;
    var currentDelay = reloadTimer.Interval.TotalMilliseconds;
    if (elapsed >= currentDelay && ModInstanceList.mcInstanceListLoader.State == ModBase.LoadState.Finished &&
        !isRefreshing)
    {
        isRefreshing = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            McInstanceListUI(ModInstanceList.mcInstanceListLoader);
            isRefreshing = false;
        }));
        reloadTimer.Stop();
    }
}
```

要点：清空搜索框时用更短延迟（50ms，尽快恢复全列表）；有内容时 75ms；Tick 里还要确认 loader 已完成且无刷新在途；`Unloaded` 时停止计时器并置空（`:99-108`）防泄漏。

#### 卡片折叠 + 懒加载内容

实例按类型分组成 `MyCard`（`:257-288`）：标题含计数（`:258`：`$"({Lang.Number(filteredInstances.Count, "N0")})"`），主体是 `StackPanel`，`SwapControl = newStack`：

```csharp
// PageSelectRight.xaml.cs:278-288
void PutMethod(StackPanel stack)
{
    foreach (var item in (IEnumerable)stack.Tag)
        stack.Children.Add(McVersionListItem((McInstance)item));
}
if (Card.Key == McInstanceCardType.Rubbish || Card.Key == McInstanceCardType.Error ||
    Card.Key == McInstanceCardType.Fool)
{
    newCard.IsSwapped = true;          // 默认折叠
    newCard.InstallMethod = PutMethod;  // 展开时才回调填充
}
else
{
    MyCard.StackInstall(ref newStack, PutMethod);
}
```

"少用/错误/愚人节"三类卡片**默认折叠且内容懒加载**（`InstallMethod` 在展开时才被 MyCard 调用）；普通卡片立即填充。`:291-293` 是人性化兜底：**若全列表只有一张卡片，强制展开**（折叠一张孤卡没有意义）。

#### 单项按钮组与右键直达

`PageSelectRight.xaml.cs:424-498`（`McVersionListContent`，`ContentHandler` 懒绑定）：

```csharp
// PageSelectRight.xaml.cs:430-448，收藏按钮按状态切换图标与提示
if (version.IsStar)
{
    btnStar.ToolTip = Lang.Text("Select.Instance.Unfavorite");
    btnStar.SvgIcon = "lucide/heart-filled";
}
else
{
    btnStar.ToolTip = Lang.Text("Select.Instance.Favorite");
    btnStar.SvgIcon = "lucide/heart";
}
```

错误实例与正常实例的按钮组不同（`:469-498`）：正常实例第四个按钮是"设置"（`lucide/settings`），错误实例改成"打开文件夹"——**项的状态决定可用操作集**。右键也绑同样的处理（`:481-485` / `:496`）：`MouseRightButtonUp` 直接进入实例设置，右键不是死路径。

`sender.ContentHandler = McVersionListContent;`（`:420`）配合 `MyListItem` 的懒加载机制——按钮组在项首次进入视野/被需要时才构建。

#### 就地删除与计数修正

`PageSelectRight.xaml.cs:529-616`（`DeleteVersion`）：

```csharp
// PageSelectRight.xaml.cs:533-540，Shift 决定永久删除还是进回收站
var isShiftPressed = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
var isHintIndie = mcInstance.state != McInstanceState.Error &&
                  (mcInstance.PathIndie ?? "") != (ModFolder.mcFolderSelected ?? "");
var confirmMsg = isShiftPressed
    ? Lang.Text("Select.Instance.Delete.ConfirmPermanentMessage", mcInstance.Name)
    : Lang.Text("Select.Instance.Delete.ConfirmMessage", mcInstance.Name);
var confirmFullMsg = confirmMsg +
                     (isHintIndie ? "\r\n" + Lang.Text("Select.Instance.Delete.IsolatedWarning") : "");
```

删除前提示隔离目录风险；删除后**就地更新 UI 而非整表重刷**（`:571-602`）：

```csharp
// PageSelectRight.xaml.cs:574-588
var parent = (StackPanel)item.Parent;
if (parent.Children.Count > 2) // 当前的项目与一个占位符
{
    // 删除后还有剩
    var card = (MyCard)parent.Parent;
    card.Title = card.Title.Replace(Lang.Number(parent.Children.Count - 1, "N0"),
        Lang.Number(parent.Children.Count - 2, "N0")); // 有一个占位符
    parent.Children.Remove(item);
```

卡片标题计数就地 -1、项移除、若删的是当前选中实例则把选中转移到该项的第一个兄弟（`:583-586`）；卡片空了才强制整表 reload（`:590-595`）。收藏夹中同时存在的项则必须整表重刷（`:597-602`），因为一处删除影响两处卡片。

普通删除走回收站（`FileSystem.DeleteDirectory(..., RecycleOption.SendToRecycleBin)`，`:557-558`），Shift 才真删（`:549-554`）。

### 3.3 本地资源列表：滑动多选 + 批量操作栏（最复杂的交互）

#### 点击与勾选的分离

`MyLocalCompItem` 自己实现了点击语义（`MyLocalModItem.xaml.cs:542-573`）：

```csharp
// MyLocalModItem.xaml.cs:565-586
private void Button_MouseUp(object sender, MouseButtonEventArgs e)
{
    if (isMouseDown)
    {
        Click?.Invoke(sender, e);
        ...
    }
}

private void Button_MouseDown(object sender, MouseButtonEventArgs e)
{
    if (!IsMouseDirectlyOver) return;   // 只有直接悬浮在项上才记按下
    isMouseDown = true;
    if (buttonStack is not null)
        buttonStack.IsHitTestVisible = false;   // 按下期间按钮组不吞事件
}
```

`IsHitTestVisible` 的开关确保"按下 → 拖到按钮上松开"不会误触按钮。页面层把 `Click` 翻译成勾选（`PageInstanceCompResource.xaml.cs:632-640`）：

```csharp
// 文件项的点击事件：切换选中状态
sender.Click += (sss, _) => { ss.Checked = !ss.Checked; };
```

文件夹项额外支持**双击进入**（`:612-630`）：

```csharp
var lastClickTime = DateTime.MinValue;
sender.Click += (sss, _) =>
{
    var timeDiff = (DateTime.Now - lastClickTime).TotalMilliseconds;
    if (timeDiff <= 300d)
        EnterFolderWithCheck(ss.Entry.ActualPath);   // 300ms内双击，进入文件夹
    else
        ss.Checked = !ss.Checked;                     // 单击切换选中状态
    lastClickTime = currentTime;
};
```

#### 滑动多选（SwipeSelect）

`MyLocalModItem.xaml.cs:596-664`：

```csharp
public class SwipeSelect
{
    public int Start { get; set; }
    public int End { get; set; }
    public bool Swiping
    {
        get => field;
        set
        {
            field = value;
            if (TargetFrm is not null)
                try
                {
                    var cardSelect = Interaction.CallByName(TargetFrm, "CardSelect", CallType.Get);
                    Interaction.CallByName(cardSelect, "IsHitTestVisible", CallType.Set, !value);
                }
                catch { }
        }
    }
    public bool SwipeToState { get; set; }
    public object TargetFrm { get; set; }
}

private void Button_MouseSwipeStart(object sender, object e)
{
    if (Parent is null) return; // Mod 可能已被删除（#3824）
    var index = ((StackPanel)Parent).Children.IndexOf(this);
    CurrentSwipe.Start = index;
    CurrentSwipe.End = index;
    CurrentSwipe.Swiping = true;
    CurrentSwipe.SwipeToState = !Checked;   // 起始项的反状态作为目标
}

private void Button_MouseSwipe(object sender, object e)
{
    if (Parent is null) return;
    if (Mouse.LeftButton != MouseButtonState.Pressed || !(Mouse.DirectlyOver is MyLocalCompItem)) // #5771
    {
        CurrentSwipe.Swiping = false;
        return;
    }
    var elements = ((StackPanel)Parent).Children;
    var index = elements.IndexOf(this);
    CurrentSwipe.Start = (int)Math.Round(ModBase.MathClamp(Math.Min(CurrentSwipe.Start, index), 0d, elements.Count - 1));
    CurrentSwipe.End = (int)Math.Round(ModBase.MathClamp(Math.Max(CurrentSwipe.End, index), 0d, elements.Count - 1));
    if (CurrentSwipe.Start == CurrentSwipe.End) return;
    for (int i = CurrentSwipe.Start, loopTo = CurrentSwipe.End; i <= loopTo; i++)
    {
        var item = (MyLocalCompItem)elements[i];
        item.InitLate(item, (EventArgs)e);
        item.Checked = CurrentSwipe.SwipeToState;
    }
}
```

设计要点：

1. **按住左键拖过列表项 = 框选**：起点项的反勾选状态成为目标状态，滑过的所有项统一设为该状态。
2. **滑动期间底部操作栏不命中**（`Swiping` setter 通过 `Interaction.CallByName` 反射设置 `CardSelect.IsHitTestVisible = false`）：防止滑动经过悬浮栏时误触发批量按钮。用反射而非接口，使 `MyLocalCompItem` 不依赖具体页面类型。
3. **边界钳制 + 注释引用 bug 单号**（#3824 已删除项、#5771 松手判定）：`Mouse.DirectlyOver is MyLocalCompItem` 判定松手时阴影是否还在项上。
4. 滑过的项会被 `InitLate` 触发懒加载（把 `buttonHandler` 注入，`:255-262`），保证刚生成的项立刻能响应后续操作。

#### Ctrl+A 全选与焦点转移

```csharp
// PageInstanceCompResource.xaml.cs:1520-1535
private void FrmMain_KeyDown(object sender, KeyEventArgs e) // 若监听自己的事件则在进入页面后需点击右侧控件才可监听到 (#4311)
{
    if (!ReferenceEquals(ModMain.frmMain.pageRight, this)) return;
    if ((Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl)) && e.Key == Key.A)
        ChangeAllSelected(true);
}

private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
{
    // Ctrl + A 会被搜索框捕获，导致无法全选，所以在按下 Ctrl + A 时转移焦点以便捕获
    if (SearchBox.Text.Any()) return;
    if ((Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl)) && e.Key == Key.A)
        PanBack.Focus();
}
```

键盘快捷键挂在主窗口上（页面 `Loaded` 时注册，`PageOther_Loaded` 里 `ModMain.frmMain.KeyDown += FrmMain_KeyDown`，`:235`），因为页面自身只有获得焦点才能收到按键（#4311 的坑）；搜索框为空时 Ctrl+A 把焦点转走，让全选能冒泡到窗口。

`ChangeAllSelected`（`:1495-1510`）用 `AniControlEnabled` 包裹批量勾选（开关动画），且**按列表 UI 实际包含的项判断**（注释 #4992：刚切换筛选的瞬间，列表里还在的项从过滤器看可能"不该选"）。

#### 逐项勾选的回调与防抖

```csharp
// PageInstanceCompResource.xaml.cs:1481-1492
public void CheckChanged(MyLocalCompItem sender, ModBase.RouteEventArgs e)
{
    if (ModAnimation.AniControlEnabled != 0) return;   // 动画门控期间忽略
    var selectedKey = sender.Entry.RawPath;
    if (sender.Checked) selectedMods.Add(selectedKey);
    else selectedMods.Remove(selectedKey);
    RefreshBars();
}
```

#### 筛选条：计数 + 按需出现

`PageInstanceCompResource.xaml:37-51` 定义六个 `MyRadioButton`（全部/启用/禁用/可更新/错误/重复），`PageInstanceCompResource.xaml.cs:767-794` 按数量决定可见性与文案：

```csharp
BtnFilterAll.Text = IsSearching ? Lang.Text("Instance.Resource.Filter.SearchResult")
    : Lang.Text("Instance.Resource.Filter.AllWithCount", anyCount);
BtnFilterCanUpdate.Visibility = Filter == FilterType.CanUpdate || updateCount > 0
    ? Visibility.Visible : Visibility.Collapsed;
BtnFilterDuplicate.Text = Lang.Text("Instance.Resource.Filter.DuplicateWithCount", duplicateItems.Count);
BtnFilterDuplicate.Visibility = Filter == FilterType.Duplicate || duplicateItems.Any()
    ? Visibility.Visible : Visibility.Collapsed;
```

"可更新/错误/重复"筛选按钮**只在对应项存在（或当前正选着它）时出现**——零状态的操作不占界面。计数统计放 `await Task.Run(...)`（`:755-765`）后台线程跑，不阻塞 UI。

筛选切换（`:1643-1648`）：

```csharp
private void ChangeFilter(MyRadioButton sender, bool raiseByMouse)
{
    Filter = (FilterType)Convert.ToInt32(sender.Tag);
    RefreshUI();
    DoSort();
}
```

#### 排序：右键菜单选择 + 文件夹置顶 + 无效项保序

```csharp
// PageInstanceCompResource.xaml.cs:1707-1721，排序选择菜单
private void BtnSortClick(object sender, ModBase.RouteEventArgs e)
{
    var body = new ContextMenu();
    foreach (SortMethod i in Enum.GetValues(typeof(SortMethod)))
    {
        var item = new MyMenuItem();
        item.Header = GetSortName(i);
        item.Click += (_, _) => SetSortMethod(i);
        body.Items.Add(item);
    }
    body.PlacementTarget = (UIElement)sender;
    body.Placement = PlacementMode.Bottom;
    body.IsOpen = true;
}
```

五种排序（ FileName/CompName/TagNums/CreateTime/ModFileSize，`:1664-1671`）。`DoSort`（`:1725-1762`）在 `sortLock` 内：分离无效项（排序键缺失的）→ 仅排有效项 → 无效项按原顺序拼接在末尾 → `PanList.Children.Clear()` + 逐个 `Add`。

排序时还有 **mod 文件信息缓存**避免重复 IO（`:27-92`）：

```csharp
// PageInstanceCompResource.xaml.cs:68-86
private (DateTime CreationTime, long Length) GetModFileInfo(string path)
{
    if (modFileInfoCache.TryGetValue(path, out cacheItem)) return cacheItem;
    var fileInfo = new FileInfo(path);
    ...
}
// PageInstanceCompResource.xaml.cs:89-92
private void Page_Unloaded(object sender, RoutedEventArgs e) { modFileInfoCache.Clear(); }
```

#### 搜索：防抖 + 取消令牌 + 加权模糊匹配

```csharp
// PageInstanceCompResource.xaml.cs:2895-2927
public void SearchRun(object sender, EventArgs e)
{
    var curToken = new CancellationTokenSource();
    var oldToken = Interlocked.Exchange(ref _cancelToken, curToken);
    oldToken?.Cancel();
    oldToken?.Dispose();
    Dispatcher.BeginInvoke(new Func<Task>(async () =>
    {
        try
        {
            var token = curToken.Token;
            await Task.Delay(350, token);          // 350ms 防抖
            if (token.IsCancellationRequested) return;
            if (IsSearching)
            {
                var searchText = SearchBox.Text;
                searchResult = await Task.Run(() => GetSearchResult(searchText), token);
            }
            if (token.IsCancellationRequested) return;
            RefreshUI();
        }
        catch (TaskCanceledException) { }
        ...
    }));
}
```

搜索源带**权重**（`:2929-2957`）：文件名/译名权重 1.0、描述 0.4、版本号 0.2、标签拼接串 0.2；最终 `ModBase.Search(queryList, query, MaxLocalSearchDepth, 0.35d)` 做 0.35 阈值的模糊匹配。350ms 防抖 + `Interlocked.Exchange` 原子换令牌，**快速连打时旧搜索被取消而非排队**。

#### 列表重建：先清后建 + 动画门控

`RefreshUI`（`PageInstanceCompResource.xaml.cs:689-735`）：

```csharp
ModAnimation.AniControlEnabled += 1;
if (showingMods.Any())
{
    PanList.Visibility = Visibility.Visible;
    PanList.Children.Clear();
    foreach (var TargetMod in showingMods)
    {
        ...
        // 确保元素没有父容器，避免重复添加异常
        if (item.Parent is not null) ((Panel)item.Parent).Children.Remove(item);
        ModStyle.MinecraftFormatter.SetColorfulTextLab(item.LabTitle.Text, item.LabTitle,
            ThemeService.IsDarkMode);
        item.Checked = selectedMods.Contains(TargetMod.RawPath); // 更新选中状态
        PanList.Children.Add(item);
    }
}
else PanList.Visibility = Visibility.Collapsed;
ModAnimation.AniControlEnabled -= 1;
selectedMods = new HashSet<string>(selectedMods.Where(m => showingMods.Any(s => s.RawPath == m)));
RefreshBars();
```

要点：**复用 `MyLocalCompItem` 实例**（从旧父容器摘下再挂回，modItems 字典缓存），不重建控件；重建全程 `AniControlEnabled` 门控；重建后裁剪 `selectedMods`，把已不在结果里的选中态丢弃；标题/详情文字用 `MinecraftFormatter.SetColorfulTextLab` 做彩色符号着色（§§dark mode 双参数）。

### 3.4 列表项自适应压缩（#4465）

`MyLocalModItem.xaml.cs:353-422`：

```csharp
// 0：全部舒展：Auto - Auto - (Auto) - 1*
// 1：压缩 Subtitle：Auto - 1* - (Auto) - 0
// 2：继续压缩 Title：1* - 0 - (Auto) - 0
private void PanTitle_SizeChanged(object sender, SizeChangedEventArgs sizeChangedEventArgs)
{
    var currentCompressLevel = ColumnExtend.Width.IsStar ? 0 : ColumnTitle.Width.IsStar ? 2 : 1;
    ...
    switch (currentCompressLevel)
    {
        case 0:
            if (ColumnExtend.ActualWidth < 0.5d)
                newCompressLevel = LabSubtitle.Visibility == Visibility.Collapsed ? 2 : 1;
            else return;
            break;
        case 1:
            if (ColumnSubtitle.ActualWidth < 0.5d) newCompressLevel = 2;
            else if (!LabSubtitle.IsTextTrimmed()) newCompressLevel = 0;
            else return;
            break;
        case 2:
            if (!LabTitle.IsTextTrimmed())
                newCompressLevel = LabSubtitle.Visibility == Visibility.Collapsed ? 0 : 1;
            else return;
            break;
    }
    switch (newCompressLevel) { /* 修改 ColumnTitle/Subtitle/Extend 的 GridLength */ }
}
```

**三级压缩状态机**：空间不足时先压副标题（变省略号）→ 再压主标题 → 空间恢复时按"文本未被裁剪"逐级回退。用 `IsTextTrimmed()` 判定真实裁剪状态而非估算宽度，保证回退不会过早。

### 3.5 截图页：滚动到底自动追加

`PageInstanceScreenshot.xaml.cs:25-140`：

```csharp
// PageInstanceScreenshot.xaml.cs:29
PanBack.ScrollChanged += RequireAppend;

// :115-121
private void RequireAppend(object sender, ScrollChangedEventArgs e)
{
    if (fileList.Count != 0 && !_AppendLock &&
        PanBack.VerticalOffset + PanBack.ViewportHeight >= PanBack.ExtentHeight)
    {
        Dispatcher.BeginInvoke(new Func<Task>(async () => await ListAppendAsync()));
    }
}

// :123-140
private async Task ListAppendAsync(int count = 20, int offset = -1)
{
    _AppendLock = true;
    if (offset == -1)
    {
        if (_Offset * count > fileList.Count) return;
        offset = _Offset + 1;
        _Offset += 1;
    }
    ...
```

分页加载 20 张/批（`:112` 的 `await ListAppendAsync(20, 0)`），滚到底触发追加，`_AppendLock` 防止重入；文件列表按创建时间倒序（`:100-103`）。

### 3.6 日志页：自动滚动 + 增量绑定

```csharp
// PageLogRight.xaml.cs:112-122
private void OnLogOutput(ModWatcher.Watcher sender, ModWatcher.LogOutputEventArgs e)
{
    ModBase.RunInUi(() =>
    {
        if (ModMain.frmLogLeft.currentLog is not null)
        {
            if (CheckAutoScroll.Checked == true) PanBack.ScrollToBottom();
            RefreshLabText();
        }
    });
}
```

新日志到达时，**只有勾选了"自动滚动"才滚到底**（用户手动上滚查阅时日志不会把视图拽走）——这是滚动监听类交互的基本礼仪。

文档绑定是是"共享 FlowDocument"模式（`:94`：`PanLog.Document = ModMain.frmLogLeft.flowDocuments[currentUuid]`），同一日志会话的文档对象在左右页间共享，切换回来时内容天然持久。

### 3.7 下载项的收藏交互

`MyCompItem.xaml.cs:273-285`：

```csharp
if (PanButtons.Opacity > 0d && Tag is ModComp.CompProject)
{
    ModComp.CompFavorites.ShowMenu(project, (UIElement)sender, () => RefreshFavoriteStatus());
}
```

收藏菜单**只在按钮组可见（悬停状态）时打开**——`PanButtons.Opacity > 0d` 作为可见性前置条件，确保用户不会对看不见的按钮区域操作。

`MyCompItem.xaml.cs:140-152` 的 `RefreshAllFavoriteStatus` 让整页所有项的收藏状态可被批量刷新（从其他页面收藏/取消后回到列表页保持一致）。

### 3.8 实例详情页的双标题显示策略

`MyLocalModItem.xaml.cs:94-133`：

```csharp
else if (Config.Download.Comp.UiCompNameSolution == 1)
{
    // 标题显示文件名，详情显示译名
    Title = descFileName;
    ...
    var titles = await Task.Run(() => compTemp.GetControlTitle(false));
    newDescription = titles.Key + titles.Value;
}
else
{
    // 标题显示译名，详情显示文件名
    var titles = await Task.Run(() => compTemp.GetControlTitle(false));
    Title = titles.Key;
    SubTitle = titles.Value + (Entry.Version is null ? "" : "  |  " + Entry.Version);
    newDescription = descFileName;
}
```

用户设置决定"译名优先还是文件名优先"，两路显示恒为互补（标题+副标题+详情三行覆盖两种需求）。译名查询放 `Task.Run` 后台线程，避免数千项列表阻塞 UI。

状态决定样式（`:436-467`）：Disabled 状态标题加删除线（`TextDecorations.Strikethrough`），Unavailable 状态加删除线+错误后缀；勾选态与未勾选态用不同前景色（`:141-146`）。

---

## 4. 设计模式总结与可迁移要点

### 4.1 反复出现的模式

| 模式 | 代表位置 | 要点 |
|---|---|---|
| 左右分栏 + 单选导航 | `PageInstanceLeft.xaml:9-173`，`PageDownloadLeft.xaml:9-284` | `MyListItem(RadioBox) + Tag + Check="PageCheck"`，右侧页面懒加载单例 |
| 页面通用切换动画 | `PageInstanceLeft.xaml.cs:314-336`，`PageDownloadLeft.xaml.cs:381-403` | `PageOnExit → 130ms 交换 → 30ms 后 PageOnEnter`，动画名隔离防叠加 |
| 动画门控 `AniControlEnabled` | `PageInstanceCompResource.xaml.cs:584/704/1497`，`PageLaunchLeft.xaml.cs:76-198` | 批量重建/页面初始化期间禁动画，避免属性变更触发意外补间 |
| 实例级动画名 | `MyLocalModItem.xaml.cs:737/251`，`MyCompItem.xaml.cs:87` | `"动画名 " + Uuid`，每项独立，互不打断 |
| 先可见再淡入、淡出后再折叠 | `PageLaunchLeft.xaml.cs:461-482`，`PageInstanceCompResource.xaml.cs:874/900` | `Visibility` 与 `Opacity` 配合的正确顺序 |
| 空态卡片覆盖而非占位 | `PageSelectRight.xaml:20-47`，`PageInstanceCompResource.xaml:61-98` | 三态/四态空态（无数据/搜索无结果/类型不可用/子目录空），各自不同文案与按钮 |
| 悬停按钮组延迟渐现 + 列宽让位 | `MyLocalModItem.xaml.cs:201-221` | 文字先被推开、按钮再出现 |
| 零状态操作不占界面 | `PageInstanceCompResource.xaml.cs:769-794` | 筛选按钮按计数出现/隐藏 |
| 边界态禁用而非隐藏 | `PageSelectLeft.xaml.cs:159-166`，`PageComp.xaml.cs:46-55` | 首尾项隐藏上/下移；不可翻页按钮降到 0.2 透明度 |
| 防抖搜索 + 取消令牌 | `PageSelectRight.xaml.cs:56-97`，`PageInstanceCompResource.xaml.cs:2895-2927` | 双档延迟（清空更快）、`Interlocked` 原子换令牌、后台线程匹配 |
| 状态决定操作集 | `PageSelectLeft.xaml.cs:101-155`，`PageSelectRight.xaml.cs:469-498` | 文件夹类型/实例状态决定右键菜单与按钮组 |
| 就地更新而非整表重刷 | `PageSelectRight.xaml.cs:571-602` | 计数修正 + 项移除，仅在必要时强制 reload |
| 列表项复用 | `PageInstanceCompResource.xaml.cs:711-723` | 控件实例缓存于字典，摘父容器后重挂 |

### 4.2 与原生 ItemsControl 的取舍

PCL2 的选择是：**StackPanel 手工列表 + 自绘列表项**，代价是放弃 UI 虚拟化（所有项常驻可视化树），换来的收益：

1. 每一行的悬停/按下/勾选/滑动/右键/内嵌按钮完全可控（§2.7、§2.8、§3.3）。
2. `SharedSizeGroup` 实现跨项表格级列对齐（`MyCompItem.xaml:64-76`）。
3. 列表重建时可复用控件实例并精确控制动画门控（§3.3 末）。
4. 性能缓解手段：懒创建子控件（`RectBack`/`RectCheck` 的 getter 内构造，`MyLocalModItem.xaml.cs:781-883`）、`InitLate` 懒绑定按钮组（`:255-262`）、不可见项跳过动画（`:706-764`）、文件信息缓存（`PageInstanceCompResource.xaml.cs:27-92`）、后台线程统计计数（`:755-765`）。
5. 唯一使用真虚拟化的是日志页 `RichTextBox`（`PageLogRight.xaml:22-26`）——万行级文本流场景。

### 4.3 可直接迁移到 WPF 项目的设计要点

1. **页面进入动画的延迟交换**：新页先 `Opacity=0` 挂载、延迟一帧再播进入动画，让 Loaded 中的控件完成布局（`PageInstanceLeft.xaml.cs:329-334` 的注释）。
2. **进度条用 `ColumnDefinition.Width` 的 GridLength 动画**而非 Rectangle 宽度（`PageLaunchLeft.xaml.cs:452-460`）。
3. **显示值滞后于真实值的"追逐式"进度**（`PageLaunchLeft.xaml.cs:424-430`）。
4. **悬浮批量操作栏的状态机**：只在 0 边界播放出现/隐藏动画，计数变化只更新文案（`PageInstanceCompResource.xaml.cs:859-921`）。
5. **拖拽排序用透明度做视觉反馈**（`PageSelectLeft.xaml.cs:769/808/827`），不与悬停动画冲突。
6. **Ctrl+A 全选的焦点转移**：搜索框为空时把焦点转给滚动容器，使快捷键能冒泡到窗口（`PageInstanceCompResource.xaml.cs:1528-1535`）。
7. **双击进入/单击勾选**用 300ms 时间窗区分（`PageInstanceCompResource.xaml.cs:616-630`）。
8. **自动滚动尊重用户**：只在勾选时滚到底（`PageLogRight.xaml.cs:118`）。
9. **列表项标题三级压缩**（舒展→压副标题→压主标题），用 `IsTextTrimmed()` 判定真实裁剪（`MyLocalModItem.xaml.cs:353-422`）。
10. **删除操作默认回收站、Shift 才永久删除**，且隔离目录风险单独提示（`PageSelectRight.xaml.cs:533-570`）。

---

## 附录：本文引用的文件清单

| 文件 | 行数 | 主要内容 |
|---|---|---|
| PageSelectLeft.xaml / .cs | 20 / 901 | 文件夹左栏：列表构建、右键菜单、拖拽排序 |
| PageSelectRight.xaml / .cs | 56 / 631 | 实例右栏：防抖搜索、卡片折叠、空态、就地删除 |
| PageLaunchLeft.xaml / .cs | 157 / 1035 | 启动页：双态切换、进度动画、登录子页切换 |
| PageLaunchRight.xaml / .cs | 24 / 898 | 主页：自定义 XAML 主页加载、社区提示关闭 |
| PageInstanceLeft.xaml / .cs | 176 / 339 | 实例设置左栏导航 + PageChangeRun 通用切换动画 |
| PageInstanceCompResource.xaml / .cs | 137 / 2961 | 本地资源列表：筛选/排序/滑动多选/批量操作栏/搜索 |
| MyLocalModItem.xaml / .cs | 113 / 886 | 本地资源列表项：布局、勾选动画、悬停、滑动多选、三级压缩 |
| PageDownloadLeft.xaml / .cs | 287 / 406 | 下载左栏导航（17 项）+ PageChangeRun |
| PageDownload/Comp/PageComp.xaml / .cs | 146 / 389 | 社区资源页：筛选表单、分页栏 |
| PageDownload/Comp/MyCompItem.xaml / .cs | 145 / 467 | 社区资源项：SharedSizeGroup 元数据列、悬停反馈、收藏 |
| PageLogLeft.xaml / PageLogRight.xaml / .cs | 20 / 83 / 199 | 日志页：虚拟化 RichTextBox、自动滚动、操作栏 |
| PageSpeedLeft.xaml | 64 | 速度测试仪表盘面板 |
| PageInstanceScreenshot.xaml.cs | 340 | 截图列表：滚动到底自动追加 |
| PageInstanceOverall.xaml | 132 | 实例概览：SharedSizeGroup 网格表单 |

> 其余未在正文展开但同样遵循上述模式的页面：PageDownloadInstall / PageDownloadClient / PageDownloadForge 等 17 个下载子页（均以 `PanBack.ScrollToHome()` + `PageLoaderInit` 的统一模板加载）、PageSetup* 设置页族（12 个页面同构）、PageHelpDetail / PageLogLeft / PageSpeedRight 等公共页。
