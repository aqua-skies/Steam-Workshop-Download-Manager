using System.Windows;
using System.Windows.Media.Animation;

namespace Swdm2.App.Ui.Controls;

/// <summary>
/// SWDM 2.1 M5 自研 Fluent 幂函数缓动（平滑开始 / 平滑结束）。
/// <para>
/// 公式（与 PCL2 <c>AniEaseInFluent / AniEaseOutFluent</c> 等价，只读对照
/// <c>PCL2_ref\Plain Craft Launcher 2\Modules\Base\ModAnimation.vb:599-608（In）与 :612-621（Out）</c>）：
/// <code>EaseInCore(u) = u^P</code>
/// <code>EaseOut 分派（本类默认）：Ease(t) = 1 - (1-t)^P</code>
/// </para>
/// <para>
/// 用途对照：PCL2 平滑滚动 300ms OutFluent 指数 6（<c>MyScrollViewer.vb:22-35</c> +
/// <c>ModAnimation.vb:936</c>）、MyDropShadow 高度动画 OutFluent 等。SWDM 2.0 现用
/// <c>QuinticEase</c>（^5）冒充 OutFluent（gui.md §5.4 债#16），本类提供同公式平价替换锚点
/// （SmoothScrollViewer 等接线属 G-R10 后续任务，不在本类范围）。
/// </para>
/// <para>
/// 功率档（PCL2 <c>AniEasePower</c>，ModAnimation.vb:539-544）：<c>Power</c> 属性取值与 PCL2 枚举一致：
/// Weak=2 / Middle=3（本类默认）/ Strong=4 / ExtraStrong=5；P=6 为 PCL2 平滑滚动指数档。
/// WPF 基类 <see cref="EasingFunctionBase"/> 的 <see cref="EasingFunctionBase.EasingMode"/>
/// 默认 EaseIn（不合本类 Out 语义），构造显式设 EaseOut = PCL2 AniEaseOutFluent 平价；
/// 显式设 EaseIn 得 PCL2 AniEaseInFluent 平价（平滑开始）。
/// </para>
/// <para>
/// 样本参考值（2026-10-10 实算，见 SwdmFluentEaseTests 与交付报告 m5_fluent_ease.md §3；
/// 公式族单调减速，无过冲）：
/// OutFluent(0.5) = 1 - 0.5^P → P=2:0.75 / P=3:0.875 / P=4:0.9375 / P=5:0.96875 / P=6:0.984375。
/// </para>
/// <para>
/// ⚠️[参数待重标定] 默认 P=3 为 PCL2 Middle 平价起点值，非最终体感值；各场景 P 与时长
/// 留真机体感复验（经验复验纪律；DEV_PLAN_2.1 §11 全族标记）。<see cref="Power"/> 为依赖属性，
/// XAML/C# 均可调。
/// </para>
/// </summary>
public sealed class SwdmFluentEase : EasingFunctionBase
{
    /// <summary>默认功率 P=3（PCL2 AniEasePower.Middle）。</summary>
    public const double DefaultPower = 3.0;

    /// <summary>幂指数 P 的依赖属性：P 越大，减速越集中在尾部（尾段越「骤停」）。</summary>
    public static readonly DependencyProperty PowerProperty =
        DependencyProperty.Register(
            nameof(Power),
            typeof(double),
            typeof(SwdmFluentEase),
            new PropertyMetadata(DefaultPower));

    /// <summary>幂指数 P（须 &gt;0；默认 3=PCL2 Middle）。</summary>
    public double Power
    {
        get => (double)GetValue(PowerProperty);
        set => SetValue(PowerProperty, value);
    }

    /// <summary>
    /// 构造：EasingMode 显式设 EaseOut（PCL2 主用 OutFluent 语义；基类默认 EaseIn，
    /// 此处显式声明以免依赖基类默认值漂移）。
    /// </summary>
    public SwdmFluentEase() => EasingMode = EasingMode.EaseOut;

    /// <summary>
    /// 平滑开始（PCL2 AniEaseInFluent 等价：<c>u^P</c>）。
    /// 经基类 EaseOut 分派后：Ease(t)=1-(1-t)^P = PCL2 AniEaseOutFluent。
    /// </summary>
    protected override double EaseInCore(double normalizedTime)
        => Math.Pow(Math.Clamp(normalizedTime, 0.0, 1.0), Power);

    /// <summary>Freezable 克隆钩子（Storyboard 时钟树冻结所需，与内置缓动同模式）。</summary>
    protected override Freezable CreateInstanceCore() => new SwdmFluentEase();
}
