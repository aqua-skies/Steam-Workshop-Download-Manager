using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Swdm2.App.Ui.Controls;

/// <summary>
/// A4「过冲回弹」(t55 D5.16;spec §2.10 A4):
/// 卡片/弹层放缩进入 scale 0.94→1,**300ms SwdmOutBackEase（2.1 M4 · 债#16 修正）**：
/// 2.0 现状=0.94→1.03→1 三关键帧堆叠 + QuinticEase = 假过冲（QuinticEase 无过冲语义，
/// 关键帧手摆的 3% 峰值非曲线产生）；现由 OutBack 曲线自身产生过冲回弹
/// （PCL2 AniEaseOutBack 平价）。统一换装入口=PopIn(entry)/PopOut(exit)。
/// A7 终态可断言：完成回调钉死 scale=1（中间过冲帧不得被采样为终态）。
/// ⚠️[参数待重标定] 0.94 起点/300ms 为 spec 起点值；P 与最终时长/幅度留真机体感复验
/// （P 经 <see cref="CreateEase"/> 返回实例的 Power 属性可调，默认 1.5=PCL2 Middle）。
/// </summary>
public static class Overshoot
{
    /// <summary>过冲回弹总时长 300ms(spec §2.10 A4)。</summary>
    public const int DurationMs = 300;

    /// <summary>进入起点缩放 0.94(spec)。</summary>
    public const double FromScale = 0.94;

    /// <summary>终态缩放 1.0(A7 钉死值）。</summary>
    public const double FinalScale = 1.0;

    /// <summary>
    /// 进入/退出动画的 OutBack 缓动曲线。<c>PopIn/PopOut</c> 与模型采样
    /// (<see cref="SampleEntryScale"/>) 同一来源；每次新建实例避免
    /// Storyboard 时钟树冻结冲突（与 BackEase 同模式）。
    /// </summary>
    public static SwdmOutBackEase CreateEase() => new SwdmOutBackEase();

    /// <summary>
    /// 进入曲线采样（模型=纯逻辑可断言，无需渲染）：
    /// t∈[0,1] → FromScale + (FinalScale-FromScale)·Ease(t)，t=0→0.94、t=1→1，
    /// 峰值=0.94+0.06×1.25805≈1.0155 @ t≈0.539（PCL2 Middle 档真值）。
    /// </summary>
    public static double SampleEntryScale(double timeFraction)
        => FromScale + (FinalScale - FromScale) * CreateEase().Ease(timeFraction);

    /// <summary>放缩进入（0.94→1，OutBack 曲线自带过冲回弹）。root=承载 ScaleTransform 的元素。</summary>
    public static void PopIn(FrameworkElement root, string track = "A4-pop")
    {
        if (root is null) return;
        AniHelper.StopAll(root);
        EnsureScale(root);
        var scale = (ScaleTransform)root.RenderTransform;
        scale.ScaleX = FromScale;
        scale.ScaleY = FromScale;
        var duration = TimeSpan.FromMilliseconds(DurationMs);
        var sb = new Storyboard();
        var kx = new DoubleAnimation(FromScale, FinalScale, duration) { EasingFunction = CreateEase() };
        var ky = new DoubleAnimation(FromScale, FinalScale, duration) { EasingFunction = CreateEase() };
        Storyboard.SetTarget(kx, root);
        Storyboard.SetTargetProperty(kx, new PropertyPath("(UIElement.RenderTransform).(ScaleTransform.ScaleX)"));
        Storyboard.SetTarget(ky, root);
        Storyboard.SetTargetProperty(ky, new PropertyPath("(UIElement.RenderTransform).(ScaleTransform.ScaleY)"));
        sb.Children.Add(kx);
        sb.Children.Add(ky);
        sb.Completed += (_, _) =>
        {
            // A7 终态钉死
            scale.ScaleX = FinalScale;
            scale.ScaleY = FinalScale;
        };
        sb.Begin();
    }

    /// <summary>放缩退出（1→0.94+淡出 200ms;反向配套，同 OutBack 曲线=PCL2 退出平价）。</summary>
    public static void PopOut(FrameworkElement root, string track = "A4-pop")
    {
        if (root is null) return;
        AniHelper.StopAll(root);
        EnsureScale(root);
        var sb = new Storyboard();
        var opacity = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(200));
        var scale = new DoubleAnimation(1, FromScale, TimeSpan.FromMilliseconds(200))
        { EasingFunction = CreateEase() };
        Storyboard.SetTarget(opacity, root);
        Storyboard.SetTargetProperty(opacity, new PropertyPath(UIElement.OpacityProperty));
        Storyboard.SetTarget(scale, root);
        Storyboard.SetTargetProperty(scale, new PropertyPath("(UIElement.RenderTransform).(ScaleTransform.ScaleX)"));
        sb.Children.Add(opacity);
        sb.Children.Add(scale);
        sb.Begin();
    }

    /// <summary>Elastic 备选通道（spec"弹 2 次"):1→1.06→0.98→1。</summary>
    public static void ElasticPopIn(FrameworkElement root, string track = "A4-elastic")
    {
        if (root is null) return;
        AniHelper.StopAll(root);
        EnsureScale(root);
        var anim = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(DurationMs) };
        anim.KeyFrames.Add(new LinearDoubleKeyFrame(FromScale, KeyTime.FromPercent(0)));
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(1.06, KeyTime.FromPercent(0.5), new ElasticEase()));
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(0.98, KeyTime.FromPercent(0.75), new ElasticEase()));
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(FinalScale, KeyTime.FromPercent(1)));
        var sb = new Storyboard();
        Storyboard.SetTarget(anim, root);
        Storyboard.SetTargetProperty(anim, new PropertyPath("(UIElement.RenderTransform).(ScaleTransform.ScaleX)"));
        sb.Children.Add(anim);
        sb.Completed += (_, _) => ((ScaleTransform)root.RenderTransform).ScaleX = FinalScale;
        sb.Begin();
    }

    private static void EnsureScale(FrameworkElement fe)
    {
        if (fe.RenderTransform is ScaleTransform) return;
        fe.RenderTransform = new ScaleTransform(FromScale, FromScale);
        fe.RenderTransformOrigin = new Point(0.5, 0.5);
    }
}
