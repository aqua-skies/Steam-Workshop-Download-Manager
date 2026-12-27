# PCL2 自绘控件与模块层源码精读

> 源码路径：`C:\tmp\PCL2\PCL-Community_PCL2\Plain Craft Launcher 2\`
> 分析范围：`Controls/`（自绘控件）与 `Modules/`（模块层），重点覆盖 MyButton / MyCard / MyExtraButton 系列 / 页面切换动画链（MyPageLeft + MyPageRight + FormMain.PageChangeAnim）以及 Modules/Base/ModAnimation、ModLink、Minecraft 模块。
> 每条结论附文件名与行号，关键处引用 XAML/C# 原文。

## 0. 总体架构概览

PCL2（Plain Craft Launcher 2 社区版）是一套纯 WPF 自绘 UI 的 Minecraft 启动器。其设计可分三层：

1. **自绘控件层（`Controls/`）**：不使用 WPF 原生 Button/CheckBox 的默认模板，而是以 `Border`/`Grid` 为根元素重新组合，配合 C# 代码手写动画。代表：`MyButton`（双 Border 嵌套）、`MyCard`（Grid + 自绘阴影 + 折叠）、`MyExtraButton`（圆形悬浮按钮 + 波浪反馈）。
2. **动画引擎层（`Modules/Base/ModAnimation.cs`，1517 行）**：完全自研的帧驱动动画系统，不依赖 `Storyboard`/`DoubleAnimation`。所有控件动画统一通过 `ModAnimation.AniStart(...)` 提交，由独立后台线程逐帧推进并在 UI 线程应用增量。
3. **模块层（`Modules/`）**：`Base/`（动画、日志、数学、文件、加载器 ModLoader）、`Minecraft/`（实例/启动/下载/崩溃分析）、`Network/`、`UI/`（主题与提示）、`Updates/`、`Event/`（XAML 自定义事件路由）、以及顶级模块 `ModMain`/`ModLink` 等。

**关键结论**：整套 UI 的"流畅感"来自三个工程决策——(a) 全部动画走单引擎自研时间线（避免 Storyboard 的合成器开销与线程所有权问题）；(b) 动画以"增量"（delta）方式应用而非绝对值，天然支持中断与叠加（`ModAnimation.cs:204-432`）；(c) 控件采用"前后双层"视觉结构（`PanBack`/`PanFore`），动画只作用于内层，外层维持命中测试与焦点。

## 1. 动画引擎：Modules/Base/ModAnimation.cs（一切动画的基座）

### 1.1 帧驱动模型

动画引擎在独立线程运行，受 FPS 限制（跟随用户配置 `Config.System.AnimationFpsLimit`）：

```csharp
// Modules/Base/ModAnimation.cs:28-99
public static void AniStart()
{
    aniLastTick = TimeUtils.GetTimeTick();
    aniFPSTimer = aniLastTick;
    aniRunning = true;
    var minFrameGap = 1000d / (Config.System.AnimationFpsLimit + 1) / 2;
    ModBase.RunInNewThread(() =>
    {
        while (true)
        {
            var deltaTime = (long)Math.Round(ModBase.MathClamp(TimeUtils.GetTimeTick() - aniLastTick, 0, 100000));
            if (deltaTime < minFrameGap) { Thread.Sleep(1); continue; }
            aniLastTick = TimeUtils.GetTimeTick();
            // ...
            ModBase.RunInUiWait(() =>
            {
                aniCount = 0;
                AniTimer((int)Math.Round(deltaTime * aniSpeed));
                // ...
            });
        }
    }, "Animation", ThreadPriority.AboveNormal);
}
```

要点：
- `minFrameGap`（`:35`）把帧间隔限制为配置 FPS 的一半周期，`Thread.Sleep(1)` 让出时间片，避免空转烧 CPU。
- `aniSpeed`（`:439`）是全局倍速（ 最大 200），`deltaTime * aniSpeed`（`:73`）实现"动画速度"滑块的功能。
- 引擎还会周期性采样 `aniFPS`/`aniCount` 并配合 `ModNet.NetManager.FileRemain` 输出性能报告（`:79-83`），用于诊断掉帧。

### 1.2 动画组与"之后（after）"语义

动画以**组**为单位管理，组放在线程安全的 `ConcurrentDictionary<string, AniGroupEntry> aniGroups`（`:444`）中，键名为业务名（如 `"MyButton Color " + Uuid`）：

```csharp
// Modules/Base/ModAnimation.cs:1477-1489
public static void AniStart(IList aniGroup, string name = "", bool refreshTime = false)
{
    if (refreshTime) aniLastTick = TimeUtils.GetTimeTick(); // 避免处理动画时已造成极大延迟导致动画突然结束
    var newEntry = new AniGroupEntry { data = ModBase.GetFullList<AniData>(aniGroup), startTick = TimeUtils.GetTimeTick() };
    if (string.IsNullOrEmpty(name)) name = newEntry.Uuid.ToString();
    else AniStop(name);             // 同名动画组直接打断重开
    aniGroups.TryAdd(name, newEntry);
}
```

组内动画默认**并行**；`AniData.isAfter = true` 表示"等组内前面的都跑完再跑我"。`AniTimer`（`:104-198`）逐组逐帧推进，并在组耗尽时从 `aniGroups` 移除（`:174-186`，注释明确说明不能按下标移除以避免新添加动画的顺序错乱）。

单个动画结构体（`:488-556`）包含：主类型 `AniType`、子类型 `AniTypeSub`、总时长 `timeTotal`、已执行时长 `timeFinished`（负数表示延迟 `delay`）、插值器 `ease`、目标对象 `obj`、目标值 `value`、以及缓存余数的 `valueLast`。

### 1.3 动画类型与增量应用

`AniType` 枚举（`:561-602`）：`Number`（数值属性，配 `AniTypeSub` 细分 X/Y/Width/Height/Opacity/TranslateX/TranslateY/Value/Radius/StrokeThickness/BorderThickness/Double/DoubleParam/GridLengthWidth）、`Color`（颜色 RGB 加法）、`Scale`（Margin+宽高的整体缩放，注释说明"比起 4 个 DoubleAnimation 来说效率更高"，`:577-579`）、`TextAppear`（逐字出现 + 乱码特效）、`Code`（到点执行委托）、`ScaleTransform`/`RotateTransform`（WPF RenderTransform）。

增量应用的核心 `AniRun`（`:204-432`）：

```csharp
// Modules/Base/ModAnimation.cs:210-230（Number 类型的增量计算与分发）
var delta = ModBase.MathPercent(0d, (double)ani.value,
    ani.ease.GetDelta(ani.timeFinished / (double)ani.timeTotal, ani.timePercent));
if (delta != 0d)
    switch (ani.typeSub)
    {
        case AniTypeSub.X: ModBase.DeltaLeft((FrameworkElement)ani.obj, delta); break;
        case AniTypeSub.Y: ModBase.DeltaTop((FrameworkElement)ani.obj, delta); break;
        case AniTypeSub.Opacity:
            ((dynamic)ani.obj).Opacity = ModBase.MathClamp(Convert.ToDouble(((dynamic)ani.obj).Opacity) + delta, 0d, 1d);
            break;
        // ...
    }
```

颜色动画用 `valueLast` 保留浮点余数，避免每帧取整导致色阶（`:310-321`）：

```csharp
// Modules/Base/ModAnimation.cs:313-320
var delta = ModBase.MathPercent(new ModBase.MyColor(0,0,0,0), (ModBase.MyColor)ani.value,
                ani.ease.GetDelta(ani.timeFinished / (double)ani.timeTotal, ani.timePercent)) +
            (ModBase.MyColor)ani.valueLast;
var newColor = new ModBase.MyColor(obj.GetValue(prop)) + delta;
obj.SetValue(prop, prop.PropertyType.Name == "Color" ? (Color)newColor : (SolidColorBrush)newColor);
ani.valueLast = newColor - new ModBase.MyColor(obj.GetValue(prop));
```

`TextAppear`（`:344-378`）是 PCL2 的特色：逐字显示文本，并且对 ASCII 字符随机追加 `"0123456789./*-+..."` 中的乱码、对非 ASCII（编码 ≥128）用 GB18030 双字节随机字符模拟"加密文本"效果——启动器的"黑客感"由此而来。

### 1.4 缓动函数库（`:1197-1466`）

全部继承自 `AniEase` 基类（`GetValue(t)` + `GetDelta(t1,t0)`），实现包括：
- `AniEaseLinear`（线性，`:1258`）
- `AniEaseInFluent`/`AniEaseOutFluent`/`AniEaseInoutFluent`（幂函数平滑，幂次由 `AniEasePower` 枚举 Weak=2..ExtraStrong=5，`:1200-1206`）
- `AniEaseOutFluentWithInitial`（带初速度的减速，用归一化初速度 `v0_norm = v0*T/S` 推出 `alpha`，公式 `(alpha+1)*p/(1+alpha*p)`，`:1329-1351`）——用于 MyCard 长距离展开的"甩出"手感
- `AniEaseInBack`/`AniEaseOutBack`（回弹，`t^p * cos(1.5π(1-t))`，`:1357-1390`）
- `AniEaseInCar`/`AniEaseOutCar`（回弹 + 平滑组合）
- `AniEaseInElastic`/`AniEaseOutElastic`（弹簧，`:1429-1466`）

### 1.5 全局动画开关与"无动画模式"

```csharp
// Modules/Base/ModAnimation.cs:463-478
private static readonly object aniControlEnabledLock = new();
/// 控件动画执行是否开启。先 +1，再 -1。
public static int AniControlEnabled { get { lock (aniControlEnabledLock) { field = value; } } }
```

这是一个**计数器式闸门**：页面切换、窗口拖动等过程中 `+1` 暂停所有控件动画，结束后 `-1` 恢复。控件侧统一通过辅助类判断：

```csharp
// Controls/ControlVisualHelpers.cs:7-10
internal static bool ShouldAnimate(FrameworkElement control, object? animationOverride = null)
{
    return control.IsLoaded && ModAnimation.AniControlEnabled == 0 && !false.Equals(animationOverride);
}
```

设计意图：控件在 XAML 中被实例化时触发的首次属性变更不应播动画（`IsLoaded` 检查），批量换页时的属性脉冲也不应播（计数器检查）。所有自绘控件的颜色刷新都先过这一道门（如 `MyButton.xaml.cs:124`、`MyExtraButton.xaml.cs:261`）。

## 2. 自绘控件：Controls/

### 2.1 MyButton —— 双层 Border 按钮

**XAML 结构**（`Controls/MyButton.xaml:1-22`）：

```xml
<Border x:Class="PCL.MyButton" ... x:Name="PanBack"
        FocusVisualStyle="{x:Null}" Focusable="True" UseLayoutRounding="False" SnapsToDevicePixels="False"
        Background="{StaticResource ColorBrushSemiTransparent}">
    <Border CornerRadius="3" x:Name="PanFore" BorderThickness="1" BorderBrush="{DynamicResource ColorBrush1}"
            RenderTransformOrigin="0.5,0.5" Background="{DynamicResource ColorBrushHalfWhite}">
        <Border.RenderTransform>
            <ScaleTransform />
        </Border.RenderTransform>
        <TextBlock ... x:Name="LabText" ... IsHitTestVisible="False"
                    Foreground="{Binding Parent.BorderBrush, RelativeSource={RelativeSource Self}}" FontSize="13">
            <TextBlock.RenderTransform><ScaleTransform /></TextBlock.RenderTransform>
        </TextBlock>
    </Border>
</Border>
```

要点：
- 外层 `PanBack` 只承担背景/命中/焦点，内层 `PanFore` 承担边框、圆角、缩放动画。文字 `IsHitTestVisible="False"`（`:16`）使命中区域干净，避免文字反走样干扰点击。
- **文字颜色绑定父级边框色**（`Foreground="{Binding Parent.BorderBrush, ...}"`，`:15`）——按钮文字永远与边框同色，切换主题/悬停时文字颜色跟随边框动画一起过渡，无需写第二条动画。
- `FocusVisualStyle="{x:Null}"`（`:4`）去掉 WPF 默认焦点框，自绘 UI 的第一步。

**三状态配色**（`MyButton.xaml.cs:14-19, 100-109`）：

```csharp
public enum ColorState { Normal = 0, Highlight = 1, Red = 2 }
private string GetBorderBrushResourceKey() => ColorType switch
{
    ColorState.Normal => IsMouseOver ? "ColorBrush3" : "ColorBrush1",
    ColorState.Highlight => IsMouseOver ? "ColorBrush3" : "ColorBrush2",
    ColorState.Red => IsMouseOver ? "ColorBrushRedLight" : "ColorBrushRedDark",
    _ => "ColorBrush1"
};
```

颜色资源集中在 `Application.xaml`：`ColorBrush1=#343d4a`（`:33`，文字主色）、`ColorBrush3=#1370f3`（`:35`，主题蓝）、`ColorObject1`（`:43`，Color 形式，供 MyDropShadow 着色）。控件全部用 `DynamicResource` 引用，因此**换主题时所有控件自动重算**。

**颜色动画**（`:111-135`）：进入 100ms、离开 200ms，禁用时渐变到 `ThemeManager.colorGray4`。动画结束且目标是资源键时，补一次 `SetResourceReference`（`ModAnimation.cs:143-146` 的公共逻辑），保证最终值与主题资源精确对齐、不残留插值误差。

**按压缩放**（`:163-174`）：按下时 80ms 内缩到 0.955（`ExtraStrong` 减速），随后 700ms 缓回 -0.01；松手 300ms 回到 1.0；鼠标离开时若仍按住则 800ms `Strong` 缓回。三个时长不同的回弹叠加出"弹性按压"手感。

**点击事件**（`:152-161`）：`Click` 为自定义事件（`ClickEventHandler`），松手时先 `ModBase.Log("[Control] 按下按钮：" + Text)` 再 `ModMain.RaiseCustomEvent(this)`——后者把 XAML 中声明的自定义事件（`Controls/Behaviors` + `Modules/Event/`）路由执行（`ModMain.cs:1161-1176`，在新线程逐个 `e.Raise()`）。

### 2.2 MyCard —— 可折叠卡片（Grid + 自绘阴影 + 主题过渡）

`MyCard` 继承自 `AnimatedBackgroundGrid`（`Controls/MyCard.cs:12`），而不是 Border——这样背景色变更可以走主题动画通道：

```csharp
// Controls/AnimatedBackgroundGrid.cs:47-70（背景画刷变更时的过渡）
private static void _BackgroundBrushChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
{
    var grid = (AnimatedBackgroundGrid)d;
    var brush = (SolidColorBrush)e.NewValue;
    if (!(grid.IsLoaded && grid.IsVisible)) { grid.AnimatableBrush = brush; return; }
    grid.Dispatcher.BeginInvoke(new Func<Task>(async () =>
    {
        grid.IsAnimating = true;
        ModAnimation.AniStart(new[]
        {
            ModAnimation.AaColor(grid.AnimatableElement, grid._animatableBrushProperty,
                new ModBase.MyColor(brush) - grid.AnimatableBrush, 300)
        }, "MyCard Theme " + grid.uuid);
        await Task.Delay(300);
        grid.AnimatableBrush = brush;   // 300ms 后落定到精确资源色
        grid.IsAnimating = false;
    }));
}
```

`MyCard` 把可动画画刷重定向到内层 `BlurBorder`（`MyCard.cs:105-111`），并挂三个子元素：`MyDropShadow`（阴影，`-3` 边距 + 3 半径，空闲透明度 0.07）、`BlurBorder`（主体圆角 5）、`Grid`（内容 + 标题 + 折叠箭头）（`:31-41`）。

**悬停动画**（`MyCard.cs:191-225`）：标题与箭头颜色 `ColorBrush1→ColorBrush2`（90ms），阴影颜色 `ColorObject1→ColorObject4` 且透明度 0.07→0.4——卡片"浮起来"的效果完全由阴影参数变化实现，而非变换或位移。

**高度变化动画**（`MyCard.cs:237-316`）是本文档最精巧的一段。当内容高度变化（SizeChanged）：

```csharp
// Controls/MyCard.cs:255-303
private void StartHeightAnimation(double delta, double previousHeight, bool isLoadAnimation)
{
    if (absDelta <= 800d)
    {
        // 短距离：150ms ExtraStrong 减速
        animList.Add(ModAnimation.AaHeight(this, delta, 150,
            ease: new ModAnimation.AniEaseOutFluent(ModAnimation.AniEasePower.ExtraStrong)));
    }
    else
    {
        // 长距离：匀速段 + 减速段（分三种策略）
        if (delta < 0d && absDelta - easeLength > 5000d * 0.1d) { easeLength = 200; easeTime = 150;
            initSpeed = (int)Math.Round((absDelta - easeLength) / 0.1d); }   // 收回过长：100ms 匀速 + 长减速
        else if (delta > 0d && absDelta - easeLength > 5000d * 0.6d) { initSpeed = 5000;
            easeLength = (int)Math.Round(absDelta - initSpeed * 0.3d); easeTime = 400; }  // 展开过长
        else { easeLength = 150; easeTime = 200; initSpeed = 4000; }         // 中程
        animList.Add(ModAnimation.AaHeight(this, (absDelta - easeLength) * Math.Sign(delta), ...)); // 匀速段
        animList.Add(ModAnimation.AaHeight(this, easeLength * Math.Sign(delta), easeTime,
            ease: new ModAnimation.AniEaseOutFluentWithInitial(initSpeed, easeTime / 1000d, easeLength),
            after: true));                                                  // 减速段，带初速度衔接
    }
    animList.Add(ModAnimation.AaCode(() => { isHeightAnimating = false; Height = actualUsedHeight; ... }, after: true));
    Height = previousHeight;   // 从旧高度开始播
}
```

设计点：①用 `isHeightAnimating` 互斥避免动画叠加（`:243`）；②匀速段速度恒定 4000–5000 px/s，减速段用 `AniEaseOutFluentWithInitial` 保证**速度连续**（不产生"顿一下"）；③动画结束的 `AaCode` 用 `after: true` 保证在最后执行，恢复 `Height = NaN`（自适应）。

**折叠逻辑**（`MyCard.cs:330-447`）：`IsSwapped` 切换时 → 显示 SwapControl → `TriggerForceResize()` 瞬时更新高度 → 箭头 `AaRotateTransform` 250ms 转到 0/180/270（`SwapLogoRight` 决定折叠态箭头朝向）。点击区域限定在卡片顶部 40px（`SwapedHeight` 常量，`:405`），`MyCard_MouseLeftButtonDown`（`:407-416`）按 `Mouse.GetPosition(this).Y` 判定是"折叠点击"还是"自定义事件点击"，并支持 `PreviewSwap` 事件拦截（`:431-437`）。

**销毁动画**（`MyCard.cs:454-498`，`ModAnimation.AniDispose`）：缩放 -0.08、透明度 -1、高度 -ActualHeight 三者并行的 150–200ms"消散"动画，`after` 链上再从父容器移除或折叠——列表卡片被删除时的淡出效果来源。

### 2.3 MyExtraButton / MyExtraTextButton —— 圆形悬浮按钮

**XAML**（`Controls/MyExtraButton.xaml:1-48`）：`PanBack`（40×0 的 Grid，ScaleTransform 初始 0）→ `PanClick`（命中层，圆形 `CornerRadius="1000"`）→ `PanScale`（缩放层）→ `PanColor`（主题色圆盘 + DropShadow）→ `PanProgress`（环形/竖向进度遮罩，`RectangleGeometry` 裁剪）→ `IconHost`（图标，支持传统 Path 与 `SvgIcon` 双路径）。

**出现/消失动画**（`MyExtraButton.xaml.cs:100-141`）：

```csharp
public bool Show
{
    set { /* ... */
        ModAnimation.AniStart(new[]
        {
            // 出现：0.3 弹性放大（500ms, 60ms 延迟）+ 二次 0.7 回弹 + 高度展开 50
            ModAnimation.AaScaleTransform(this, 0.3d - ((ScaleTransform)RenderTransform).ScaleX, 500, 60,
                new ModAnimation.AniEaseOutFluent(ModAnimation.AniEasePower.Weak)),
            ModAnimation.AaScaleTransform(this, 0.7d, 500, 60, new ModAnimation.AniEaseOutBack(...)),
            ModAnimation.AaHeight(this, 50d - Height, 200, ...)
        }, "MyExtraButton MainScale " + Uuid);
    }
}
```

`IsHitTestVisible = value`（`:138`）在动画期间关闭命中，防止"缩放中点进去"。高度 0↔50 与缩放配合，让按钮在列表中"挤出"位置而非覆盖。

**按压反馈**（`:154-174`）：按下 → `StartScaleAnimation(0.85, -0.05)`（800ms 减速压扁 + 60ms 回弹）；松手 → `AniEaseOutBack` 回到 1.0；离开 → 500ms 平滑回正。

**进度环**（`:37-55`）：`Progress` 属性设置时改 `RectProgress.Rect = new Rect(0, 40*(1-value), 40, 40*value)`——用一个从下往上增长的矩形几何裁剪实现竖向进度填充，`<0.0001` 时整体折叠。

**波浪反馈 `Ribble()`**（`:297-317`）：动态创建一个圆形 Border 插入 `PanScale.Children[0]`，13 倍缩放 + 透明度衰减（1000ms），`after` 移除。配合 `ModMain.frmMain.BtnExtraDownload.Ribble()`（见 `ModLink.cs:366`）在下载完成时给用户触觉级提示。

`MyExtraTextButton`（`Controls/MyExtraTextButton.xaml.cs`）是同一架构的带文字变体，额外把 `Show` 属性接入页面进入/退出动画（见 2.5）。

### 2.4 MyLoading —— 镐子摆动加载环

XAML（`Controls/MyLoading.xaml:15-21`）是一个**镐子图形**（Minecraft 梗）：`PathPickaxe` 以 `(30,30)` 为中心旋转 55°，另有 `PathLeft`/`PathRight`（挥击粒子）、`PathError`（错误叉号）、底部横条。

**主循环动画**（`MyLoading.xaml.cs:260-296`）：

```csharp
ModAnimation.AniStart(new[]
{
    ModAnimation.AaRotateTransform(PathPickaxe, -20 - angle, 350, 250, new AniEaseInBack(Weak)),  // 蓄力回拉 -20°
    ModAnimation.AaRotateTransform(PathPickaxe, 50d, 900, ease: new AniEaseOutFluent(), after: true), // 挥下 +50°
    ModAnimation.AaRotateTransform(PathPickaxe, 25d, 900, ease: new AniEaseOutElastic(Weak)),        // 弹簧回正
    ModAnimation.AaCode(() => { PathLeft.Opacity = 1d; PathRight.Opacity = 1d; ... }),               // 粒子出现
    ModAnimation.AaOpacity(PathLeft, -1, 100, 50), ModAnimation.AaX(PathLeft, -5, 180, ...),         // 粒子飞溅
    ModAnimation.AaCode(() => { isLooping = false; AniLoop(); }, after: true)                        // 循环续命
}, "MyLoader Loop " + uuid + "/" + ModBase.GetUuid());
```

错误态切换（`:303-330`）：等待镐子落下的 `errorAnimationWaiting` 标志（`:301`）让错误叉号最多延迟 400ms 出现，避免在挥击中途切换造成视觉撕裂；颜色整体变 `ColorBrushRedLight`。

**状态桥接**（`:151-196`）：`State` 属性类型为 `ILoadingTrigger`（`:357-371`），既可以是真实加载器（`LoaderBase`，`IsLoader=true`）也可以是 `MyLoadingStateSimulator`（`:373`）——控件与加载逻辑解耦，进度文本 `Text + " - " + Progress百分号`（`:128`），错误文本从异常消息提取并匹配网络错误关键词转换为"网络不稳定"（`:114-119`）。

### 2.5 页面切换动画链（"PageTransition"）

**注意**：本仓库不存在名为 `PageTransition` 的类（全目录 grep `Transition`/`PageTransition` 无命中）。PCL2 的页面转场由三方协作完成。

**(a) FormMain.PageChangeAnim —— 转场总控**（`FormMain.xaml.cs:1959-2015`）：

```csharp
private void PageChangeAnim(FrameworkElement targetLeft, FrameworkElement targetRight)
{
    ModAnimation.AniStop("FrmMain LeftChange");
    ModAnimation.AniStop("PageLeft PageChange"); // 防止左边栏变更动画与右页面切换动画叠加触发多次 PageOnEnter
    ModAnimation.AniControlEnabled += 1;         // 冻结控件级动画
    ((MyPageLeft)PanMainLeft.Child).TriggerHideAnimation();   // 左栏逐个退出
    ((MyPageRight)PanMainRight.Child).PageOnExit();            // 右栏状态机退出
    ModAnimation.AniControlEnabled -= 1;
    ModAnimation.AniStart(new[]
    {
        ModAnimation.AaCode(() => { PanMainLeft.Child = pageLeft; pageLeft.Opacity = 0d; ... }, 110),
        ModAnimation.AaCode(() => { pageLeft.Opacity = 1d; pageLeft.TriggerShowAnimation(); }, 30, after: true)
    }, "FrmMain PageChangeLeft");
    // 右侧同理：PanMainRight.Child = pageRight; pageRight.Opacity = 0; → PageOnEnter()
}
```

模式：**110ms 间隔的两段式过场**（旧页面退出 → 换容器 → 新页面进入），`AniControlEnabled` 闸门确保换容器本身不触发任何控件动画。

**(b) MyPageLeft —— 左栏逐个进入/退出**（`Controls/MyPageLeft.cs:33-132`）：

```csharp
// 逐个进入：元素初始 Opacity=0、TranslateX=-25，然后三轨并行（透明度 100ms / X+5 200ms / X+20 300ms 回弹）
aniList.Add(ModAnimation.AaOpacity(element, element is TextBlock ? 0.6d : 1d, 100, delay, new AniEaseOutFluent(Weak)));
aniList.Add(ModAnimation.AaTranslateX(element, 5d, 200, delay, new AniEaseOutFluent()));
aniList.Add(ModAnimation.AaTranslateX(element, 20d, 300, delay, new AniEaseOutBack(Weak)));
delay += Math.Max(15 - id, 7) * 2;   // 逐项延迟，越往后间隔越短（加速）
```

元素收集 `GetAllAnimControls`（`:142-159`）递归遍历 ContentControl/Panel，仅对 `MyTextButton`/`MyListItem`/叶子节点生成动画。`MyVirtualizingElement`（延迟实例化控件，`Controls/MyVirtualizingElement.cs`）在动画前被 `TryInit` 强制实例化（`:61`）。注释 `#2436`（`:64-69`）记录了一个历史 bug：退出动画残留的 Opacity/TranslateTransform 需要在进入前显式还原。

**(c) MyPageRight —— 右栏页面状态机**（`Controls/MyPageRight.cs`，709 行）：这是模块层与控件层耦合最深处。状态枚举（`:12-24`）：

```
Empty → LoaderWait → LoaderEnter → LoaderStayForce → LoaderStay → LoaderExit → ContentEnter → ContentStay
                                            ↘ PageExit（切页强制退出）/ ContentExit（子页面刷新）
```

- `PageLoaderInit`（`:83-134`）把页面与后台 `ModLoader.LoaderBase` 绑定：加载器状态变化 → `PageLoaderState`（`:483-547`）驱动状态机；`PreviewFinish` 回调在退出动画期间自旋等待（`:99-100`：`while (PageState == PageExit || ContentExit) Thread.Sleep(10)`），避免 UI 初始化重置退出动画。
- `TriggerEnterAnimation`（`:554-603`）：**逐项错落进入**——每项 `Opacity 0→1`（100ms）+ `TranslateY -16→+5→+16`（250/350ms 双轨），`delay += 25`；滚动条另有 `TranslateX 10→0`（350ms）共动（`:591-598`）；末尾 `AaCode(PageOnEnterAnimationFinished, after: true)` 推进状态机。
- `TriggerExitAnimation`（`:606-643`）：逐项 `Opacity -1`（70ms）+ `TranslateY -6`，`delay += 15`；`IsHitTestVisible = false` 逐项关闭命中；`after` 链上统一 `Visibility = Collapsed` 再推进状态机。
- 参与动画的控件白名单（`:665-669`）：`MyCard`、`MyHint`、`MyExtraTextButton`、`TextBlock`、`MyTextButton`；`disabledPageAnimControls`（`:648`）提供逐控件禁用页面动画的后门。

**(d) 滚动体验**（`Controls/MyScrollViewer.cs:49-56`）：滚轮不直接 `ScrollToVerticalOffset`，而是提交一条 300ms 的 `AaDouble` 动画（`AniEasePower=6` 超出枚举的强减速），实时钳制在 `ExtentHeight - ActualHeight`——**滚动本身也是动画**，因此与页面切换动画完全同构、不会互相打断。

### 2.6 其他自绘控件要点

- **MyToast**（`Controls/MyToast.xaml.cs:90-180`）：进入 = `TranslateX 60→0`（400ms）+ 高度展开（150ms）；消失 = 5000ms 后延迟动画序列（X+60 / 透明度 -1 / 高度塌陷 / 移除）；`Emphasize()`（`:118-135`）是三段抖动（-8/+16/-8）的"强调"动效；拖拽关闭阈值 `DismissThresholdRatio = 0.12`（`:17-25`）。
- **MyHint**（`Controls/MyHint.xaml.cs:188-191`）：隐藏时 200ms 透明度淡出。
- **MyIconButton / MyIconTextButton / MyListItem**：统一走 `ControlVisualHelpers.ShouldAnimate` 门 + 资源键动画的模式；`MyListItem.isMouseOverAnimationEnabled`（`MyListItem.xaml.cs:21`）可在页面进入动画期间临时关闭其悬停动画（`MyPageLeft.cs:74-87`）。
- **SvgIconControlHelper**（`Controls/SvgIconControlHelper.cs`）：新图标体系与传统 `Path.Data` 并存（`MyExtraButton.xaml:39-45`），`Logo`/`SvgIcon` 双属性切换可见性。

## 3. 模块层：Modules/

### 3.1 Base/ModBase.cs（3759 行）—— 基础设施

- `MyColor`（`:126-302`）：double 通道颜色，支持与 `Color`/`SolidColorBrush`/`Brush`/`string`（hex）隐式互转，运算符重载 `+`/`-`/`*`——**让颜色动画可以做加减法**，是 `AniType.Color` 能增量推进的前提。
- 数学工具（`:512-624`）：`MathPercent`（插值，6 位小数，注释"解决 Double 计算错误"，`:591-594`）、`MathClamp`、`MathBezier`（二阶贝塞尔，`:551`）、`MathByte`（double→0-255 钳位，`:569`）。
- UI 工具（`:3035+`）：`DeltaLeft`/`DeltaTop`（`:3053-3134`）按 `HorizontalAlignment`/`VerticalAlignment` 决定改 Margin 哪一侧——**动画位移与布局对齐方式解耦**；`GetWPFSize`/`GetPixelSize`（`:3151-3162`）做 96dpi 基准换算；`GetUuid`（`:2434-2443`）加锁自增，所有动画组名的去重凭证。
- 线程模型：`RunInNewThread`（`:2614`）、`RunInUi`/`RunInUiWait`（`:2641-2680`）、`RunInThread`——动画引擎与加载器都建立在它们之上。

### 3.2 Base/ModLoader.cs（1032 行）—— 加载器框架

三层类结构：`LoaderBase`（抽象基类）→ `LoaderTask`（泛型任务）→ `LoaderCombo`（任务组合）。

**状态机**（`ModLoader.cs:281-321`）：

```csharp
public ModBase.LoadState State { get => field; set {
    if (field == value) return;
    var oldState = field;
    if (value == ModBase.LoadState.Finished && Config.Debug.AddRandomDelay)
        Thread.Sleep(RandomUtils.NextInt(100, 2000));   // 调试用：给状态机加随机延迟
    field = value;
    ModBase.Log("[Loader] 加载器 " + name + " 状态改变：" + ...);
    ModBase.RunInUi(() => { /* 同步 LoadingState 给 MyLoading */ OnStateChangedUi?.Invoke(...); });
    if (hasOnStateChangedThread) ModBase.RunInThread(() => OnStateChangedThread?.Invoke(...));
}} = ModBase.LoadState.Waiting;
```

`LoadState`：`Waiting → Loading → Finished / Failed / Aborted`。状态变更同时向 UI 线程（驱动 `MyLoading` 与 `MyPageRight` 状态机）与工作线程广播——`OnStateChangedUi`/`OnStateChangedThread` 双通道（`:396-401`）。

**LoaderTask 的启动判定**（`:577-611`）：`ShouldStart` 依据①输入是否变化、②是否强制重启、③`reloadTimeout`（同输入结果复用超时，`:508`）与 `lastFinishedTime` 决定是否真正重跑——**相同的加载器实例可被反复 `Start()` 而不重复执行**，这是页面反复进出时数据加载不闪烁的关键。

**执行与取消**（`:613-678`）：`Task.Run` + `CancellationTokenSource`；`IsAborted => lastRunningTask.Id != Task.CurrentId`（`:514-523`）用任务 Id 比较 rather than 标志位，保证"旧线程在重启后主动丢弃输出"（`:641-647` 的注释与 `return`）；`CancelledException` 与 `ThreadInterruptedException` 分流处理（`:655-668`）。`WaitForExit`/`WaitForExitTime`（`:420-482`）提供阻塞式同步等待，供非 UI 线程组合调用。

**LoaderCombo**（`:707+`）：把多个 `LoaderBase` 串成管线（下载 → 解压 → 清理 → 刷新 UI，实例见 3.4 的 EasyTier 下载链），进度按 `ProgressWeight`（预计秒数，`:366`）加权汇总。

### 3.3 ModMain.cs（1177 行）—— 页面与弹窗总控

`ModMain` 持有全部页面单例（`frmLaunchLeft`...`frmDownloadCompDetail`，`:27-92`，约 70 个静态字段）——**页面全部单例化**，切换时复用而非重建，状态与滚动位置得以保留。

- 定时器分层（`:107-177`）：50ms / 250ms / 7.5s 三档 tick，分别处理动画级、交互级、网络级周期任务。
- `RaiseCustomEvent`（`:1161-1176`）：收集 `CustomEventService.GetEvents(control)` 的事件后在新线程逐个 `Raise()`——XAML 里声明式的按钮事件路由。
- 弹窗体系（`:227-751`）：`MyMsgBox`/`MyMsgBoxInput`/`MyMsgBoxSelect`/`MyMsgBoxMarkdown` 等，与 `Controls/MyMsg/` 的自定义弹窗控件对应；`WaitingMyMsgBox`（`:101`）维护弹窗队列。
- 愚人节彩蛋（`:755-756`）：`isAprilEnabled = DateTime.Now.Month == 4 && Day == 1`。

### 3.4 ModLink.cs（398 行）—— 联机大厅模块

职责：联机前置校验、本地 MC 实例探测、EasyTier（虚拟局域网）依赖下载。

- **LobbyPrecheck**（`:24-118`）：八重前置检查链——大厅可用性 → 玩家名不含 `|` → Natayark 登录态刷新 → 实名认证 → 账号封禁状态 → 用户名 → EasyTier 预检 → 下载器状态。任何一环失败都 `HintService.Hint(..., HintType.Error)` 并返回 false——**每个失败原因都有对应的本地化键**（`Link.Mod.*`）。
- **MCInstanceFindingAsync**（`:185-291`）：`Process.GetProcessesByName("java"/"javaw")` 找进程 → `PortFinder.GetProcessPort`（`GetExtendedTcpTable` P/Invoke + `MIB_TCPROW_OWNER_PID` 结构体，`:124-177`）映射端口 → 并行 `McPingServiceFactory` 3 秒超时 Ping（新版失败回退 Legacy 协议）→ 记录 `Tuple<port, McPingResult, launcher>`。启动器品牌从进程命令行 `-Dminecraft.launcher.brand=` 或 `--versionType` 解析（`:293-308`）。
- **DownloadEasyTier**（`:316-377`）：`LoaderCombo` 串四步（下载 zip → `ExtractFile` 解压 → 删缓存 → 显示提示），双镜像源（naids.com / s3.pysio.online）按架构（arm64/x86_64）选包；完成后 `BtnExtraDownload.ShowRefresh()` + `Ribble()` 波浪动画（`:365-366`）——模块层反向调用控件层反馈的范例。

### 3.5 Minecraft/ 模块（核心业务）

**McInstance.cs（1063 行）**：实例（版本）领域模型。字段包括 `PathInstance`/`PathIndie`（版本隔离根目录）、`state`（`McInstanceState`）、`displayType`（`McInstanceCardType`，0 未启用/1 隐藏/2+ 分类）、`Logo`、`releaseTime`、`IsStar`。

版本隔离决策（`:65-110`）体现三级回溯：① 从 V1 老配置迁移；② 实例文件夹下有 mods/saves 则自动隔离；③ 按全局设置 `IndieSolutionV2`（0 关闭 / 1 可装 mod 的隔离 / 2 非正式版隔离 / 3 两者 / 4 全隔离）。**这是一段可复用的"特性开关渐进迁移"设计**：新默认值不推翻用户旧选择。

**ModInstanceList.cs**：`mcInstanceList` 按 `McInstanceCardType` 分桶缓存（`:45`），`McMcInstanceSelected` 全局选中态。

**ModLaunch.cs（2807 行）**：
- 启动入口 `McLaunchStart`（`:233-275`）：必须 UI 线程调用（`:238-239`）；重入保护（Loader 已 Loading 则提示并返回）；启动前强制切换到目标实例（含 `instance.Load()` 与状态校验）；清空页面栈中的实例选择页（`:270-271`，防止启动中切实例）；最后 `mcLaunchLoader.Start(options, true)`。
- `mcLaunchLoader`（`:289-290`）本身是 `LoaderTask<McLaunchOptions, object>`，`OnStateChanged = a => McLaunchState(...)`——**启动流程完全跑在加载器框架里**，因此进度、取消、错误全部复用 ModLoader 与 MyLoading 体系。
- 登录数据模型（`:460-606`）：`McLoginType`（微软/离线/第三方）→ `McLoginData` 三子类 → `McLoginResult`；`McLaunchLog`（`:280-286`）输出前必过 `McLogFilter.FilterUserName`/`FilterAccessToken`（`:282`）——**日志脱敏是硬编码在记录链路上的**。

**ModWatcher.cs（824 行）**：游戏进程监视器。`Watcher` 类（`:167+`）状态机 `Loading/Running/Crashed/Ended/Canceled`（`:173-180`）；日志统计 `countDebug/Info/Warn/Error/Fatal`（`:190-194`）；`fullLog`/`latestLog` 队列（`:199,219`）；窗口检查 `isWindowAppeared`/`isWindowFinished`（`:205-210`，附带窗口句柄与标题）。实时日志开关 `realTime`（`:187`）控制是否保存全量日志（内存成本权衡）。这是崩溃分析（`CrashAnalysis/` 子目录的检测/日志/导出/呈现四层）的数据源。

**ModComp.cs（3829 行）**：社区组件（mod/整合包/资源包）领域。枚举族（`:31-218`）：`CompLoaderType`（Forge/Fabric/NeoForge/...）、`CompSortType`、`CompSourceType`（CurseForge/Modrinth）、`CompType`、`DownloadReason`。核心类：`CompProject`（项目，`:866`）、`CompFile`（文件，`:2737`）、`CompFavorites`（收藏，`:260`）、`CompRequest`（搜索请求，`:508`）、`CompClipboard`（剪贴板链接识别，`:628`）、`ResolveLinkToProjectId`/`TryExtractSingleResourceLink`（`:2269-2323`，从粘贴文本提取项目链接）。缓存用 `ConcurrentDictionary`（`:2196, :3328`），`CompProjectsGet`（`:2324`）与 `CompFilesGet`（`:3334`）以 LoaderTask 形式执行。

**ModDownload.cs（2504 行）**：版本清单与下载源。`DlClientListGet`（版本列表）、`DlForgeVersionMain`（`:984`）→ 官方源 `DlForgeVersionOfficialMain`（`:1025`）与 BMCLAPI 镜像 `DlForgeVersionBmclapiMain`（`:1134`）双源；`DlSourceOrder`/`DlSourceModGet` 等（`:2119-2231`）实现官方/镜像地址的统一排序与替换，`DlSourceAssetsGet`/`DlSourceLibraryGet`（`:2144-2160`）针对 assets 与 libraries 这两类大流量目录单独走镜像——**下载源策略与业务逻辑分离的设计值得复用**。

**ModJava.cs / ModLibrary.cs**：Java 运行时选择（`JavaSelect`，`:34`，按版本上下限挑选）、`JavaPreference`（`:209`）、下载 Java（`:362`）；`McLibToken`（`:15`）+ `McLibListGet`（`:149`）按 `McJsonRuleCheck`（`:85`，OS/特征规则求值）解析版本 json 的依赖库列表，再由 `McLibNetFilesFromTokens`（`:542`）转成下载队列。**规则求值器与下载文件生成解耦**是 Minecraft 版本管理的标准做法。

**ModStyle.cs（304 行）**：UI 上的 Minecraft 文本格式化。`TimerRun`（`:16-111`）是带 `DispatcherTimer` 的 `Run` 子类（Loaded 启动 / Unloaded 停止 / `IDisposable`），用于 §k 随机字符；`MinecraftFormatter.SetColorfulTextLab`（`:171-302`）把含 `§` 格式码的 MOTD/服务器文本解析成彩色 Inlines：颜色代码（`MotdRenderer.TryGetColorFromCode`）、粗体/斜体/删除线/下划线、`§r` 重置、`§k` 随机字符（20ms 刷新，`:290`）。

**ModModpack.cs / ModLocalComp.cs / ModJarInJar.cs / ModSkin.cs / ProfileUi.cs**：整合包安装（`ModpackInstall` 系列，`:23-54`，返回 `LoaderCombo<string>`）；本地组件扫描（`LocalCompFile`，`:23`，含 `LocalFileStatus`）；JarInJar 嵌套 mod 解包（`Resolve`，`:20`，带 `depth` 递归）；皮肤下载与离线 UUID 生成（`GetOfflineUuid`，`ProfileUi.cs:350`）；账户弹窗与皮肤编辑 UI（`ProfileUi.cs:34-440`）。

### 3.6 其他顶级模块

- **ModMusic.cs / ModVideoBack.cs / ModWebServer.cs**：背景音乐、视频背景、内置 Web 服务器（给联机/移动端用）。
- **Modules/UI/**：`HintService`+`HintType`（提示体系，被 ModLink/ModLaunch 等普遍调用）；`Theme/ThemeManager.cs`（主题色对象 `colorGray4` 等 + 主题切换）。
- **Modules/Event/**：`CustomEvent.cs`/`CustomEventService.cs`/`EventType.cs`/`XamlEventSanitizer.cs`——XAML 声明式事件的数据层，`MyButton.Click` 后的 `RaiseCustomEvent` 终点。
- **Modules/Updates/**：`UpdateManager` + 多更新源模型（Minio/MirrorChyan/Random 包装器）。
- **Modules/Network/**：`Facade/ModNet`（`NetManager.FileRemain` 文件计数，被动画引擎性能日志引用，`ModAnimation.cs:80-83`）、`Downloader/AdaptiveRangeDownloader`（自适应分块下载）、`Http/Requester` + `RequestSigning`（请求签名）。

## 4. 可迁移到 SWDM 的设计要点

1. **动画单引擎 + 计数器闸门**（`ModAnimation.AniControlEnabled`）——批量切换 UI 状态时全局冻结动画，避免动画风暴；比 Qt 的 `QPropertyAnimation` pause/resume 更粗粒度但更不易漏。
2. **增量动画 + 同名打断**（`AniStart(..., name)` 先 `AniStop(name)`）——动画天然可重叠、可中断，鼠标快速划过按钮列表时不会残留。
3. **动画结束回落资源引用**（`ModAnimation.cs:143-146` + `AnimatedBackgroundGrid.cs:67`）——动画播完用 `SetResourceReference` 对齐主题精确值，杜绝插值漂移与换主题不一致。
4. **页面状态机 + 加载器状态机双驱动**（`MyPageRight.PageStates` × `LoaderBase.State`）——加载中/失败/完成各自有明确的页面视觉态，不会出现"空页面"。
5. **加载结果复用超时**（`ModLoader.reloadTimeout` + `lastFinishedTime`）——重复进入页面不重复请求，配合进度权重 `ProgressWeight` 汇总组合任务进度。
6. **双层控件结构**（`PanBack` 命中层 / `PanFore` 视觉层）——动画只作用内层，命中测试与焦点不受影响；文字颜色绑定父级边框色减少动画条数。
7. **日志脱敏硬编码在记录链路**（`ModLaunch.cs:282` 的用户名/accessToken 过滤）。
8. **下载源策略抽象**（`ModDownload.cs:2119-2231`，official/mirror 统一排序，大流量目录单独镜像）。

> 局限说明：本分析为静态源码精读，未运行 PCL2；动画时长与缓动参数为源码字面值（如 MyButton 进入 100ms / 离开 200ms / 按压 0.955 缩放），未做实机帧率验证。

## 5. 关键文件清单（行数/职责）

| 文件 | 行数 | 职责 |
|---|---|---|
| Modules/Base/ModAnimation.cs | 1517 | 动画引擎（帧循环/类型/ease/组管理） |
| Modules/Base/ModBase.cs | 3759 | MyColor/数学/UI 工具/线程/文件/日志 |
| Modules/Base/ModLoader.cs | 1032 | 加载器框架（状态机/任务/组合/进度） |
| Modules/ModMain.cs | 1177 | 页面单例/弹窗/事件路由/定时器 |
| Modules/ModLink.cs | 398 | 联机大厅前置校验/实例探测/EasyTier |
| Modules/Minecraft/ModComp.cs | 3829 | 社区组件（项目/文件/收藏/链接识别） |
| Modules/Minecraft/ModDownload.cs | 2504 | 版本清单/镜像源策略 |
| Modules/Minecraft/ModLaunch.cs | 2807 | 启动流程（登录/参数/启动器） |
| Modules/Minecraft/ModWatcher.cs | 824 | 游戏进程与日志监视 |
| Controls/MyButton.xaml(.cs) | 22 / 209 | 双层 Border 按钮 |
| Controls/MyCard.cs | 499 | 卡片（阴影/高度动画/折叠） |
| Controls/MyExtraButton.xaml(.cs) | 48 / 323 | 圆形悬浮按钮（Show 动画/Ribble/进度） |
| Controls/MyPageLeft.cs | 165 | 左栏逐个进入/退出动画 |
| Controls/MyPageRight.cs | 709 | 右栏页面状态机 |
| Controls/MyLoading.xaml(.cs) | 49 / 397 | 镐子加载环（循环动画/错误态） |
| Controls/MyToast.xaml(.cs) | 45 / 431 | 通知条（进入/抖动/拖拽关闭） |
| Controls/AnimatedBackgroundGrid.cs | 76 | 主题背景过渡基类 |
| Controls/ControlVisualHelpers.cs | 25 | 动画闸门判定 |
| FormMain.xaml.cs（页面切换部分 1959-2015） | 2265 | PageChangeAnim 转场总控 |
