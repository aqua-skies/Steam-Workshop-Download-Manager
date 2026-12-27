# PCL2 主页启动 + 存档页源码精读笔记（sa5）

精读范围：`Pages/PageLaunch/` 18 文件 + `Pages/PageInstance/PageInstanceSaves/` 6 文件，共 24 个（XAML + .cs 全文）。
面向读者：要在另一个 WPF 项目里抄 PCL2「主页 + 登录弹层 + 存档页」UI 与动画的人。
引用格式：`文件名:行号`（基目录 `Pages/`，`PageInstanceSaves\*` 在 `PageInstance\PageInstanceSaves\` 下）。

> **重要事实纠正**（与常见印象不符）：PCL2 的「开始游戏大按钮」和「启动进度条」**不在右栏**，而在**左栏 `PageLaunchLeft`**（`PageLaunchLeft.xaml:40` 的 `BtnLaunch`、`:83-97` 的进度条）。**右栏 `PageLaunchRight` 是可自定义主页**（本地 XAML / 网络 XAML / 16 种预设主页）+ 日志卡 + 社区版提示卡。抄主页时不要搞反左右。

---

## 0. 总体布局架构：左右分栏是怎么搭的

### 0.1 左右两栏的根元素

```xml
<!-- PageLaunchLeft.xaml:1-8 -->
<local:MyPageLeft x:Class="PCL.PageLaunchLeft"
                  ...
                  mc:Ignorable="d" x:Name="PanBack"
                  d:DesignHeight="417.2" Width="300">
```

```xml
<!-- PageLaunchRight.xaml:1-5 -->
<local:MyPageRight x:Class="PCL.PageLaunchRight"
                   xmlns:local="clr-namespace:PCL"> <!-- 不知道为啥只有这个文件不能在 XAML 设置 PanScroll -->
    <local:MyScrollViewer VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled" x:Name="PanBack">
```

- 左栏：`MyPageLeft`，**设计宽度 300**（`PageLaunchLeft.xaml:8`）。左栏内部不再放滚动容器，是固定 Grid 布局。
- 右栏：`MyPageRight`，根内容是 `MyScrollViewer`（`VerticalScrollBarVisibility="Auto"`，`HorizontalScrollBarVisibility="Disabled"`），里面一个 `StackPanel`。
- 两栏被宿主 `FormMain` 的 `PanMainLeft` / `PanMainRight`（ContentPresenter）承载，这在 `PageInstanceSavesLeft.xaml.cs:106-127` 的右栏切换代码里直接可见：

```csharp
// PageInstanceSavesLeft.xaml.cs:106-127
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
        ModAnimation.AniCode(() =>
        {
            // 延迟触发页面通用动画，以使得在 Loaded 事件中加载的控件得以处理
            ModMain.frmMain.pageRight.Opacity = 1d;
            ModMain.frmMain.pageRight.PageOnEnter();
        }, 30, true)
    }, "PageLeft PageChange");
}
```

> 这段是**整个 PCL2 右栏页面切换的通用模式**：旧页 `PageOnExit` → 130ms 后换 Child 并把新页 Opacity 置 0 → 30ms 后 Opacity=1 并 `PageOnEnter`。抄「右栏切页」时照这个模式即可。

### 0.2 主页左栏内部的三态结构（核心中的核心）

`PageLaunchLeft.xaml` 根下有**两个同级 Grid**：

1. `PanInput`（`:9`）：默认显示。包含实例选择按钮、登录区、启动按钮、版本号。
2. `PanLaunching`（`:53`）：`Visibility="Collapsed" Opacity="0"`，且带 `ScaleTransform ScaleX/Y=0.8`（`:53-56`），启动中才显示。

两者通过 `PageChangeToLaunching()` / `PageChangeToLogin()`（`PageLaunchLeft.xaml.cs:564-660`）互相切换。**这是「主页状态机」：输入态 ⇄ 启动中态**。

---

## 1. PageLaunchLeft.xaml + PageLaunchLeft.xaml.cs（主页左栏：启动/版本选择/启动进度）

### 1.1 布局骨架

`PanInput` Grid（`PageLaunchLeft.xaml:9-52`）：

```xml
<!-- PageLaunchLeft.xaml:9-23 -->
<Grid Name="PanInput" RenderTransformOrigin="0.5,0.5">
    <Grid.RowDefinitions>
        <RowDefinition Height="Auto" />
        <RowDefinition />
        <RowDefinition Height="Auto" />
        <RowDefinition Height="Auto" />
        <RowDefinition Height="20" />
    </Grid.RowDefinitions>
    <Grid.ColumnDefinitions>
        <ColumnDefinition Width="Auto" />
        <ColumnDefinition Width="20" />
        <ColumnDefinition Width="1*" />
        <ColumnDefinition Width="Auto" />
        <ColumnDefinition Width="10" />
    </Grid.ColumnDefinitions>
    <Grid.RenderTransform>
        <ScaleTransform />
    </Grid.RenderTransform>
```

5 行（`Auto / * / Auto / Auto / 20`）× 5 列（`Auto / 20 / 1* / Auto / 10`）。Row1 占位给登录区 `PanLogin`（跨 5 列，`Margin="20,0"`，`VerticalAlignment="Center"`，`:32`）：

```xml
<!-- PageLaunchLeft.xaml:32 -->
<Grid Grid.ColumnSpan="5" Grid.Row="1" Margin="20,0" VerticalAlignment="Center" x:Name="PanLogin" />
```

Row2 放启动按钮组（ScaleTransform + TranslateTransform 双变换，用于愚人节动画 `AprilScaleTrans/AprilPosTrans`，`:33-51`）：

```xml
<!-- PageLaunchLeft.xaml:33-51 -->
<Grid Grid.ColumnSpan="5" Grid.Row="2" RenderTransformOrigin="0.5,0.5">
    <Grid.RenderTransform>
        <TransformGroup>
            <ScaleTransform x:Name="AprilScaleTrans" />
            <TranslateTransform x:Name="AprilPosTrans" />
        </TransformGroup>
    </Grid.RenderTransform>
    <local:MyButton x:Name="BtnLaunch" Height="54" Margin="20,0" Text="{DynamicResource Launch.Home.Button.Loading}" ColorType="Highlight"
                    Click="BtnLaunch_Click"
                    Padding="30,0,30,15" IsEnabled="False" />
    <TextBlock x:Name="LabVersion" Text="{DynamicResource Launch.Home.VersionList.Loading}" Margin="35,0,35,10" IsHitTestVisible="False"
               VerticalAlignment="Bottom" HorizontalAlignment="Center" TextTrimming="CharacterEllipsis"
               FontSize="11" Foreground="{DynamicResource ColorBrushGray3}" RenderTransformOrigin="0.5,-0.2">
        <TextBlock.RenderTransform>
            <ScaleTransform ScaleX="{Binding RealRenderTransform.ScaleX, ElementName=BtnLaunch, Mode=OneWay}"
                            ScaleY="{Binding RealRenderTransform.ScaleY, ElementName=BtnLaunch, Mode=OneWay}" />
        </TextBlock.RenderTransform>
    </TextBlock>
</Grid>
```

**技巧值得抄**：`LabVersion` 的 `ScaleTransform` **绑定到按钮的 `RealRenderTransform.ScaleX/ScaleY`（OneWay）**，按钮做缩放动画时版本号文字自动跟随缩放，`RenderTransformOrigin="0.5,-0.2"` 让它从按钮下沿「长」出来。

Row3 两个按钮（`:27-31`）：`BtnInstance`（Height=35，`Margin="0,10,10,0"`）、`BtnMore`（Height=35，`TextPadding="36"`，默认 `Visibility="Collapsed"`）。

### 1.2 启动中页 PanLaunching

```xml
<!-- PageLaunchLeft.xaml:53-63 -->
<Grid Name="PanLaunching" RenderTransformOrigin="0.5,0.5" Visibility="Collapsed" Opacity="0">
    <Grid.RenderTransform>
        <ScaleTransform ScaleX="0.8" ScaleY="0.8" />
    </Grid.RenderTransform>
    <Grid.RowDefinitions>
        <RowDefinition />
        <RowDefinition Height="Auto" />
        <RowDefinition Height="Auto" />
        <RowDefinition />
        <RowDefinition Height="Auto" />
    </Grid.RowDefinitions>
```

初始状态 `Collapsed + Opacity=0 + Scale=0.8` —— 这是 PCL2「页面出现动画」的标配三连。Row1 的 StackPanel 带 `DropShadowBitmapEffect`（`ShadowDepth="1.5" Direction="270" Opacity="0.15" Softness="0.15"`，`:65-68`）。

**进度条实现（重点：不是 ProgressBar 控件）** —— `PageLaunchLeft.xaml:83-97`：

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

进度 = **两列 Star 宽度的 Grid**，由 `AaGridLengthWidth` 动画驱动（见 `:454-459`）。抄法：`Grid` + 两个 `ColumnDefinition` + 渐变 `Rectangle`，动画用 GridLength。示例数值 `69.28* / 30.72*`、设计稿占位文本 `69.28 %`、`5.2 M/s`（`:123, :128`）。

进度信息四行两列（`PanLaunchingInfo`，`:98-151`）：5 列 `1*/Auto/15/Auto/1*`、4 行 Auto；左列标签 `Opacity="0.5"` 右列值；`FontSize="12.5"`、`Margin="0,0,0,5"`。第三行是进度百分比，第四行是下载速度（默认 `Opacity="0" Visibility="Collapsed"`，有下载时才显现）。还有「小知识」提示框 `PanLaunchingHint`（Width=260）带一个用 `CombinedGeometry GeometryCombineMode="Exclude"`（`Rect 0,0,1000,1000` 减 `Rect 94,0,72,10`）**剪出缺口**的边框，让上面的文字从框里探出来（`:130-150`）。

标题/名字带斜切 `SkewTransform AngleX="-3"`（`:72-74, :79-81`）—— 启动中文字的「速度感」来自这里。

### 1.3 页面切换动画（真实出现处）

**切到「启动中」** —— `PageLaunchLeft.xaml.cs:624-636`：

```csharp
// PageLaunchLeft.xaml.cs:624-636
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

数值：PanInput 淡出 50ms → 彻底透明 110ms（InFluent，`after:true`）+ 放大 1.2 倍 160ms；PanLaunching 150ms/100ms 延迟淡入 + **500ms/100ms 的 OutBack(Weak) 缩放从 0.8→1**（回弹感）；150ms 后恢复点击。

**切回登录/输入态** —— `PageLaunchLeft.xaml.cs:648-659`：

```csharp
// PageLaunchLeft.xaml.cs:648-659
ModAnimation.AniStart(
    new[]
    {
        ModAnimation.AaOpacity(PanLaunching, -PanLaunching.Opacity, 150),
        ModAnimation.AaScaleTransform(PanLaunching,
            0.8d - ((ScaleTransform)PanLaunching.RenderTransform).ScaleX, 150,
            ease: new ModAnimation.AniEaseOutFluent(ModAnimation.AniEasePower.Weak)),
        ModAnimation.AaOpacity(PanInput, 1d - PanInput.Opacity, 250, 50),
        ModAnimation.AaScaleTransform(PanInput, 1d - ((ScaleTransform)PanInput.RenderTransform).ScaleX, 300, 50,
            new ModAnimation.AniEaseOutBack(ModAnimation.AniEasePower.Weak)),
        ModAnimation.AaCode(() => PanInput.IsHitTestVisible = true, 200)
    }, "Launch State Page", true);
```

数值完全对称：启动中页 150ms 淡出 + 缩回 0.8；输入页 250ms/50ms 淡入 + 300ms/50ms OutBack 缩放。

**信息区尺寸改变动画**（内容宽度/高度变化时不跳变，平滑过渡）—— `PageLaunchLeft.xaml.cs:519-531`：

```csharp
// PageLaunchLeft.xaml.cs:519-531
ModAnimation.AniStart(new[]
{
    ModAnimation.AaWidth(PanLaunchingInfo, deltaWidth, 180, ease: new ModAnimation.AniEaseOutFluent()),
    ModAnimation.AniCode(() =>
    {
        isWidthAnimating = false;
        PanLaunchingInfo.Width = actualUsedWidth;
    }, after: true)
}, "Launching Info Width");
isWidthAnimating = true;
actualUsedWidth = PanLaunchingInfo.Width;
PanLaunchingInfo.Width = e.PreviousSize.Width;
```

手法：先把 Width 锁回旧值，再动画 delta 到新值。高度版同（`:539-551`，AaHeight 180ms OutFluent）。

**进度条 + 状态标签动画** —— `PageLaunchLeft.xaml.cs:452-499`：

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

进度数字平滑追赶（`:425-430`）：`showProgress += (actual - show) * 0.2 + 0.005`，每 0.2s 一次（`LaunchingRefresh`，`:389`）。下载速度行/进度行的显现/隐藏用 100ms 透明度动画 + 110ms 后 Collapsed（`:467-481`）。

### 1.4 导航与返回主页

- `BtnInstance_Click`（`:202-207`）→ `ModMain.frmMain.PageChange(FormMain.PageType.InstanceSelect)` —— 去版本/实例选择页。
- `BtnMore_Click`（`:371-384`）→ `PageChange(FormMain.PageType.InstanceSetup)` —— 去实例设置页。
- 启动按钮在「无实例 + 未隐藏下载页」状态时点击 → `PageChange(PageType.Download, PageSubType.DownloadInstall)`（`:242-247`）。
- 登录页返回主页统一走 `ModMain.frmLaunchLeft.RefreshPage(true)`（见各登录页）。
- 启动中页取消：`BtnCancel_Click`（`:345-368`）abort loader / kill 进程。

**登录子页面切换（PanLogin 容器）** —— `PageLaunchLeft.xaml.cs:728-789`：

```csharp
// PageLaunchLeft.xaml.cs:749-773
if (anim)
{
    // 动画
    // 执行动画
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
}
```

模式：容器 100ms 淡出 → 100ms 时换 Children（换 Children 期间用 `AniControlEnabled += 1` 暂停动画系统避免子控件 Loaded 时的动画干扰）→ 100ms/120ms 延迟淡入。子页面实例由 `PageGet` 按 `PageType` 懒创建并缓存在 `ModMain.frmLogin*`（`:681-721`）。

`RefreshPage(bool anim, McLoginType targetLoginType)`（`:796-824`）决定显示哪个登录页：有当前档案 → `ProfileSkin`；无档案 → `Profile`；指定登录方式 → `Ms/Auth/Offline`。

### 1.5 启动按钮状态机（RefreshButtonsUI）

`PageLaunchLeft.xaml.cs:250-342`：四态 `0 加载中（禁用）/ 1 无实例且下载页隐藏（禁用）/ 2 无实例可下载（启用，文案"下载"）/ 3 有实例（有档案才启用）`。动画字段 `_launchButtonAction` 是实际行为枚举 `Loading/Launch/Download/Disabled`（`:26-34`）。`BtnInstance`/`BtnMore` 可见性受功能隐藏配置控制（`:337-341`）。

### 1.6 数值汇总（PageLaunchLeft）

| 元素 | 属性与数值 |
|---|---|
| 根 MyPageLeft | Width=300, DesignHeight=417.2 |
| PanInput Grid 行 | Auto / * / Auto / Auto / 20 |
| PanInput Grid 列 | Auto / 20 / 1* / Auto / 10 |
| PanLogin | ColumnSpan=5, Row=1, Margin=20,0, Center |
| BtnLaunch | Height=54, Margin=20,0, Padding=30,0,30,15, ColorType=Highlight |
| LabVersion | FontSize=11, Margin=35,0,35,10, RenderTransformOrigin=0.5,-0.2 |
| BtnInstance / BtnMore | Height=35, Margin=0,10,10,0；BtnMore TextPadding=36 |
| PanLaunching | 初始 Collapsed+Opacity=0+Scale 0.8；行 */Auto/Auto/*/Auto |
| LoadLaunching | Height=50, Margin=0,10,0,5 |
| LabLaunchingTitle | FontSize=20, Margin=15,10,15,0, SkewTransform AngleX=-3 |
| LabLaunchingName | FontSize=13.5, Margin=40,5,40,0, SkewTransform AngleX=-3 |
| 进度条 Grid | Height=4, Margin=30,12,30,27, 列 69.28*/30.72* |
| PanLaunchingInfo | 列 1*/Auto/15/Auto/1*，4 行 Auto；文字 FontSize=12.5, Margin=0,0,0,5 |
| PanLaunchingHint | Width=260, Margin=0,16,0,2, Opacity=0；内含 TextBlock Margin=11,21,11,10, MaxHeight=54 |
| BtnCancel | Height=35, Margin=20,0,20,20, Row=4 底部 |

**一句话摘要**：左栏是「输入态 Grid（PanInput）⇄ 启动中态 Grid（PanLaunching）」的双态机，启动按钮 Height=54 带版本号子文本，进度条用双列 Star GridLength 动画而非 ProgressBar，切换动画统一 150–500ms 的缩放+淡入淡出（OutBack 回弹）。

---

## 2. PageLaunchRight.xaml + PageLaunchRight.xaml.cs（主页右栏：自定义主页）

### 2.1 布局骨架（完整 XAML 几乎就是全部，24 行）

```xml
<!-- PageLaunchRight.xaml:5-23 -->
<local:MyScrollViewer VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled" x:Name="PanBack">
    <StackPanel Name="PanMain" Margin="25,25,25,10" Grid.IsSharedSizeScope="True">
        <StackPanel x:Name="PanCustom" />
        <local:MyCard Margin="0,0,0,15" Title="{DynamicResource Launch.Right.CommunityHint.Title}" x:Name="PanHint">
            <local:MyIconButton LogoScale="1.1"
                                SvgIcon="lucide/x"
                                Height="20" Width="20" Margin="10" HorizontalAlignment="Right" VerticalAlignment="Top"
                                x:Name="BtnHintClose"
                                Click="BtnHintClose_Click" />
            <StackPanel Margin="25,38,23,15">
                <TextBlock x:Name="LabHint1" TextWrapping="Wrap" Margin="0,0,0,2" FontSize="13.5" />
                <TextBlock x:Name="LabHint2" TextWrapping="Wrap" Margin="0,0,0,2" FontSize="13.5" />
            </StackPanel>
        </local:MyCard>
        <local:MyCard Margin="0,0,0,15" Title="{DynamicResource Launch.Right.Log.Title}" x:Name="PanLog">
            <TextBlock x:Name="LabLog" Margin="20,38,20,18" TextTrimming="None" TextWrapping="Wrap" />
        </local:MyCard>
    </StackPanel>
</local:MyScrollViewer>
```

结构：`MyScrollViewer` → `StackPanel PanMain(Margin=25,25,25,10, IsSharedSizeScope)` → 三部分：`PanCustom`（动态注入自定义主页内容）、`PanHint`（社区版提示卡，有关闭按钮）、`PanLog`（调试日志卡，仅 Debug 可见）。

**注意 `PageLaunchRight.xaml.cs:35`**：`PanScroll = PanBack; // 不知道为啥不能在 XAML 设置` —— 右栏滚动容器引用在 cs 里赋值。`Init()` 里 `PanBack.ScrollToHome()` 回顶（`:34`）。

### 2.2 MyCard 的内部内容坐标约定

抄 MyCard 内容时注意：卡片内容 StackPanel 的 Margin 是 `25,38,23,15`（给 Title 留 38 顶部空间），PanLog 里是 `20,38,20,18`。卡片间垂直间距用 `Margin="0,0,0,15"`。

### 2.3 右栏主页机制（完整）

**数据来源**（`RefreshReal()`，`:93-251`）：`Config.Preference.Homepage.Type` 1=本地文件（`PCL/Custom.xaml`）、2=网络 URL、3=预设主页（16 个 preset：你知道吗/Minecraft 新闻/每日整合包推荐/皮肤推荐/OpenBMCLAPI 仪表盘 Lite/PCL 新功能说明书/杂志主页/PCL GitHub 仪表盘/Minecraft 更新摘要/今日新闻热点/Minecraft 芝士站/整合包推荐引擎/Bangumi 番剧主页/PCL CE 公告栏/Minecraft 信息流，另有「回声洞 已被移除」提示）。

预设「你知道吗」是**代码内联 XAML**（`:121-127`）：

```csharp
// PageLaunchRight.xaml.cs:121-127
content = $@"
<local:MyCard Title=""{{DynamicResource Launch.Status.Trivia}}"" Margin=""0,0,0,15"">
    <TextBlock Margin=""25,38,23,15"" FontSize=""13.5"" IsHitTestVisible=""False"" Text=""{hintText}"" TextWrapping=""Wrap"" Foreground=""{{DynamicResource ColorBrush1}}"" />
    <local:MyIconButton Height=""22"" Width=""22"" Margin=""9"" VerticalAlignment=""Top"" HorizontalAlignment=""Right"" 
        EventType=""刷新主页"" EventData=""/""
        SvgIcon=""lucide/refresh-cw"" />
</local:MyCard>";
```

**网络主页两级缓存**（`LoadFromNetwork`，`:256-277` + `OnlineLoaderSub`，`:348-418`）：先取 `Custom.xaml.ini`/`version` 做版本比对（`States.UI.SavedHomepageVersion`），相同则不下载；下载后写 `Cache\Custom.xaml`；`onlineLoader` 的 `reloadTimeout = 10 * 60 * 1000`（`:25`）。

**XAML 实例化**（`LoadContent`，`:461-530`）：`content.GetHashCode()` 去重（`loadedContentHash`）→ `ModMain.ArgumentReplace` 参数替换 → **正则抠掉外部 xmlns** → 包一层 `<StackPanel xmlns=... xmlns:local=...>` → `ModBase.GetObjectFromXML` 解析为 UI 加入 `PanCustom`。加载超 3 秒会弹慢加载提示（`:522-523`）。带 `XamlEventSanitizer` 安全净化与错误提示（`:534-541`）。

**热更新（CustomLive.json）**（`:543-895`）：本地主页模式下 `FileSystemWatcher` 监视 `PCL/CustomLive.json`，120ms 防抖 `DispatcherTimer`（`:620-628`）后应用补丁；白名单属性 `text/title/info/tooltip/visibility/isEnabled/opacity`（`:546-555`）；用 `VisualTreeHelper` 按 `Tag` 递归找目标元素（`:863-884`）；`CustomLive.supported.json` 写进程 PID 占位标记（`:686-703`）。

**动画**：`BtnHintClose_Click` 输入 `pclcommunity` 后 `ModAnimation.AniDispose(PanHint, true)`（`:55`）—— 卡片消失用 AnniDispose。

**强制刷新/导航**（`ForceRefresh`，`:424-438`）：清缓存 → 若当前在主页则 `PanBack.ScrollToHome()` + `Refresh()`，否则 `ModMain.frmMain.PageChange(FormMain.PageType.Launch)` **跳回主页**。`IRefreshable.Refresh()` 转发到它。

**小知识文案**（`GetRandomHint`，`:281-323`）：优先 `PCL/hints.txt` 外部文件，否则嵌入资源 `Resources/hints/{langCode}.txt`；`enableLengthLimit=true` 时只用 <50 字的行（启动中提示框用）；输出做 XML 转义。`PageLaunchLeft.PageChangeToLaunching` 里 `LabLaunchingHint.Text = PageLaunchRight.GetRandomHint(true, true)`（`:615`）—— **左栏启动中页的小知识来自右栏这个方法**。

### 2.4 数值汇总（PageLaunchRight）

| 元素 | 属性与数值 |
|---|---|
| PanMain | Margin=25,25,25,10, IsSharedSizeScope=True |
| PanHint 卡 | Margin=0,0,0,15；关闭钮 20x20, Margin=10, LogoScale=1.1, Right/Top |
| PanHint 内容 | Margin=25,38,23,15，两 TextBlock FontSize=13.5, Margin=0,0,0,2 |
| PanLog 卡 | Margin=0,0,0,15；LabLog Margin=20,38,20,18 |
| 内联「你知道吗」卡 | TextBlock Margin=25,38,23,15, FontSize=13.5；刷新钮 22x22, Margin=9 |
| onlineLoader | reloadTimeout=10min |

**一句话摘要**：右栏 = MyScrollViewer + 一个 StackPanel，内容是「可热替换的自定义主页 PanCustom（本地/网络/16 预设 XAML，支持 CustomLive.json 热补丁）+ 社区提示卡 + 调试日志卡」，加载走版本化缓存与 XAML 即时实例化，刷新动画用 AniDispose。

---

## 3. MySkin.xaml + MySkin.xaml.cs（皮肤头像控件）

### 3.1 布局

```xml
<!-- MySkin.xaml:5-30 -->
<Grid x:Class="PCL.MySkin" ... Height="64" Width="64" UseLayoutRounding="True" RenderTransformOrigin="0.5,0.5"
      Background="{StaticResource ColorBrushSemiTransparent}"
      ToolTipService.Placement="Center" ToolTipService.VerticalOffset="-50" ToolTipService.HorizontalOffset="2"
      ToolTipService.InitialShowDelay="100">
    <Grid.Effect>
        <DropShadowEffect x:Name="ShadowSkin" BlurRadius="10" ShadowDepth="0" Color="{DynamicResource ColorObject2}" Opacity="0.2" />
    </Grid.Effect>
    <Grid.RenderTransform>
        <ScaleTransform />
    </Grid.RenderTransform>
    <Grid.ContextMenu>
        <ContextMenu>
            <local:MyMenuItem x:Name="BtnSkinSave" Header="..." Padding="0,2" Checked="BtnSkinSave_Checked" Icon="F1 M 48,39..." />
            <local:MyMenuItem x:Name="BtnSkinRefresh" Header="..." Padding="0,2" Icon="F1 M 38,20.5833..." />
            <local:MyMenuItem x:Name="BtnSkinCape" Header="..." Padding="0,2" Icon="M764.330761 922.841896..." />
        </ContextMenu>
    </Grid.ContextMenu>
    <Image x:Name="ImgBack" Width="48" Height="48" Stretch="Fill" RenderOptions.BitmapScalingMode="Nearestneighbor" ... />
    <Image x:Name="ImgFore" Width="56" Height="56" Stretch="Fill" RenderOptions.BitmapScalingMode="NearestNeighbor" ... />
```

64x64 的 Grid，两层 Image：**脸层 48x48 居中 + 头发层 56x56 居中**（头发层大 8px 形成立体边缘），都 `NearestNeighbor` 像素风。右键菜单一律 `Padding="0,2"`，Icon 是手写的 `Path Data`（几何图形即图标，无需图片资源）。

### 3.2 交互动画（真实出现处）

```csharp
// MySkin.xaml.cs:63-93
private void PanSkin_MouseEnter(object sender, MouseEventArgs e)
{
    ModAnimation.AniStart(ModAnimation.AaOpacity(ShadowSkin, 0.8d - ShadowSkin.Opacity, 200, 100), "Skin Shadow");
}
private void PanSkin_MouseLeave(object sender, MouseEventArgs e)
{
    ModAnimation.AniStart(ModAnimation.AaOpacity(ShadowSkin, 0.2d - ShadowSkin.Opacity, 200), "Skin Shadow");
    isSkinMouseDown = false;
    ModAnimation.AniStart(
        ModAnimation.AaScaleTransform(this, 1d - ((ScaleTransform)RenderTransform).ScaleX, 60,
            ease: new ModAnimation.AniEaseOutFluent()), "Skin Scale");
}
private void PanSkin_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
{
    isSkinMouseDown = true;
    ModAnimation.AniStart(
        ModAnimation.AaScaleTransform(this, 0.9d - ((ScaleTransform)RenderTransform).ScaleX, 60,
            ease: new ModAnimation.AniEaseOutFluent()), "Skin Scale");
}
```

悬停：阴影 0.2→0.8（200ms，100ms 延迟）；按下：缩到 0.9（60ms OutFluent）；离开/抬起：回 1.0（60ms）。「按下缩小、松开回弹、悬停加重阴影」这套微交互可直接抄。

皮肤图像处理（`Load()`，`:149-256`）：`scale = image.Width / 64`，从皮肤图 `(8,8)` 剪脸、`(40,8)` 剪头发，生成 56x56 的头像缓存（`g.DrawImage(face, 4,4,48,48)` + 头发全幅，`InterpolationMode.NearestNeighbor`）存到 `Cache\Skin\Head\{id}.png` 供档案列表当 Logo（`PageLoginProfile.ProfileItem` 构造里读它，`PageLoginProfile.xaml.cs:79-89`）。

**一句话摘要**：64x64 双层 Image 像素风皮肤头像，悬停加阴影、按压缩放 0.9 的 60ms 微交互，右键菜单保存/刷新/换披风，皮肤位图剪裁缓存为列表头像。

---

## 4. MyMsgLogin.xaml + MyMsgLogin.xaml.cs（设备码登录弹层）

### 4.1 布局

```xml
<!-- MyMsgLogin.xaml:6-21 -->
<Grid x:Class="PCL.MyMsgLogin" ...
      RenderTransformOrigin="0,0.5" UseLayoutRounding="True" SnapsToDevicePixels="True" MinWidth="400"
      HorizontalAlignment="Center" VerticalAlignment="Center" Margin="25">
    <Grid.RenderTransform>
        <TransformGroup>
            <RotateTransform x:Name="TransformRotate" Angle="-4" />
            <TranslateTransform x:Name="TransformPos" X="0" Y="40" />
        </TransformGroup>
    </Grid.RenderTransform>
    <controls:BlurBorder Name="PanBorder" CornerRadius="7"
                         Background="{DynamicResource ColorBrushBackground}"
                         MouseLeftButtonDown="Drag">
        <controls:BlurBorder.Effect>
            <DropShadowEffect Color="{DynamicResource ColorObjectMsgBoxShadow}" BlurRadius="20" ShadowDepth="4"
                              RenderingBias="Performance" Opacity="0.8" x:Name="EffectShadow" />
        </controls:BlurBorder.Effect>
        <Grid Name="PanMain" VerticalAlignment="Top" Margin="22,22,22,23">
```

弹层初始姿态：**旋转 -4°、下移 40px、MinWidth=400、居中 Margin=25**，`BlurBorder`（毛玻璃）CornerRadius=7，阴影 BlurRadius=20/Depth=4/Opacity=0.8/`RenderingBias=Performance`。

内层 Grid（`:22-42`）：5 行 `Auto / 2 / 13 / 1* / Auto`；标题 `FontSize=23, Margin=7,-1,70,9`；分界线 `Rectangle Height=2`（Fill 绑定标题前景色）；说明文字区是 `MyScrollViewer`（`Padding=7,0,15,0`，`DeltaMult=0.7`）内含 `TextBlock FontSize=15 LineHeight=18`；按钮区 `StackPanel Orientation=Horizontal Margin=150,0,8,0`，三个 `MyButton TextPadding=7, Margin=12,0,0,0, Padding=5,0`。

### 4.2 出现/关闭动画（真实出现处，全部数值）

```csharp
// MyMsgLogin.xaml.cs:210-227
// 动画
Opacity = 0d;
ModAnimation.AniStart(
    ModAnimation.AaColor(ModMain.frmMain.PanMsgBackground, BlurBorder.BackgroundProperty,
        (myConverter.IsWarn
            ? new ModBase.MyColor(140d, 80d, 0d, 0d)
            : new ModBase.MyColor(90d, 0d, 0d, 0d)) - ModMain.frmMain.PanMsgBackground.Background, 200),
    "PanMsgBackground Background");
ModAnimation.AniStart(
    new[]
    {
        ModAnimation.AaOpacity(this, 1d, 120, 60),
        ModAnimation.AaDouble(i => TransformPos.Y += (double)i,
            -TransformPos.Y, 300, 60, new ModAnimation.AniEaseOutBack(ModAnimation.AniEasePower.Weak)),
        ModAnimation.AaDouble(i => TransformRotate.Angle += (double)i,
            -TransformRotate.Angle, 300, 60,
            new ModAnimation.AniEaseOutFluent(ModAnimation.AniEasePower.Weak))
    }, "MyMsgBox " + uuid);
```

出现：背景蒙版色 200ms 渐变（普通 90,0,0,0 / 警告 140,80,0,0）；弹体 120ms/60ms 淡入；Y 从 +40 回 0（300ms/60ms，**OutBack Weak 回弹**）；旋转 -4°→0（300ms/60ms OutFluent Weak）。

```csharp
// MyMsgLogin.xaml.cs:243-261
// 动画
ModAnimation.AniStart(new[]
{
    ModAnimation.AaCode(() =>
    {
        if (!ModMain.WaitingMyMsgBox.Any())
            ModAnimation.AniStart(ModAnimation.AaColor(ModMain.frmMain.PanMsgBackground,
                BlurBorder.BackgroundProperty,
                new ModBase.MyColor(0d, 0d, 0d, 0d) - ModMain.frmMain.PanMsgBackground.Background, 200,
                ease: new ModAnimation.AniEaseOutFluent(ModAnimation.AniEasePower.Weak)));
    }, 30),
    ModAnimation.AaOpacity(this, -Opacity, 80, 20),
    ModAnimation.AaDouble(i => TransformPos.Y += (double)i, 20d - TransformPos.Y,
        150, 0, new ModAnimation.AniEaseOutFluent()),
    ModAnimation.AaDouble(i => TransformRotate.Angle += (double)i,
        6d - TransformRotate.Angle, 150, 0, new ModAnimation.AniEaseInFluent(ModAnimation.AniEasePower.Weak)),
    ModAnimation.AaCode(() => ((Grid)Parent).Children.Remove(this), after: true)
}, "MyMsgBox " + uuid);
```

关闭：80ms/20ms 淡出；Y 从 0→+20（150ms OutFluent）；旋转 0→+6°（150ms InFluent）—— **向右下歪着飘走**，和出现时的 -4°→0 形成不对称的动感；最后 `after:true` 从父容器移除。最后一个弹窗时才移除背景蒙版（30ms 代码块）。

### 4.3 机制与按钮

轮询微软设备码（`WorkThreadAsync`，`:68-173`）：2s 后自动开网页+复制代码；`authorization_pending` 按 `Interval ?? 5s` 轮询，`slow_down` +5s 退避；未知错误重试 3 次（每次间隔 2s）。标题栏/分隔线区域 `MouseLeftButtonDown=Drag` 可拖拽整窗（`Drag` 方法，`:273-278`，判断点击点 Y≤2 才拖，避免误拖）。Btn1/Btn2 走 `CustomEventService.EventType="OpenUrl"/"CopyText"`（XAML `:49,54`），数据在 `Init()` 里 `SetEventData` 注入（`:62-63`）。

**一句话摘要**：毛玻璃 BlurBorder 设备码登录弹层，出现时 -4°+40px 的 OutBack 回弹（300ms/60ms），关闭时向右下 +6°+20px 飘出（150ms），按钮通过 CustomEventService 声明式绑定开网页/复制。

---

## 5. PageLoginAuth.xaml + .cs（Authlib/外置登录弹层页）

### 5.1 布局

```xml
<!-- PageLoginAuth.xaml:8-23 -->
<Grid.RowDefinitions>
    <RowDefinition Height="Auto" />
    <RowDefinition Height="10" />
    <RowDefinition Height="Auto" />
    <RowDefinition Height="10" />
    <RowDefinition Height="Auto" />
    <RowDefinition Height="Auto" />
    <RowDefinition Height="20" />
    <RowDefinition Height="30" />
</Grid.RowDefinitions>
<Grid.ColumnDefinitions>
    <ColumnDefinition Width="50" />
    <ColumnDefinition />
</Grid.ColumnDefinitions>
```

10 行（`Auto/10/.../20/30`）× 2 列（**标签列固定 50**）。页面 `d:DesignWidth="317.6"`、`Margin="0,0,0,-2"`（左栏登录区实际宽度即 300 左栏扣掉 PanLogin 的 Margin 20,0 后约 260，DesignWidth 317.6 供设计器参考）。

元素：账号/密码 `MyTextBox Height=28`（`:69, :71`）；两个「编辑/登出」的 `MyIconButton Height=14 Opacity=0`（`:24-37`，在行 4 标签列与列 2，TooltipPlacement Center +32 偏移）；注册链接 `MyTextButton FontSize=13, Padding=20,0,0,0, Margin=0,12,2,0`（`:73-76`）；返回/登录按钮 `Width=50`，返回 `Margin="-100,0,0,0"`、登录 `Margin="20,0,0,0"`（`:89-95`）—— **两个 50 宽按钮靠负/正 Margin 拉开间距、被父容器居中**。

`PanOAuth`（`:38-68`）：Collapsed 默认，图标 `Path Width=40 Opacity=0.7`（内置人物几何图形），`BtnOAuth MyButton Height=28 Width=120 ColorType=Highlight`，底部双链接 Grid（列 `Auto/30/Auto`，整体 `Opacity=0.3, Margin=2,30,2,0`）。

### 5.2 密码登录 ⇄ OAuth 模式切换动画（真实出现处）

```csharp
// PageLoginAuth.xaml.cs:220-256
var animations = new List<ModAnimation.AniData>();
if (wasOAuth || !_loginModeInitialized)
{
    foreach (var element in oldElements)
    {
        if (element.Visibility == Visibility.Visible)
            animations.Add(ModAnimation.AaOpacity(element, -element.Opacity, 90));
    }
}

animations.Add(ModAnimation.AaCode(() =>
{
    foreach (var element in oldElements)
    {
        element.Visibility = Visibility.Collapsed;
        element.Opacity = 1d;
    }

    foreach (var element in newElements)
    {
        element.Visibility = ReferenceEquals(element, BtnLink) && !_hasRegisterLink
            ? Visibility.Collapsed
            : Visibility.Visible;
        element.Opacity = 0d;
    }
}, after: true));

foreach (var element in newElements)
{
    var targetOpacity = ReferenceEquals(element, BtnBackOAuth) || ReferenceEquals(element, PanPasswordLinks)
        ? 0.3d
        : 1d;
    animations.Add(ModAnimation.AaOpacity(element, targetOpacity, 130, 20,
        new ModAnimation.AniEaseInFluent()));
}

ModAnimation.AniStart(animations, "Profile Authentication Mode");
```

**表单内模式切换的通用套路**：旧元素 90ms 淡出 → `after:true` 一次性交换 Visibility/Opacity → 新元素 130ms/20ms 延迟淡入（InFluent），部分元素（返回-OAuth、密码模式底部链接）目标透明度 0.3 形成次要按钮层级。按钮的目标态可见性还受 OAuth 支持检测控制（`_UpdateOAuthEntryVisibility`，`:259-264`，`BtnPasswordWebsite` 的 ColumnSpan 在 1/3 间切换）。

### 5.3 返回主页与导航

```csharp
// PageLoginAuth.xaml.cs:79-86
private void BtnBack_Click(object sender, EventArgs e)
{
    ProfileService.IsCreatingProfile = false;
    _authServerUrl = "";
    TextName.Text = null;
    TextPass.Password = null;
    ModMain.frmLaunchLeft.RefreshPage(true);
}
```

返回 = 清状态 + `frmLaunchLeft.RefreshPage(true)`（走 `PageLaunchLeft.PageChange` 的 100ms 淡入淡出换 PanLogin 子页）。登录成功也走它（`:147`, `:299-302`）。OAuth 轮询 → Yggdrasil Connect：先 GET 服务器 metadata 找 `feature.openid_configuration_url` → discovery → clientId（内置或 `shared_client_id`），再交给 `ProfileUi.ShowDeviceCodeLoginAsync`（弹出第 4 节的 MyMsgLogin）。

预设服务器：`DefaultAuthServer = "https://littleskin.cn/api/yggdrasil"`（`:23`），`PredefinedAuthServers` 字典（LittleSkin/自定义，`:25-29`）。拖入服务器通过静态字段 `draggedAuthServer` / `draggedAuthServerOAuthSupported`（`:19-20, :57-61`），并在 Reload 里异步探测 OAuth 支持。

**一句话摘要**：50px 标签列 + 10/20/30 间距行的密码登录表单，密码 ⇄ OAuth 双模式靠 90ms 淡出+130ms 淡入的元素组切换，返回与成功统一调 frmLaunchLeft.RefreshPage。

---

## 6. PageLoginMs.xaml + .cs（微软正版登录弹层页）

### 6.1 布局（全文件就一个 Grid）

```xml
<!-- PageLoginMs.xaml:8-44 -->
<Grid x:Name="PanEmpty" Margin="0,10,0,0">
    <Grid.ColumnDefinitions>
        <ColumnDefinition Width="1*" />
        <ColumnColumn Width="Auto" />
    </Grid.ColumnDefinitions>
    <Grid.RowDefinitions>
        <RowDefinition Height="Auto" />
        <RowDefinition Height="25" />
        <RowDefinition Height="Auto" />
        <RowDefinition Height="Auto" />
        <RowDefinition Height="Auto" />
    </Grid.RowDefinitions>
    <Path Data="M660.338 528.065c63.61-46.825 ..." Fill="{DynamicResource ColorBrush2}" Opacity="0.7" Width="40"
          Stretch="Uniform" Grid.ColumnSpan="2" Margin="4,0,0,0" />
    <local:MyButton Text="..." x:Name="BtnLogin" ColorType="Highlight" Height="28" Width="100" Margin="0,0,0,0" Grid.Row="2" Grid.Column="0" />
    <Grid Grid.Row="4" Grid.ColumnSpan="2" Opacity="0.3" Margin="2,30,2,0" HorizontalAlignment="Center">
        ...两个 MyTextButton（购买/官网，走 CustomEventService OpenUrl）...
    </Grid>
    <local:MyTextButton x:Name="BtnBack" Text="..." Grid.Row="5" Grid.ColumnSpan="2"
                        HorizontalAlignment="Center" Margin="0,60,0,0" Opacity="0.3" />
```

`d:DesignWidth="302.4"`。图标 40 宽 Opacity 0.7（与 PageLoginAuth 复用同一 Path Data，人形图标），主按钮 28x100 Highlight，底部链接 Opacity 0.3、返回链接 `Margin=0,60,0,0 Opacity=0.3`。

### 6.2 导航与进度按钮

```csharp
// PageLoginMs.xaml.cs:18-22
private void BtnBack_Click(object sender, EventArgs e)
{
    ProfileService.IsCreatingProfile = false;
    ModBase.RunInUi(() => ModMain.frmLaunchLeft.RefreshPage(true));
}
```

登录（`:24-100`）：禁用按钮 + 隐藏返回钮，**按钮文字变百分比进度** `Lang.Number(loader.Progress, "P0")`（50ms 轮询一次，`:39-41`）；成功 → `RefreshPage(true)`；失败恢复档案选择并按消息前缀 `$` 分级提示。**把进度文案写进主按钮** 是 PCL2 的省 ProgressBar 技巧，同模式见 `PageLoginAuth.BtnLogin_Click:140`。

**一句话摘要**：居中图标 + 28x100 高亮按钮 + 0.3 透明度次级链接的极简空态页，登录进度直接显示在按钮文字上，返回仍是 RefreshPage(true)。

---

## 7. PageLoginOffline.xaml + .cs（离线登录弹层页）

### 7.1 布局

```xml
<!-- PageLoginOffline.xaml:8-23 -->
<Grid.RowDefinitions>
    <RowDefinition Height="Auto" />
    <RowDefinition Height="10" />
    <RowDefinition Height="Auto" />
    <RowDefinition Height="30" />
    <RowDefinition Height="Auto" />
    <RowDefinition Height="10" />
    <RowDefinition Height="Auto" />
    <RowDefinition Height="50" />
    <RowDefinition Height="Auto" />
    <RowDefinition Height="30" />
</Grid.RowDefinitions>
<Grid.ColumnDefinitions>
    <ColumnDefinition Width="50" />
    <ColumnDefinition />
</Grid.ColumnDefinitions>
```

10 行（`Auto/10/Auto/30/Auto/10/Auto/50/Auto/30`）× 50+1* 两列。UUID 三选一区（`:30-48`）：Grid `Margin=-40,0,0,0` 居中，三列各 **85** 宽，`MyRadioBox Height=22`。

底部两按钮（`:53-57`）用**负 Margin** 上移：`BtnBack Width=50 Margin=-100,-40,0,40`、`BtnLogin Width=50 Margin=20,-40,0,40`（隐藏在 Row8 的 50 高缓冲行里，靠 -40 上摸到 Row6 的内容）。

### 7.2 行为与返回

```csharp
// PageLoginOffline.xaml.cs:22-26
private void BtnBack_Click(object sender, EventArgs e)
{
    ProfileService.IsCreatingProfile = false;
    ModBase.RunInUi(() => ModMain.frmLaunchLeft.RefreshPage(true));
}
```

`RadioUuid_Checked`（`:28-40`）：选「自定义」时显示 UUID 输入框（`TextUuid/TextUuidTitle` 初始 Collapsed）。创建校验：玩家 ID `^[A-z0-9_]{3,16}$`（不合规先弹 MyMsgBox 询问，`:46-51`）；自定义 UUID 去 `-` 后 `^[a-fA-F0-9]{32}$`（`:57-63`）；档案 UUID 三来源：自定义 / 离线 legacy / 离线标准。创建后 `ProfileService.Add` + Hint + `RefreshPage(true)`（`:87-90`）。

**一句话摘要**：50 标签列 + 22 高单选三列 85 宽的 UUID 选择表单，底部双按钮负 Margin 上移，校验用两个正则，创建即回主页。

---

## 8. PageLoginProfile.xaml + .cs（档案列表弹层页）

### 8.1 布局（MVVM + ItemsControl）

```xml
<!-- PageLoginProfile.xaml:11-40 -->
<Grid.RowDefinitions>
    <RowDefinition Height="Auto" />
    <RowDefinition Height="Auto" />
    <RowDefinition Height="10" />
    <RowDefinition Height="*" />
    <RowDefinition Height="10" />
    <RowDefinition Height="Auto" />
    <RowDefinition Height="20" />
</Grid.RowDefinitions>

<local:MyHint x:Name="HintSelect" Margin="0,10,0,0" Theme="Blue" Text="..." Grid.Row="0" CanClose="True"
               RelativeSetup="HintProfileSelect" />
<local:MyHint x:Name="HintCreate" ... Grid.Row="0" Visibility="Collapsed" />
<local:MyHint x:Name="HintMicrosoft" ... Theme="Yellow" Grid.Row="1" Visibility="Collapsed" />

<local:MyScrollViewer Grid.Row="3" MaxHeight="300" Margin="10,0,10,0">
    <!-- 世界需要 MVVM -->
    <ItemsControl ItemsSource="{Binding ProfileCollection}">
        <ItemsControl.ItemTemplate>
            <DataTemplate>
                <local:MyListItem Margin="8,2,10,2"
                                  Title="{Binding Username}" Info="{Binding Info}"
                                  Type="Clickable" Logo="{Binding Logo}" SvgIcon="{Binding SvgIcon}" Tag="{Binding Profile}"
                                  Click="SelectProfile" ContentHandler="ProfileContMenuBuild" />
            </DataTemplate>
        </ItemsControl.ItemTemplate>
    </ItemsControl>
</local:MyScrollViewer>

<local:MyCard Grid.Row="5" HorizontalAlignment="Center" x:Name="PanButtons" Opacity="10"
              CornerRadius="5" Margin="0,0,4,0">
    <StackPanel Orientation="Horizontal" Margin="10,3,0,3">
        <local:MyIconButton Height="24" Margin="0,0.5,9,0" x:Name="BtnNew" ... LogoScale="1.08" SvgIcon="lucide/user-plus" />
```

7 行（`Auto/Auto/10/*/10/Auto/20`）。列表容器是 `MyScrollViewer + ItemsControl + DataTemplate`（**不 ListView 不 DataGrid**），`MyListItem Margin=8,2,10,2`，`MaxHeight=300` 限高滚动。注释「世界需要 MVVM」表明这页是整个登录层里唯一的 MVVM 页：`ObservableCollection<ProfileItem>` + `DataContext={RelativeSource Self}`（`:7`）。底部新建按钮卡 `MyCard CornerRadius=5 Opacity=10`（**Opacity=10 是有意为之的「常显」满透明卡片**，配合 MyCard 的内部透明度逻辑）。

`ContentHandler="ProfileContMenuBuild"`（`:36`）是列表项的**延迟构建右侧按钮**钩子 —— 实现在 cs 里按档案类型动态生成不同按钮组（ Offline：改 UUID/删除；其他：复制 UUID/删除，`PageLoginProfile.xaml.cs:120-154`），每个 `MyIconButton` 都设 `Placement=Center, VerticalOffset=30, HorizontalOffset=2`。

### 8.2 选择与刷新

```csharp
// PageLoginProfile.xaml.cs:101-118
private void SelectProfile(object sender, MouseButtonEventArgs e)
{
    var item = (MyListItem)sender;
    var tag = (McProfile)item.Tag;
    ProfileService.Select(tag);
    ModBase.Log($"[Profile] 选定档案: {tag.UserName}, 以 {tag.ProfileType} 方式验证");

    // 清除登录验证缓存，确保使用新档案的验证信息
    ModLaunch.mcLoginMsLoader.State = ModBase.LoadState.Waiting;
    ModLaunch.mcLoginAuthLoader.State = ModBase.LoadState.Waiting;
    ModLaunch.mcLoginLegacyLoader.State = ModBase.LoadState.Waiting;

    ModBase.RunInUi(() =>
    {
        ModMain.frmLaunchLeft.RefreshPage(true);
        ModMain.frmLaunchLeft.BtnLaunch.IsEnabled = true;
    });
}
```

选中档案 → 切换登录页（`RefreshPage(true)`，因有当前档案会切到 ProfileSkin）+ 启动按钮可用。头像 Logo 优先用缓存文件 `Cache\Skin\Head\{SkinHeadId}.png`，没有则 `SvgIcon="lucide/user"`（`:79-89`）。`Reload()`（`:28-36`）每次 Loaded 时刷新列表并把 `frmLoginProfileSkin` 置空。

**一句话摘要**：MVVM 的 ItemsControl 档案列表（MaxHeight=300 滚动），MyListItem 模板带头像/名字/验证信息，选中后清三个登录 Loader 缓存并切到皮肤页。

---

## 9. PageLoginProfileSkin.xaml + .cs（已登录档案展示弹层页）

### 9.1 布局

```xml
<!-- PageLoginProfileSkin.xaml:9-29 -->
<Grid Margin="0,0,0,0" Background="{StaticResource ColorBrushTransparent}" Name="PanData">
    <Grid.ColumnDefinitions>
        <ColumnDefinition Width="34" />
        <ColumnDefinition />
        <ColumnDefinition Width="34" />
    </Grid.ColumnDefinitions>
    <Grid.RowDefinitions>
        <RowDefinition Height="80" />
        <RowDefinition Height="Auto" MinHeight="30" />
        <RowDefinition />
    </Grid.RowDefinitions>
    <StackPanel Grid.Column="1" Grid.Row="1" VerticalAlignment="Top">
        <local:MySkin HorizontalAlignment="Center" VerticalAlignment="Top" x:Name="Skin" HasCape="False"
                      Margin="0,0,0,10" IsHitTestVisible="False" />
        <TextBlock Name="TextName" Text="Username" Margin="8,0" FontSize="16" HorizontalAlignment="Center"
                   TextTrimming="CharacterEllipsis" />
        <TextBlock Name="TextType" Text="AuthType" Margin="8,4,8,5" FontSize="12" HorizontalAlignment="Center"
                   TextTrimming="CharacterEllipsis" Foreground="{DynamicResource ColorBrushGray4}" />
    </StackPanel>
    <local:MyCard Grid.Column="1" Grid.Row="2" HorizontalAlignment="Center" x:Name="PanButtons" Opacity="0"
                  CornerRadius="5" Margin="0,8,0,0">
        <StackPanel Orientation="Horizontal" Margin="10,3,9,3">
            <local:MyIconButton Height="24" Margin="0,0.5,9,0" x:Name="BtnSkin" ... LogoScale="1.08" SvgIcon="lucide/shirt">
                <local:MyIconButton.ContextMenu>...</local:MyIconButton.ContextMenu>
```

3 列（**两侧各 34 留白**）× 3 行（`80 / Auto(MinHeight=30) / 1*`）。中央列：64x64 MySkin（`IsHitTestVisible=False`，本页皮肤不可点，点击穿透到 PanData）+ 名字 FontSize=16 + 类型 FontSize=12。**操作按钮卡 `Opacity="0"` 默认隐藏，悬停才出现**。

三个 `MyIconButton`（Height=24，LogoScale 1.08/1.1/1.15）各自带 ContextMenu（`HorizontalOffset=10 VerticalOffset=18`）：皮肤（换肤/保存/刷新/披风）、编辑（改密码/改 ID）、切换档案（直接 Click）。

### 9.2 悬停出现/消失动画（真实出现处）

```csharp
// PageLoginProfileSkin.xaml.cs:58-70
private void ShowPanel(object sender, MouseEventArgs e)
{
    ModAnimation.AniStart(ModAnimation.AaOpacity(PanButtons, 1d - PanButtons.Opacity, 120),
        "PageLoginProfileSkin Button");
}

private void HidePanel(object sender, EventArgs e)
{
    if (BtnEdit.ContextMenu.IsOpen || BtnSkin.ContextMenu.IsOpen || PanData.IsMouseOver)
        return;
    ModAnimation.AniStart(ModAnimation.AaOpacity(PanButtons, -PanButtons.Opacity, 120),
        "PageLoginProfileSkin Button");
}
```

120ms 透明度淡入淡出；隐藏前检查 ContextMenu 是否打开、鼠标是否还在 PanData 上，**避免菜单开着时按钮消失**。`MenuAccountOptions_Closed`（`:72-75`）在菜单关闭后再触发隐藏，形成完整的事件闭环。

### 9.3 皮肤加载与切换档案

`Reload()`（`:26-53`）按档案类型选三个 loader 之一（`PageLaunchLeft.skinMs / skinAuth / skinLegacy`，均为 `LoaderTask<EqualableList<string>, string>`，`PageLaunchLeft.xaml.cs:831-1032`），`Skin.loader.Start(isForceRestart: true)`，微软档案显示编辑钮、离线隐藏。

```csharp
// PageLoginProfileSkin.xaml.cs:117-125
// 选择档案
private void ChangeProfile(object sender, EventArgs e)
{
    ProfileService.Select(null);
    ModBase.RunInUi(() =>
    {
        ModMain.frmLaunchLeft.RefreshPage(true);
        ModMain.frmLaunchLeft.BtnLaunch.IsEnabled = false;
    });
}
```

「切换档案」= 取消选择 + 回 Profile 列表页 + 禁用启动钮（与 `PageLoginProfile.SelectProfile` 完全对称）。

**一句话摘要**：3×3 网格中央显示皮肤头像+名字+验证类型，操作按钮卡默认 Opacity=0 悬停 120ms 淡入，按档案类型路由三个皮肤 Loader，切换档案即回到列表页。

---

## 10. PageInstanceSavesLeft.xaml + .cs（存档页左栏导航）

### 10.1 布局（全文件 31 行）

```xml
<!-- PageInstanceSavesLeft.xaml:9-30 -->
<StackPanel Margin="0,12,0,0" Name="PanItem">
    <local:MyListItem x:Name="ItemInfo" IsScaleAnimationEnabled="False" Checked="True" Type="RadioBox" Tag="0"
                       MinPaddingRight="35" Height="36" VerticalAlignment="Top" Title="..."
                      LogoScale="1"
                      SvgIcon="lucide/info" />
    <local:MyListItem x:Name="ItemDatapack" Title="..." IsScaleAnimationEnabled="False" Type="RadioBox" Tag="1"
                      MinPaddingRight="35" Height="36" VerticalAlignment="Top" LogoScale="0.91"
                      SvgIcon="lucide/file-archive">
        <local:MyListItem.Buttons>
            <x:Array Type="{x:Type local:MyIconButton}">
                <local:MyIconButton Tag="2" ToolTip="..." ToolTipService.Placement="Right"
                                    ToolTipService.InitialShowDelay="200" ToolTipService.VerticalOffset="-1"
                                    Click="RefreshButton_Click" LogoScale="0.85"
                                    SvgIcon="lucide/refresh-cw" />
            </x:Array>
        </local:MyListItem.Buttons>
    </local:MyListItem>
    <TextBlock Text="..." Margin="13,6,5,4" Opacity="0.6" FontSize="12" />
    <local:MyListItem x:Name="BtnOpenFolder" Title="..." IsScaleAnimationEnabled="False" Type="RadioBox"
                      MinPaddingRight="35" Height="36" VerticalAlignment="Top" LogoScale="0.8"
                      SvgIcon="lucide/folder-open" />
</StackPanel>
```

**PCL2 左栏导航列表的标准写法**：`StackPanel` + N 个 `MyListItem Type="RadioBox"`（单选语义），`Tag` 存页面编号，`Checked=True` 是默认项，`IsScaleAnimationEnabled="False"` 关掉单项缩放动画（列表不需要），`Height=36`、`MinPaddingRight=35`（给右侧数字徽标/按钮留位）。分组小标题是普通 `TextBlock Margin=13,6,5,4 Opacity=0.6 FontSize=12`。图标用 `SvgIcon="lucide/xxx"`（lucide 矢量图标名）+ `LogoScale` 微调（1/0.91/0.8/0.85）。

`MyListItem.Buttons` 是 `x:Array` 写法的**列表项内嵌按钮**（刷新按钮 Tag=2，TooltipPlacement Right，InitialShowDelay 200）。

### 10.2 页面切换与导航

```csharp
// PageInstanceSavesLeft.xaml.cs:47-51
private void PageCheck(object sender, ModBase.RouteEventArgs e)
{
    if (sender is MyListItem item && item.Tag is not null)
        PageChange((FormMain.PageSubType)ModBase.Val(item.Tag));
}
```

```csharp
// PageInstanceSavesLeft.xaml.cs:82-104
public void PageChange(FormMain.PageSubType id)
{
    if (pageID == id)
        return;
    ModAnimation.AniControlEnabled += 1;
    try
    {
        PageChangeRun((MyPageRight)PageGet(id));
        pageID = id;
    }
    ...
```

`PageGet`（`:53-77`）懒创建两个右栏子页（`VersionSavesInfo` / `VersionSavesDatapack`，缓存在 `ModMain.frmInstanceSavesInfo/Datapack`），`PageChangeRun` 见第 0.1 节（130ms+30ms 的右栏切换）。`Refresh(FormMain.PageSubType)`（`:140-158`）支持外部按子类型刷新（数据包页）。`currentSave` 静态字段（`:10`）是整个存档组的共享上下文（当前存档文件夹路径）。

**一句话摘要**：StackPanel + RadioBox 语义 MyListItem（36 高、Tag 存页号）的存档页左栏，勾选即切右栏子页，刷新按钮内嵌在列表项 Buttons 数组里。

---

## 11. PageInstanceSavesInfo.xaml + .cs（存档详情右栏页）

### 11.1 布局

```xml
<!-- PageInstanceSavesInfo.xaml:8-31 -->
<local:MyScrollViewer VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled" x:Name="PanBack">
    <StackPanel Margin="25,10,25,10" x:Name="PanMain">
        <local:MyHint x:Name="Hintversion1_9" Theme="Yellow" Visibility="Collapsed" Margin="0,5,0,0" />
        <local:MyHint x:Name="Hintversion1_8" Theme="Yellow" Visibility="Collapsed" Margin="0,5,0,0" />
        <local:MyHint x:Name="Hintversion1_3" Theme="Yellow" Visibility="Collapsed" Margin="0,5,0,0" />
        <local:MyCard Margin="0,15,0,0" Title="..." x:Name="PanContent">
            <Grid Margin="15,35,15,15" x:Name="PanList">
                <Grid.ColumnDefinitions>
                    <ColumnDefinition SharedSizeGroup="TextBlock" Width="Auto" />
                    <ColumnDefinition Width="24" />
                    <ColumnDefinition Width="Auto" />
                </Grid.ColumnDefinitions>
            </Grid>
        </local:MyCard>
        <local:MyCard Margin="0,15,0,0" Title="..." x:Name="PanSettings" Visibility="Collapsed">
            <Grid Margin="15,35,15,15" x:Name="PanSettingsList">
                ...同样的三列定义...
            </Grid>
        </local:MyCard>
    </StackPanel>
</local:MyScrollViewer>
```

**「键-值表」的标准容器**：`MyCard` 内 `Grid` 三列 `Auto / 24 / Auto`，第一列 `SharedSizeGroup="TextBlock"` 让所有行的标签列同宽对齐（Grid.IsSharedSizeScope 在 PageLaunchRight/Datapack 的 StackPanel 上开启）。卡片内容 Margin=15,35,15,15，卡片间距 `Margin=0,15,0,0`，Hint 条 `Margin=0,5,0,0`。

### 11.2 动态行构建（cs 生成表格）

```csharp
// PageInstanceSavesInfo.xaml.cs:251-300
private void AddInfoRow(string head, string content, bool isSeed = false, string? versionName = null)
{
    var headBlock = new TextBlock { Text = head, Margin = new Thickness(0d, 3d, 0d, 3d) };
    var contentStack = new StackPanel { Orientation = Orientation.Horizontal };

    if (isSeed && content != Lang.Text("Instance.Saves.Info.GetFailed"))
    {
        var seedBtn = new MyTextButton { Text = content, Margin = new Thickness(0d, 3d, 0d, 3d) };
        seedBtn.Click += ...复制到剪贴板...;
        contentStack.Children.Add(seedBtn);

        var chunkbaseBtn = new MyIconButton
        {
            SvgIcon = "lucide/external-link",
            Width = 22d,
            Height = 22d,
            ToolTip = ...,
        };
        chunkbaseBtn.Click += (_, _) => OpenChunkbase(content, versionName);
        contentStack.Children.Add(chunkbaseBtn);
    }
    ...
    PanList.Children.Add(headBlock);
    PanList.Children.Add(contentStack);
    var rowDef = new RowDefinition();
    PanList.RowDefinitions.Add(rowDef);
    var rowIndex = PanList.RowDefinitions.IndexOf(rowDef);
    Grid.SetRow(headBlock, rowIndex);
    Grid.SetColumn(headBlock, 0);
    Grid.SetRow(contentStack, rowIndex);
    Grid.SetColumn(contentStack, 2);
}
```

行高全部 Auto，行内元素 Margin=0,3,0,0。**种子行特殊**：值是可点击复制的 `MyTextButton` + 22x22 的 Chunkbase 外链按钮。

设置区（`BuildAllowCommandsSetting/BuildDifficultySetting`，`:115-228`）：`MyComboBox Width=100` + `MyCheckBox Margin=10,0,0,0` 放在水平 StackPanel 里；`AddSettingRow`（`:302-315`）每行后追加一条 **8px 高的间距行**（`RowDefinition Height=8`）。

数据由 `SaveManager.LoadSaveAsync(PageInstanceSavesLeft.currentSave, ct)` 异步读取（`:54`），带 `CancellationTokenSource` 防并发（`:39-42`）与 `SemaphoreSlim WriteLock`（`:18`）串行化写操作；老版本存档（VersionId null 或 < `DataVersionBoundaries._17w47a`）会隐藏数据包入口（`:56-57`）并显示三种黄色版本提示之一。无动画相关代码（本页切换走通用 PageOnEnter）。

**一句话摘要**：SharedSizeGroup 三列键值表 + 8px 间距行的存档详情页，种子行可复制可外链 Chunkbase，设置区 ComboBox+CheckBox 异步写回存档。

---

## 12. PageInstanceSavesDatapack.xaml + .cs（数据包管理右栏页，66KB）

### 12.1 布局骨架

```xml
<!-- PageInstanceSavesDatapack.xaml:8-51 -->
<Grid>
    <Grid x:Name="PanAllBack">
        <local:MyScrollViewer VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled" x:Name="PanBack">
            <StackPanel x:Name="PanMain" Margin="25,10,25,10" Grid.IsSharedSizeScope="True">
                <local:MySearchBox Margin="0,15" HintText="..." x:Name="SearchBox" />
                <local:MyCard Margin="0,0,0,15" x:Name="PanManage">
                    <WrapPanel Margin="15,8,0,15">
                        <local:MyButton x:Name="BtnManageOpen" MinWidth="110" Text="..." Padding="13,7"
                                        Margin="0,7,15,0" HorizontalAlignment="Left" ColorType="Highlight" />
                        <local:MyButton x:Name="BtnManageInstall" MinWidth="110" ... Padding="13,7" Margin="0,7,15,0" ... />
                        <local:MyButton x:Name="BtnManageDownload" MinWidth="110" ... Padding="13,7" Margin="0,7,15,0" ... />
                        <local:MyButton x:Name="BtnManageSelectAll" MinWidth="110" ... Padding="13,7" Margin="0,7,15,0" ... />
                        <local:MyButton x:Name="BtnManageInfoExport" MinWidth="110" ... Padding="13,7" Margin="0,7,15,0" ... />
                    </WrapPanel>
                </local:MyCard>
                <local:MyCard x:Name="PanListBack" VerticalAlignment="Top" Opacity="0" Margin="0,0,0,14" Title=" "
                              MinHeight="55">
                    <StackPanel x:Name="PanFilter" Margin="15,13,0,0" Orientation="Horizontal"
                                VerticalAlignment="Top" HorizontalAlignment="Left" Height="28">
                        <local:MyRadioButton Tag="0" ColorType="Highlight" VerticalAlignment="Center" Margin="2,0"
                                             Text="..." x:Name="BtnFilterAll" Checked="True" />
                        ... Tag=1/2/3/4 的另外四个筛选单选 ...
                    </StackPanel>
                    <StackPanel Margin="0,13,15,0" Orientation="Horizontal" VerticalAlignment="Top"
                                HorizontalAlignment="Right" Height="28">
                        <local:MyIconTextButton x:Name="BtnSort" Text="..." SvgIcon="lucide/arrow-up-down" />
                    </StackPanel>
                    <StackPanel Margin="20,48,18,22" Name="PanList" VerticalAlignment="Top" />
                </local:MyCard>
            </StackPanel>
        </local:MyScrollViewer>
        <local:MyCard HorizontalAlignment="Center" VerticalAlignment="Center" Margin="40" x:Name="PanEmpty">
            ...空态：标题 FontSize=19、2px 分隔线、三个 Height=35 MinWidth=130 按钮...
        </local:MyCard>
    </Grid>
    <local:MyCard ... Margin="40,0" x:Name="PanLoad" UseAnimation="False">
        <local:MyLoading Text="..." Margin="20,20,20,17" x:Name="Load" HorizontalAlignment="Center" ... />
    </local:MyCard>
    <local:MyCard x:Name="CardSelect" Visibility="Collapsed" Opacity="0"
                  HorizontalAlignment="Center" VerticalAlignment="Bottom" Margin="25,25,25,0" UseAnimation="False">
        <local:MyCard.RenderTransform>
            <TranslateTransform x:Name="TransSelect" Y="-10" />
        </local:MyCard.RenderTransform>
        <TextBlock x:Name="LabSelect" Text="" ... Margin="9" Foreground="{DynamicResource ColorBrush2}" />
        <StackPanel Orientation="Horizontal" Margin="5,28,5,5">
            <local:MyIconTextButton x:Name="BtnSelectUpdate" ... LogoScale="1" SvgIcon="lucide/upload" />
            <local:MyIconTextButton x:Name="BtnSelectEnable" ... LogoScale="1.05" SvgIcon="lucide/circle-check" />
            <local:MyIconTextButton x:Name="BtnSelectDisable" ... LogoScale="1" SvgIcon="lucide/circle-minus" />
            <local:MyIconTextButton x:Name="BtnSelectFavorites" ... LogoScale="1" SvgIcon="lucide/heart" />
            <local:MyIconTextButton x:Name="BtnSelectShare" ... LogoScale="1" SvgIcon="lucide/share-2" />
            <local:MyIconTextButton x:Name="BtnSelectDelete" ... LogoScale="0.96" SvgIcon="lucide/trash-2" />
            <local:MyIconTextButton x:Name="BtnSelectCancel" ... LogoScale="0.8" SvgIcon="lucide/x" />
        </StackPanel>
    </local:MyCard>
</Grid>
```

四层 Z 序（同在根 Grid 下）：`PanAllBack`（滚动列表 + 空态 PanEmpty）→ `PanLoad`（加载中，`UseAnimation="False"`）→ `CardSelect`（底部多选操作条，`Visibility=Collapsed Opacity=0`，`TranslateTransform Y=-10`）。**多选模式时 `PanListBack.Margin` 底部从 15 变 95 给底栏让位**（cs `:477`：`new Thickness(0d, 0d, 0d, selected ? 95 : 15)`）。

工具栏 WrapPanel：5 个 `MyButton MinWidth=110, Padding=13,7, Margin=0,7,15,0`（打开文件夹是 Highlight 色）。筛选条与排序条**分列列表卡左右两侧**（`Margin=15,13,0,0` vs `Margin=0,13,15,0`，都 Height=28），筛选下方的列表容器 `PanList Margin=20,48,18,22`。

空态卡（`:52-69`）：`Margin=20,17` 内容，`TxtEmptyTitle FontSize=19, Margin=0,0,0,9`，`Rectangle Height=2` 分隔线，描述 `Margin=10,10,10,0`，三按钮 WrapPanel `Margin=10,20,10,5`，按钮 `Height=35 MinWidth=130 Margin=5,0 Padding=12,0`。

### 12.2 选中态底栏动画（真实出现处，全部数值）

```csharp
// PageInstanceSavesDatapack.xaml.cs:489-500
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
    }, "Datapack Sidebar");
```

**三段式跳跃**：淡入 60ms → 上移到 -27（120ms OutFluent Weak）→ **回弹 +3（150ms 延迟 120ms InoutFluent）→ 归位 -1（90ms 延迟 270ms）** —— 底栏出现时「跳一下」的果冻感来自这三段连续 TranslateY。

```csharp
// PageInstanceSavesDatapack.xaml.cs:509-517
// 隐藏动画
ModAnimation.AniStart(
    new[]
    {
        ModAnimation.AaOpacity(CardSelect, -CardSelect.Opacity, 90),
        ModAnimation.AaTranslateY(CardSelect, -10 - TransSelect.Y, 90,
            ease: new ModAnimation.AniEaseInFluent(ModAnimation.AniEasePower.Weak)),
        ModAnimation.AaCode(() => CardSelect.Visibility = Visibility.Collapsed, after: true)
    }, "Datapack Sidebar");
```

隐藏：90ms 淡出 + 落回 -10（InFluent Weak）+ `after:true` 收起。数量不增加时跳过动画（`:481-485` 的 `bottomBarShownCount` 记忆）。无动画模式（`AniControlEnabled != 0`）直接定格 `Opacity=1, TransSelect.Y=-25` 或 `Collapsed/0/-10`（`:519-535`）。

### 12.3 列表项构建与按钮组

```csharp
// PageInstanceSavesDatapack.xaml.cs:249-261
var newItem = new MyLocalCompItem
{
    SnapsToDevicePixels = true,
    Entry = entry,
    buttonHandler = BuildLocalCompItemBtnHandler,
    Checked = selectedDatapacks.Contains(entry.RawPath)
};
newItem.CurrentSwipe = currentSwipSelect;
newItem.Tags = entry.Tags;
entry.OnCompUpdate += _ => newItem.Refresh();
```

`BuildLocalCompItemBtnHandler`（`:271-330`）按状态生成右侧按钮组：`Fine`（正常）→ `[详情, 打开, 禁用, 删除]`；`Disabled` → `[详情, 打开, 启用, 删除]`；其他 → `[详情, 打开, 删除]`。按钮全是 `MyIconButton`，Tooltip 统一 `Placement=Center, VerticalOffset=30, HorizontalOffset=2`，`LogoScale` 1.0/1.05。`sender.MouseRightButtonUp += Info_Click`（`:297`）—— **右键也能开详情**；`newItem.Changed += CheckChanged` 监听选中变化；`Click` 切换选中（`:277-281`）。还带 `MyLocalCompItem.SwipeSelect`（`:55, :59` 的 `currentSwipSelect`）滑动多选。

`RefreshUI`（`:335-382`）负责筛选+排序+重建列表，其中 `ModStyle.MinecraftFormatter.SetColorfulTextLab(item.LabTitle.Text, item.LabTitle, ThemeService.IsDarkMode)`（`:364-367`）给标题上「Minecraft 物品名渐变色」。过滤、排序（`DoSort` `:963-998`，4 种：文件名/资源名/添加时间/文件大小，全 `OrdinalIgnoreCase`，`sortLock` 串行化）都在 UI 线程批量操作并用 `AniControlEnabled += 1` 暂停动画。

搜索（`SearchRun`，`:1653-1695`）：构造 `SearchEntry` 列表，名字/文件名权重 1.0、翻译名 1.0、描述 0.4、版本 0.2、标签拼接 0.2；`ModBase.Search(queryList, text, MaxLocalSearchDepth, 0.35d)`（`:1686`）—— 0.35 是本地搜索的相似度阈值。

### 12.4 启用/禁用/更新/删除/导航

- **启用/禁用 = 文件名加/去 `.disabled` 后缀**（`ToggleDatapacks`，`:1075-1171`）：`FileSystem.Rename(path, path + ".disabled")`，冲突弹 MyMsgBox，失败整表重刷；Loader/output/UI 三处同步替换实体。
- 更新（`UpdateResource`，`:1218-1398`）：`TryGetSafeDatapackUpdateFileName` + `TryBuildDatapackUpdatePath` 双重路径校验（防穿越，`:1189-1216`）→ `LoaderDownload`（ProgressWeight = 数量×1.5）→ 回收站删旧文件 + Move 新文件（LoaderCombo）→ 任务栏加 loader 并 `BtnExtraDownload.Ribble()`。
- 删除（`DeleteDatapacks`，`:1407-1511`）：Shift 直删否则进回收站；删后三种 Hint 文案。
- 导航：`BtnManageDownload_Click` → `PageChange(PageType.Download, PageSubType.DownloadDataPack)`（`:670`）；`Info_Click` 有 Comp 信息时 → `PageChange(PageStackData{page=CompDetail, ...})`（`:1561-1566`）。
- 快捷键：frmMain 上 Ctrl+A 全选（`:779-785`），搜索框内 Ctrl+A 转焦点给 PanBack（`:787-794`）。
- 导出信息（`:677-729`）：TXT（纯文件名）或 CSV（7 列），`GetDatapackFileInfo` 缓存 FileInfo 防重复 IO，Unloaded 清缓存（`:46-49`）。

**一句话摘要**：四层 Z 序（列表+空态 / 加载中 / 底部多选条）的数据包管理页，底栏出现是 60ms 淡入 + 三段 TranslateY 跳跃（-27→+3→-1），启禁用靠 `.disabled` 后缀重命名，更新走带路径安全校验的下载+替换 Loader 链。

---

## 13. 跨文件汇总：所有真实尺寸数值（按元素归类）

### Grid 行列定义
- PageLaunchLeft PanInput：行 `Auto/*/Auto/Auto/20`，列 `Auto/20/1*/Auto/10`（`PageLaunchLeft.xaml:10-23`）
- PageLaunchLeft PanLaunching：行 `*/Auto/Auto/*/Auto`（`:57-63`）；进度条列 `69.28*/30.72*`（`:85-86`）；PanLaunchingInfo 列 `1*/Auto/15/Auto/1*` 行 4×Auto（`:99-111`）
- PageLoginAuth：行 `Auto/10/Auto/10/Auto/10/Auto/Auto/20/30` 列 `50/1*`（`PageLoginAuth.xaml:8-23`）
- PageLoginMs PanEmpty：行 `Auto/25/Auto/Auto/Auto` 列 `1*/Auto`（`PageLoginMs.xaml:9-19`）
- PageLoginOffline：行 `Auto/10/Auto/30/Auto/10/Auto/50/Auto/30` 列 `50/1*`（`PageLoginOffline.xaml:8-23`）
- PageLoginProfile：行 `Auto/Auto/10/*/10/Auto/20`（`PageLoginProfile.xaml:11-19`）
- PageLoginProfileSkin：列 `34/1*/34` 行 `80/Auto(MinHeight=30)/1*`（`PageLoginProfileSkin.xaml:10-19`）
- PageInstanceSavesInfo PanList：列 `Auto(SharedSizeGroup=TextBlock)/24/Auto`（`PageInstanceSavesInfo.xaml:15-19`）
- PageLoginAuth 底部链接 Grid：列 `Auto/30/Auto`（`PageLoginAuth.xaml:59-62, :80-83`）；PageLoginMs 同（`PageLoginMs.xaml:27-31`）

### 按钮（MyButton）
- 启动按钮：Height=54, Margin=20,0, Padding=30,0,30,15, ColorType=Highlight（`PageLaunchLeft.xaml:40-42`）
- 登录页标准按钮：Height=28, Width=50 / 100 / 120（`PageLoginAuth.xaml:54-55, :89-95`；`PageLoginMs.xaml:24-25`）
- 数据页工具钮：MinWidth=110, Padding=13,7, Margin=0,7,15,0（`PageInstanceSavesDatapack.xaml:16-25`）
- 空态按钮：Height=35, MinWidth=130, Margin=5,0, Padding=12,0（`:61-66`）
- 取消按钮：Height=35, Margin=20,0,20,20（`PageLaunchLeft.xaml:153-155`）
- 实例/更多：Height=35, Margin=0,10,10,0（`PageLaunchLeft.xaml:27-31`）

### 图标按钮（MyIconButton / MyIconTextButton）
- Height 14（Auth 编辑/登出，Opacity=0）、20x20（社区提示卡关闭钮，Margin=10）、22x22（存档页 Chunkbase 链接；主页刷新钮）、24（Profile/ProfileSkin 卡内，Margin=0,0.5,9,0）（各文件）
- LogoScale：0.8 / 0.85 / 0.91 / 1 / 1.05 / 1.08 / 1.1 / 1.15（按图标视觉重量微调，`PageInstanceSavesLeft.xaml:12-29`、`PageInstanceSavesDatapack.xaml:84-104` 等）

### 输入框 / 单选 / 复选 / 下拉
- MyTextBox：Height=28（`PageLoginAuth.xaml:69`、`PageLoginOffline.xaml:26, :51`）
- MyRadioBox：Height=22（`PageLoginOffline.xaml:36-47`），三列 85 宽
- MyRadioButton（筛选条）：Margin=2,0, Height=28 容器（`PageInstanceSavesDatapack.xaml:32-41`），cs 里再调 `LabText.Margin = (-2,0,8,0)`（`:124-125`）
- MyComboBox：Width=100（`PageInstanceSavesInfo.xaml.cs:122, :169`）
- MyCheckBox：Margin=10,0,0,0（`PageInstanceSavesInfo.xaml.cs:184`）

### 字体字号
- 23（MyMsgLogin 标题）、20（启动中标题）、19（空态标题）、16（皮肤页名字）、15（MyMsgLogin 说明文字 LineHeight=18）、13.5（皮肤页名字下类型 / 提示卡文字 / 启动中实例名）、13（登录页注册链接）、12.5（启动中信息四行 / 小知识）、12（分组小标题 / 皮肤页类型）、11（版本号）

### Margin / Padding（关键值）
- 右栏 StackPanel：25,25,25,10（`PageLaunchRight.xaml:6`）；SavesInfo/SavesDatapack：25,10,25,10
- 卡片内容：25,38,23,15（社区提示卡）、20,38,20,18（日志卡）、15,35,15,15（SavesInfo 两张卡）
- 卡片间距：Margin=0,0,0,15（右栏卡片）、Margin=0,15,0,0（SavesInfo 卡片）
- 弹窗：MyMsgLogin MinWidth=400 + Margin=25，PanMain 22,22,22,23，按钮区 150,0,8,0
- 列表项 MyListItem：8,2,10,2（Profile 列表）；SavesLeft 左栏 36 高，MinPaddingRight=35
- CardSelect：25,25,25,0（底部居中），内容 StackPanel 5,28,5,5，LabSelect Margin=9
- PanList（数据包列表容器）：20,48,18,22

### 圆角 / 阴影 / 效果
- BlurBorder CornerRadius=7（MyMsgLogin）；MyCard CornerRadius=5（PanButtons 卡 ×2）
- DropShadowEffect：BlurRadius=20, ShadowDepth=4, Opacity=0.8, RenderingBias=Performance（MyMsgLogin）；BlurRadius=10, ShadowDepth=0, Opacity=0.2（MySkin，悬停 0.8）
- DropShadowBitmapEffect：ShadowDepth=1.5, Direction=270, Opacity=0.15, Softness=0.15（启动中 StackPanel）
- ScaleTransform 初始值：PanLaunching 0.8（出现→1）；MyMsgLogin TranslateTransform Y=40 + RotateTransform -4°
- CardSelect TranslateTransform Y=-10（隐藏态）/ -25（无动画显示态）/ -27→+3→-1（跳跃序列）

---

## 14. 跨文件汇总：动画 API 模式（给抄代码的人）

PCL2 全部页面动画都走**自研 `ModAnimation.AniStart(AniData[], "命名")`**，没有用 XAML Storyboard（这 24 个文件里**零 Storyboard / 零 PlaneProjection / 零 BeginStoryboard / 零 DoubleAnimation**）。常用构造块：

| API | 作用 | 典型时长 |
|---|---|---|
| `AaOpacity(el, delta, ms, delay, ease)` | 透明度增量 | 60/80/90/100/120/150/200 |
| `AaScaleTransform(el, delta, ms, delay, ease)` | 缩放增量 | 60（微交互）/ 160 / 300 / 500 |
| `AaTranslateY(el, delta, ms, delay, ease)` | Y 位移增量 | 90/120/150 |
| `AaDouble(setter, delta, ms, delay, ease)` | 任意双值（TransformRotate.Angle 等） | 150/300 |
| `AaGridLengthWidth(colDef, delta, ms, ease)` | 进度条 Grid 列宽 | 260 |
| `AaWidth/AaHeight(el, delta, ms, ease)` | 尺寸变化 | 180 |
| `AaColor(el, dp, delta, ms, ease)` | 颜色（背景蒙版） | 200 |
| `AaCode(action, ms, after:true)` | 时序代码块（换 Children/收起） | 30–130 |
| `AniDispose(el, true)` | 卡片消失 | — |

Easing：`AniEaseOutFluent(Weak)`（出场）、`AniEaseOutBack(Weak)`（回弹，页面/弹窗出现）、`AniEaseInFluent(Weak)`（退场）、`AniEaseInoutFluent(Weak)`（震荡）。

**页面出现的固定三连**：`Visibility=Collapsed + Opacity=0 + ScaleTransform(0.8)`，出现时 `Visible → 淡入 → OutBack 缩放到 1`。容器换页固定套路：`容器淡出 → after 换 Children → 新页淡入`，换 Children 前后用 `AniControlEnabled += 1 / -= 1` 暂停动画系统。逐帧刷新型（进度条）用 100–260ms 的短动画，数据型 UI 重建时 `AniControlEnabled` 屏蔽动画。

**UI 线程纪律**：所有动画在 UI 线程起；后台线程一律 `ModBase.RunInUi/RunInUiWait/RunInNewThread`（登录页返回按钮全用 `RunInUi(() => frmLaunchLeft.RefreshPage(true))`）。

---

## 15. 导航地图（怎么回主页 / 怎么互相跳）

| 触发点 | 代码位置 | 目标 |
|---|---|---|
| 登录页全部「返回」按钮 | `PageLoginMs.xaml.cs:18-22` / `PageLoginOffline.xaml.cs:22-26` / `PageLoginAuth.xaml.cs:79-86` | `frmLaunchLeft.RefreshPage(true)`（回左栏输入态，按档案状态选 Profile/ProfileSkin 子页） |
| 档案列表选中 | `PageLoginProfile.xaml.cs:101-118` | RefreshPage(true) + BtnLaunch 可用 |
| 皮肤页「切换档案」 | `PageLoginProfileSkin.xaml.cs:117-125` | Select(null) + RefreshPage + BtnLaunch 禁用 |
| 登录子页互切 | `PageLaunchLeft.xaml.cs:728-789`（PageChange） | PanLogin.Children 换人（100ms 淡出 → 换 → 100ms/120ms 淡入） |
| 输入态 ⇄ 启动中态 | `PageLaunchLeft.xaml.cs:564-660` | PanInput ⇄ PanLaunching（500ms OutBack） |
| 实例选择/设置按钮 | `PageLaunchLeft.xaml.cs:202-207, :371-384` | frmMain.PageChange(InstanceSelect / InstanceSetup) |
| 启动钮（无实例态） | `PageLaunchLeft.xaml.cs:242-247` | PageChange(Download, DownloadInstall) |
| 右栏强制刷新/回主页 | `PageLaunchRight.xaml.cs:424-438` | ScrollToHome + Refresh，或 PageChange(Launch) |
| 存档左栏勾选 | `PageInstanceSavesLeft.xaml.cs:47-51, :82-104` | PageChangeRun 换右栏（130ms + 30ms） |
| 存档左栏刷新钮 | `PageInstanceSavesLeft.xaml.cs:130-133` | Refresh(PageSubType) |
| 数据条下载钮 | `PageInstanceSavesDatapack.xaml.cs:665-672` | PageChange(Download, DownloadDataPack) |
| 数据条详情 | `PageInstanceSavesDatapack.xaml.cs:1561-1566` | PageChange(PageStackData{CompDetail}) |

**核心导航中枢是 `PageLaunchLeft.RefreshPage(anim)`**：所有登录弹层页「返回」都汇聚到它，它再按 `ProfileService.Current` 是否存在决定显示 Profile 还是 ProfileSkin 子页。`FormMain.PageChange(PageType[, PageSubType])` 是大页面级导航，`PageLaunchLeft.PageChange(PageType, anim)` 是弹层内子页导航 —— **同名不同域，抄的时候注意区分**。
