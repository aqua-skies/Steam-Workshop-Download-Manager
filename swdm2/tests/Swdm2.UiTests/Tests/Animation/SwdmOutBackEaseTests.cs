using System.Windows.Media.Animation;
using Swdm2.App.Ui.Controls;
using Xunit;

namespace Swdm2.UiTests.Tests.Animation;

/// <summary>
/// M4 自研 OutBack 缓动函数数学性质测试（R10 回弹过冲）。
/// <para>
/// 验证公式 Ease(t) = 1-(1-t)^P·cos(1.5πt)（PCL2 AniEaseOutBack 平价，
/// 对照 ModAnimation.vb:674-684）。断言 PCL2 源码平价采样点 + 真实峰值/时刻。
/// </para>
/// <para>
/// 证据链更正（弯路嫌疑已复验）：2.1 任务书引「峰值≈+8%@≈70% 时长」实为 P=2 曲线
/// 在 t=0.7 处的单点采样（f(0.7)=1.088892），非真峰值；真峰值 P=1.5→1.25805@0.5385、
/// P=2→1.177663@0.5143（本测试断言真值）。「峰值时刻∈[0.65,0.75]+幅度∈[1.05,1.09]」
/// 对本公式族数学不可同时满足（P→0 时时刻趋 2/3 但幅度趋 2.0；幅度 1.05-1.09 需
/// P∈[3.0,3.5]→时刻≈0.466-0.479）；幅度包络经 P 调节可达=重标定通道（见
/// Recalibrated_Power_Hits_Target_Amplitude_Envelope），最终值留真机体感复验。
/// </para>
/// </summary>
public sealed class SwdmOutBackEaseTests
{
    private const double Tolerance = 1e-9;

    private static double Pcl2OutBack(double t, double p)
        => 1.0 - Math.Pow(1.0 - t, p) * Math.Cos(1.5 * Math.PI * t);

    [WpfFact]
    public void Endpoints_Normalized_To_Zero_And_One()
    {
        var ease = new SwdmOutBackEase();
        Assert.Equal(0.0, ease.Ease(0.0), Tolerance);
        Assert.Equal(1.0, ease.Ease(1.0), Tolerance);
    }

    [WpfFact]
    public void Ease_Matches_Pcl2_Formula_At_Sample_Points()
    {
        var ease = new SwdmOutBackEase(); // 默认 P=1.5（PCL2 Middle）
        foreach (var t in new[] { 0.1, 0.2, 1.0 / 3.0, 0.5, 0.7, 0.9 })
            Assert.Equal(Pcl2OutBack(t, 1.5), ease.Ease(t), 1e-12);
    }

    [WpfFact]
    public void Crosses_Final_Value_At_Exactly_One_Third_Duration()
    {
        // PCL2「有效时间 1/3」不变量：f(1/3)=1 精确（cos(π/2)=0 项归零）
        Assert.Equal(1.0, new SwdmOutBackEase().Ease(1.0 / 3.0), Tolerance);
    }

    [WpfFact]
    public void Peak_Time_And_Amplitude_Match_Pcl2_Middle()
    {
        var ease = new SwdmOutBackEase(); // 默认 P=1.5
        var (t, v) = FindPeak(ease);
        Assert.Equal(0.5385, t, 0.02);
        Assert.Equal(1.25805, v, 0.01);
    }

    [WpfFact]
    public void Peak_Time_And_Amplitude_Match_Pcl2_Weak()
    {
        var ease = new SwdmOutBackEase { Power = 2.0 }; // PCL2 Weak 档
        var (t, v) = FindPeak(ease);
        Assert.Equal(0.5143, t, 0.02);
        Assert.Equal(1.177663, v, 0.01);
    }

    [WpfFact]
    public void No_Envelope_Violation_Within_Open_Interval()
    {
        // 包络不越界：t∈(0,1) 内 0≤f(t)≤峰值（无负向预期穿透、无超峰值的越界帧）
        var ease = new SwdmOutBackEase();
        var (_, peak) = FindPeak(ease);
        for (var i = 1; i < 2000; i++)
        {
            var t = i / 2000.0;
            var v = ease.Ease(t);
            Assert.True(v >= -Tolerance, $"f({t})={v} dips below zero");
            Assert.True(v <= peak + Tolerance, $"f({t})={v} exceeds peak {peak}");
        }
    }

    [WpfFact]
    public void Bounce_Region_Strictly_After_One_Third_And_Monotone_Settle()
    {
        var ease = new SwdmOutBackEase();
        // 过冲段：t∈(1/3,1] 时 f(t)≥1（1/3 之后才开始回弹）
        for (var i = 667; i <= 2000; i++)
        {
            var v = ease.Ease(i / 2000.0);
            Assert.True(v >= 1.0 - 1e-9, $"f({i / 2000.0})={v} below 1 inside bounce region");
        }
        // 峰后单调回退至终值 1（回弹=过冲后回退，非振荡）
        var (peakT, _) = FindPeak(ease);
        var from = (int)Math.Ceiling(peakT * 2000);
        var prev = double.PositiveInfinity;
        for (var i = from; i <= 2000; i++)
        {
            var v = ease.Ease(i / 2000.0);
            Assert.True(v <= prev + 1e-9, "curve must be monotone decreasing after the peak");
            prev = v;
        }
    }

    [WpfFact]
    public void Recalibrated_Power_Hits_Target_Amplitude_Envelope()
    {
        // 幅度包络 [1.05,1.09]（任务书值）经 P∈[3.0,3.5] 可达——重标定通道已验证；
        // 峰值时刻此时≈0.466-0.479（本公式族固有界，任务书 65-75% 时刻档不可达）。
        foreach (var p in new[] { 3.0, 3.2, 3.5 })
        {
            var ease = new SwdmOutBackEase { Power = p };
            var (t, v) = FindPeak(ease);
            Assert.True(v >= 1.05 && v <= 1.09, $"P={p} peak {v} out of [1.05,1.09]");
            Assert.True(t < 0.5, $"P={p} peak time {t} expected < 0.5");
        }
    }

    [WpfFact]
    public void EaseIn_Mode_Matches_Pcl2_AniEaseInBack_Mirror()
    {
        // 构造默认 EaseOut；显式 EaseIn=PCL2 AniEaseInBack 平价（u^P·cos(1.5π(1-u))）
        var ease = new SwdmOutBackEase { EasingMode = EasingMode.EaseIn };
        Assert.Equal(Math.Pow(0.5, 1.5) * Math.Cos(1.5 * Math.PI * 0.5), ease.Ease(0.5), 1e-12);
        Assert.True(ease.Ease(0.2) < 0, "InBack should anticipate below zero (PCL2 InBack parity)");
    }

    [WpfFact]
    public void Power_Property_Default_And_Settable()
    {
        Assert.Equal(1.5, SwdmOutBackEase.DefaultPower);
        var ease = new SwdmOutBackEase();
        Assert.Equal(1.5, ease.Power);
        Assert.Equal(EasingMode.EaseOut, ease.EasingMode); // OutBack 语义默认
        ease.Power = 4.0;
        Assert.Equal(4.0, ease.Power);
        // P 影响曲线输出（P=4 在 t=0.7 处 ≈1.008 vs 默认 ≈1.162）
        Assert.NotEqual(new SwdmOutBackEase().Ease(0.7), ease.Ease(0.7));
    }

    private static (double t, double v) FindPeak(SwdmOutBackEase ease)
    {
        var t = 0.0;
        var v = double.MinValue;
        for (var i = 1; i <= 20000; i++)
        {
            var tt = i / 20000.0;
            var vv = ease.Ease(tt);
            if (vv > v)
            {
                t = tt;
                v = vv;
            }
        }
        return (t, v);
    }
}
