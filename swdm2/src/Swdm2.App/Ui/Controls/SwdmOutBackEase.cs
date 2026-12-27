using System.Windows;
using System.Windows.Media.Animation;

namespace Swdm2.App.Ui.Controls;

/// <summary>
/// SWDM 2.1 M4 自研 OutBack 缓动函数（R10 回弹过冲；修正 2.0 债#16「以 QuinticEase 冒充回弹」）。
/// <para>
/// 公式（与 PCL2 <c>AniEaseOutBack</c> 等价，只读对照 <c>PCL2_ref\Plain Craft Launcher 2\Modules\Base\ModAnimation.vb:674-684</c>）：
/// <code>Ease(t) = 1 - (1-t)^P · cos(1.5π·t)</code>
/// </para>
/// <para>
/// 实现方式：重写抽象成员 <see cref="EaseInCore"/> 为 PCL2 <c>AniEaseInBack</c> 镜像
/// （<c>u^P·cos(1.5π(1-u))</c>），构造默认 <see cref="EasingFunctionBase.EasingMode"/> = EaseOut。
/// WPF 基类 EaseOut 分派 <c>1-EaseInCore(1-t)</c> 恰好导出上式；设 EasingMode=EaseIn
/// 则得到 PCL2 AniEaseInBack 平价（进入端 anticipation 回弹）。
/// </para>
/// <para>
/// P ↔ PCL2 功率档映射（PCL2 p = 3 - Power·0.5；枚举 Weak=2 / Middle=3 / Strong=4 / ExtraStrong=5）：
/// <list type="bullet">
/// <item>P=2（Weak）：峰值 ≈+17.8% @ t≈51.4%</item>
/// <item>P=1.5（Middle，本类默认）：峰值 ≈+25.8% @ t≈53.9%</item>
/// <item>P=1（Strong）：峰值 ≈+38.6% @ t≈57.0%</item>
/// <item>P=0.5（ExtraStrong）：峰值 ≈+60.2% @ t≈61.0%</item>
/// </list>
/// （数值为 2026-10-09 本任务实算复核值，见 M4 测试 SwdmOutBackEaseTests。）
/// </para>
/// <para>
/// 不变量：f(1/3)=1 精确成立（cos(π/2)=0 项归零）= PCL2「有效时间 1/3」——曲线在 1/3 时长处
/// 恰好到达终值，过冲只发生在其后；f(0)=0、f(1)=1（测试容差 1e-9）。
/// </para>
/// <para>
/// ⚠️[参数待重标定] 默认 P=1.5 为 PCL2 Middle 平价起点值，非最终体感值。最终 P 与各场景时长 /
/// 幅度留真机体感复验（<see cref="Power"/> 为依赖属性，XAML/C# 均可调）。
/// 幅度包络 [1.05,1.09] 经 P∈[3.0,3.5] 可达（峰值≈1.05-1.09，时刻随之降至 ≈0.466-0.479，
/// 为本公式族固有上界——P→0 时峰值时刻才趋于 2/3，但幅度同时趋于 2.0）。
/// </para>
/// <para>
/// 证据链更正（弯路嫌疑已复验）：2.1 任务书引「峰值≈+8% 出现在≈70% 时长处」实为
/// P=2 曲线在 t=0.7 处的单点采样值 f(0.7)=1.0889，被误读为峰值；真峰值见上表。
/// WPF 内置 BackEase（三次贝塞尔族）与本曲线性质不同，故按 gui_pcl2_ref.md §2.5 M4 自研同公式。
/// </para>
/// </summary>
public sealed class SwdmOutBackEase : EasingFunctionBase
{
    /// <summary>默认功率 P=1.5（PCL2 AniEasePower.Middle 等价：p=3-3·0.5）。</summary>
    public const double DefaultPower = 1.5;

    /// <summary>回弹功率 P 的依赖属性：P 越大，(1-t)^P 衰减越快、过冲幅度越小。</summary>
    public static readonly DependencyProperty PowerProperty =
        DependencyProperty.Register(
            nameof(Power),
            typeof(double),
            typeof(SwdmOutBackEase),
            new PropertyMetadata(DefaultPower));

    /// <summary>回弹功率 P（须 &gt;0；默认 1.5=PCL2 Middle）。</summary>
    public double Power
    {
        get => (double)GetValue(PowerProperty);
        set => SetValue(PowerProperty, value);
    }

    /// <summary>
    /// 构造：EasingMode 默认 EaseOut（本类语义=回弹结束；基类默认 EaseIn 不合语义，
    /// 且经 EaseOut 分派才导出 PCL2 AniEaseOutBack 公式）。XAML 可显式覆盖为 EaseIn
    /// 获得 AniEaseInBack 镜像语义。
    /// </summary>
    public SwdmOutBackEase() => EasingMode = EasingMode.EaseOut;

    /// <summary>
    /// 回弹开始镜像（PCL2 AniEaseInBack 等价：<c>u^P·cos(1.5π(1-u))</c>）。
    /// 经基类 EaseOut 分派后：Ease(t)=1-EaseInCore(1-t)=1-(1-t)^P·cos(1.5πt)。
    /// </summary>
    protected override double EaseInCore(double normalizedTime)
    {
        var t = Math.Clamp(normalizedTime, 0.0, 1.0);
        return Math.Pow(t, Power) * Math.Cos(1.5 * Math.PI * (1.0 - t));
    }

    /// <summary>Freezable 克隆钩子（Storyboard 时钟树冻结所需，与 BackEase 同模式）。</summary>
    protected override Freezable CreateInstanceCore() => new SwdmOutBackEase();
}
