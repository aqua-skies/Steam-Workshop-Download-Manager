using System.Windows;
using System.Windows.Media.Animation;

namespace Swdm2.App.Ui.Controls;

/// <summary>
/// SWDM 2.1 M5 自研「保留初速度的平滑结束」缓动（消除动画从零速度突然起步的顿挫；
/// SWDM 2.0 无任何初速度项缓动，此为体验打磨新增项）。
/// <para>
/// 公式（与 PCL2 <c>AniEaseOutFluentWithInitial</c> 等价，只读对照
/// <c>PCL2_ref\Plain Craft Launcher 2\Modules\Base\ModAnimation.vb:638-654</c>）：
/// <code>α = v0·T/D - 1（归一化初速度 - 1；α &lt; 0 时钳为 0 = 退化为线性）</code>
/// <code>Ease(t) = (α+1)·t / (1 + α·t)   （α=0 时 Ease(t)=t）</code>
/// 其中 v0=初速度（px/s）、T=总时长（s）、D=总路程（px）。
/// </para>
/// <para>
/// 语义对照：动画物体带着既有初速度 v0 平滑减速到停止（终值 1），消除「突然从零速度
/// 开始」的顿挫。PCL2 唯一真实调用=卡片高度展开/收回的减速段
/// (<c>Controls\MyCard.vb:228-249</c>：InitSpeed=4000/5000 px/s、EaseLength=150-200 px、
/// EaseTime=150-400 ms；匀速段在前，减速段接续=滑动惯性的体感来源）。SWDM 接线候选=
/// 平滑滚动续算 / 卡片高度动画 / 阴影高度等位移类（接线属后续任务，不在本类范围）。
/// </para>
/// <para>
/// 实现方式（与 SwdmFluentEase / SwdmOutBackEase 同族工程模式）：<see cref="EaseInCore"/>
/// 存 PCL2 公式的**时间镜像** <c>u/(1+α(1-u))</c>，构造默认
/// <see cref="EasingFunctionBase.EasingMode"/> = EaseOut；WPF 基类 EaseOut 分派
/// <c>1-EaseInCore(1-t)</c> **精确导出 PCL2 公式**（恒等式
/// <c>1-(1-t)/(1+αt) ≡ (α+1)t/(1+αt)</c>，2026-10-10 Python 3.12 数值复核全 α 段
/// 误差 ≤3.3e-16，见交付报告 m5_fluent_ease.md §4）。显式设 EaseIn 得 SWDM 镜像项
/// 「保留末速度的平滑开始」（首速 1/(1+α)、末速 1+α；PCL2 无对应类，为数学镜像非平价）。
/// </para>
/// <para>
/// 不变量（2026-10-10 实算复核，见 SwdmFluentWithInitialEaseTests）：
/// <list type="bullet">
/// <item>f(0)=0、f(1)=1 精确成立</item>
/// <item>f'(0)=α+1=v0·T/D（首帧斜率=归一化初速度：初速度量纲保留）</item>
/// <item>f'(1)=1/(1+α)（末速衰减为平均速度的 1/(1+α)，平滑减速到接近停止）</item>
/// <item>f(t)-t = αt(1-t)/(1+αt) ≥ 0（曲线全程不低于线性=先快后慢）</item>
/// <item>α&lt;0（初速度低于平均速度）退化为线性（PCL2 ModAnimation.vb:647 原语义）</item>
/// <item>f 单调递增且凹（持续减速，无过冲）</item>
/// </list>
/// 样本值：α=1（v0=200,T=1,D=100）→ f(0.25)=0.4 / f(0.5)=2/3≈0.6667 / f(0.75)=6/7≈0.8571。
/// </para>
/// <para>
/// ⚠️[参数待重标定] 默认量纲组合（v0=500 px/s、T=0.3 s、D=100 px → α=0.5）为 PCL2
/// 场景量级（4000/5000 px/s 卡片动画）按 SWDM 标尺缩比的起点值，非最终体感值；
/// 各场景 v0/T/D 留真机体感复验（经验复验纪律；DEV_PLAN_2.1 §11 全族标记）。
/// <see cref="InitialVelocity"/>/<see cref="DurationSeconds"/>/<see cref="TotalDistance"/>
/// 均为依赖属性，XAML/C# 均可调。
/// </para>
/// </summary>
public sealed class SwdmFluentWithInitialEase : EasingFunctionBase
{
    /// <summary>默认初速度 v0=500 px/s（PCL2 量级起点值的 SWDM 缩比）。</summary>
    public const double DefaultInitialVelocity = 500.0;

    /// <summary>默认总时长 T=0.3 s（PCL2 平滑滚动时长平价）。</summary>
    public const double DefaultDurationSeconds = 0.3;

    /// <summary>默认总路程 D=100 px（量纲锚点；与 v0/T 组合给出 α=0.5）。</summary>
    public const double DefaultTotalDistance = 100.0;

    /// <summary>初速度 v0 的依赖属性（px/s；须 ≥0）。</summary>
    public static readonly DependencyProperty InitialVelocityProperty =
        DependencyProperty.Register(
            nameof(InitialVelocity),
            typeof(double),
            typeof(SwdmFluentWithInitialEase),
            new PropertyMetadata(DefaultInitialVelocity));

    /// <summary>总时长 T 的依赖属性（s；须 &gt;0）。</summary>
    public static readonly DependencyProperty DurationSecondsProperty =
        DependencyProperty.Register(
            nameof(DurationSeconds),
            typeof(double),
            typeof(SwdmFluentWithInitialEase),
            new PropertyMetadata(DefaultDurationSeconds));

    /// <summary>总路程 D 的依赖属性（px；须 &gt;0）。</summary>
    public static readonly DependencyProperty TotalDistanceProperty =
        DependencyProperty.Register(
            nameof(TotalDistance),
            typeof(double),
            typeof(SwdmFluentWithInitialEase),
            new PropertyMetadata(DefaultTotalDistance));

    /// <summary>初速度 v0（px/s；默认 500）。</summary>
    public double InitialVelocity
    {
        get => (double)GetValue(InitialVelocityProperty);
        set => SetValue(InitialVelocityProperty, value);
    }

    /// <summary>总时长 T（s；默认 0.3）。</summary>
    public double DurationSeconds
    {
        get => (double)GetValue(DurationSecondsProperty);
        set => SetValue(DurationSecondsProperty, value);
    }

    /// <summary>总路程 D（px；默认 100）。</summary>
    public double TotalDistance
    {
        get => (double)GetValue(TotalDistanceProperty);
        set => SetValue(TotalDistanceProperty, value);
    }

    /// <summary>
    /// 归一化初速度余量 α = v0·T/D - 1，钳 ≥0（PCL2 ModAnimation.vb:645-648 语义）。
    /// 量纲非法（v0&lt;0 / T≤0 / D≤0 / 非有限值）时返回 0（即退化为线性曲线，
    /// 与 PCL2「初速度小于平均速度时退化为线性」同一处理口径，不抛异常以保 XAML 安全）。
    /// </summary>
    public double Alpha
    {
        get
        {
            var v0 = InitialVelocity;
            var t = DurationSeconds;
            var d = TotalDistance;
            if (!double.IsFinite(v0) || !double.IsFinite(t) || !double.IsFinite(d))
                return 0.0;
            if (v0 < 0.0 || t <= 0.0 || d <= 0.0)
                return 0.0;
            return Math.Max(v0 * t / d - 1.0, 0.0);
        }
    }

    /// <summary>
    /// 构造（XAML 友好）：默认量纲组合（v0=500 px/s、T=0.3 s、D=100 px → α=0.5）；
    /// EasingMode 显式设 EaseOut（PCL2 AniEaseOutFluentWithInitial 主用 Out 语义；
    /// 基类默认 EaseIn，此处显式声明以免依赖基类默认值漂移）。
    /// </summary>
    public SwdmFluentWithInitialEase() => EasingMode = EasingMode.EaseOut;

    /// <summary>
    /// 构造（PCL2 调用形态，等价 MyCard.vb:249 的 <c>New AniEaseOutFluentWithInitial(InitSpeed, EaseTime/1000, EaseLength)</c>）。
    /// </summary>
    /// <param name="initialVelocity">初速度 v0（px/s；须 ≥0）。</param>
    /// <param name="durationSeconds">总时长 T（s；须 &gt;0）。</param>
    /// <param name="totalDistance">总路程 D（px；须 &gt;0）。</param>
    public SwdmFluentWithInitialEase(double initialVelocity, double durationSeconds, double totalDistance)
        : this()
    {
        InitialVelocity = initialVelocity;
        DurationSeconds = durationSeconds;
        TotalDistance = totalDistance;
    }

    /// <summary>
    /// 平滑开始镜像（SWDM 镜像项，非 PCL2 平价）：<c>u/(1+α(1-u))</c>。
    /// 经基类 EaseOut 分派后：Ease(t)=1-EaseInCore(1-t)=(α+1)t/(1+αt)= PCL2
    /// AniEaseOutFluentWithInitial 公式（ModAnimation.vb:649-653）；α=0 时恒为线性。
    /// </summary>
    protected override double EaseInCore(double normalizedTime)
    {
        var u = Math.Clamp(normalizedTime, 0.0, 1.0);
        var a = Alpha;
        return u / (1.0 + a * (1.0 - u));
    }

    /// <summary>Freezable 克隆钩子（Storyboard 时钟树冻结所需，与内置缓动同模式；
    /// Clone 时依赖属性由基类 ShadowCopy 携带，EasingMode 同为依赖属性自动复制）。</summary>
    protected override Freezable CreateInstanceCore() => new SwdmFluentWithInitialEase();
}
