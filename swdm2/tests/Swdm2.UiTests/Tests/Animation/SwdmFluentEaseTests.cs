using System.Windows.Media.Animation;
using Swdm2.App.Ui.Controls;
using Xunit;

namespace Swdm2.UiTests.Tests.Animation;

/// <summary>
/// M5 自研 Fluent 幂函数缓动数学性质测试（gui 域 2.1 波次 2）。
/// <para>
/// 被测：<see cref="SwdmFluentEase"/>（Ui/Controls/SwdmFluentEase.cs，leader 已复核通过），
/// PCL2 AniEaseInFluent/AniEaseOutFluent 等价（<c>ModAnimation.vb:599-608 / :612-621</c>，
/// 快照只读）：EaseInCore(u)=u^P；构造默认 EasingMode=EaseOut → Ease(t)=1-(1-t)^P。
/// </para>
/// <para>
/// 数值基准=双源核验：①本测试内独立公式复算 oracle；②Python 3.12.10 math_computation
/// 回执（2026-10-10，runId vibe-math-v5-C-Users-Lenovo-Desktop-steam-mod-program-ed838977eac1，
/// scriptHash eace5b27，回执 sha256 9a8b313d）。样本参考值与 SwdmFluentEase.cs:28-30
/// 文档注释三处一致（产品类注释、本测试、交付报告 m5_fluent_ease.md §3）。
/// </para>
/// <para>
/// ⚠️SP-2 编译纪律：本测试全部使用 [WpfFact] + 方法内联用例数组循环。Xunit.StaFact 2.1.7
/// 只提供 WpfFact/WpfTheory 且**无 WpfInlineData**；裸 [Theory]/[InlineData] 撞 xunit
/// 双义 CS0433，[WpfTheory]+不存在的特性=编译错误（前任草稿即栽此坑）。域内零参数化
/// 测试先例，禁 MemberData。新测试只允许 [WpfFact] 单一模式。
/// </para>
/// <para>
/// ⚠️[参数须实测重标定]：P 档（PCL2 AniEasePower Weak=2/Middle=3/Strong=4/ExtraStrong=5）
/// 与各场景时长均为 PCL2 VB 栈起点值，SWDM 栈落地后必须实测重标定（经验复验纪律；
/// DEV_PLAN_2.1 §11）。P=6 为 PCL2 平滑滚动指数（MyScrollViewer.vb:28）——
/// SmoothScrollViewer 现用 QuinticEase（^5）冒充=债#16，接线属 G-R10 后续任务。
/// </para>
/// </summary>
public sealed class SwdmFluentEaseTests
{
    /// <summary>PCL2 AniEaseOutFluent 独立复算（测试 oracle，源 1）。</summary>
    private static double Pcl2OutFluent(double t, double p) =>
        1.0 - Math.Pow(1.0 - t, p);

    // ===== 端点（PCL2 In/OutFluent 公式在 0/1 处均归位） =====

    [WpfFact]
    public void Endpoints_Normalized_To_Zero_And_One()
    {
        // PCL2 AniEasePower 全档（Weak=2/Middle=3/Strong=4/ExtraStrong=5）+ 滚动档 6
        foreach (var p in new[] { 2.0, 3.0, 4.0, 5.0, 6.0 })
        {
            var ease = new SwdmFluentEase { Power = p };
            Assert.Equal(0.0, ease.Ease(0.0), 9);
            Assert.Equal(1.0, ease.Ease(1.0), 9);
        }
    }

    // ===== 任务指定采样点（0.5；SwdmFluentEase.cs:30 样本参考值表） =====

    [WpfFact]
    public void Half_Point_Matches_Pcl2_Reference_Table()
    {
        // 双源核验（手算 + Python 回执 §1）三处一致的样本值表：
        // OutFluent(0.5) = 1 - 0.5^P
        var cases = new[]
        {
            (p: 2.0, expected: 0.75),        // 1-0.5^2（Weak）
            (p: 3.0, expected: 0.875),       // 1-0.5^3（Middle，类默认）
            (p: 4.0, expected: 0.9375),      // 1-0.5^4（Strong）
            (p: 5.0, expected: 0.96875),     // 1-0.5^5（ExtraStrong）
            (p: 6.0, expected: 0.984375),    // 1-0.5^6（PCL2 平滑滚动档）
        };
        foreach (var (p, expected) in cases)
        {
            var ease = new SwdmFluentEase { Power = p };
            Assert.Equal(expected, ease.Ease(0.5), 9);
        }
    }

    [WpfFact]
    public void Quarter_Point_Matches_Pcl2_Reference()
    {
        // 辅助采样点：OutFluent(0.25) = 1 - 0.75^P（Python 回执 §2 双源一致）
        var cases = new[]
        {
            (p: 2.0, expected: 0.4375),
            (p: 3.0, expected: 0.578125),
            (p: 4.0, expected: 0.68359375),
            (p: 5.0, expected: 0.7626953125),
            (p: 6.0, expected: 0.822021484375),
        };
        foreach (var (p, expected) in cases)
        {
            var ease = new SwdmFluentEase { Power = p };
            Assert.Equal(expected, ease.Ease(0.25), 9);
        }
    }

    // ===== 与 PCL2 公式逐点比对（EasingMode 分派接线验证） =====

    [WpfFact]
    public void EaseOut_Dispatch_Mirrors_Pcl2_Formula_On_Grid()
    {
        foreach (var p in new[] { 3.0, 6.0 }) // 默认档 + 平滑滚动替换锚点档（债#16）
        {
            var ease = new SwdmFluentEase { Power = p };
            for (var i = 0; i <= 20; i++)
            {
                var t = i / 20.0;
                Assert.Equal(Pcl2OutFluent(t, p), ease.Ease(t), 9);
            }
        }
    }

    [WpfFact]
    public void EaseIn_Mode_Yields_Pcl2_InFluent_Parity()
    {
        // 显式 EaseIn=PCL2 AniEaseInFluent 平价：Ease(t)=t^P（ModAnimation.vb:605-607）
        var ease = new SwdmFluentEase { Power = 3.0, EasingMode = EasingMode.EaseIn };
        Assert.Equal(0.015625, ease.Ease(0.25), 9); // 0.25^3
        for (var i = 0; i <= 20; i++)
        {
            var t = i / 20.0;
            Assert.Equal(Math.Pow(t, 3.0), ease.Ease(t), 9);
        }
    }

    // ===== 曲线形状不变量（平滑减速、无过冲） =====

    [WpfFact]
    public void Curve_Is_Monotone_Increasing_And_Concave()
    {
        var ease = new SwdmFluentEase { Power = 3.0 };
        var prev = -1.0;
        var prevSlope = double.PositiveInfinity;
        const int n = 100;
        for (var i = 0; i <= n; i++)
        {
            var t = i / (double)n;
            var v = ease.Ease(t);
            Assert.True(v >= prev - 1e-12, "OutFluent 全程单调递增（平滑减速=不停住回退）");
            if (i > 0)
            {
                var slope = v - prev;
                Assert.True(slope <= prevSlope + 1e-9,
                    "OutFluent 斜率单调不增=减速集中在尾部（PCL2「平滑结束」语义）");
                prevSlope = slope;
            }
            prev = v;
        }
        Assert.Equal(1.0, prev, 9);
    }

    [WpfFact]
    public void Never_Overshoots_Final_Value()
    {
        // 与 OutBack（回弹族）的性质对照：Fluent 族 0≤f(t)≤1 全程无过冲
        var ease = new SwdmFluentEase();
        for (var i = 0; i <= 200; i++)
        {
            var v = ease.Ease(i / 200.0);
            Assert.True(v >= 0.0 && v <= 1.0 + 1e-12, $"f({i / 200.0})={v} 越界 [0,1]");
        }
    }

    // ===== WPF 动画集成形态 =====

    [WpfFact]
    public void DoubleAnimation_Accepts_Easing_Function()
    {
        var ease = new SwdmFluentEase();
        var anim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(300))
        {
            EasingFunction = ease
        };
        Assert.Same(ease, anim.EasingFunction);
        Assert.Equal(SwdmFluentEase.DefaultPower, ease.Power);
    }

    [WpfFact]
    public void Power_Property_Default_And_Settable()
    {
        Assert.Equal(3.0, SwdmFluentEase.DefaultPower);
        var ease = new SwdmFluentEase();
        Assert.Equal(3.0, ease.Power);
        Assert.Equal(EasingMode.EaseOut, ease.EasingMode); // OutFluent 语义默认
        ease.Power = 6.0; // PCL2 平滑滚动档
        Assert.Equal(6.0, ease.Power);
        // P 影响曲线输出（P=6 在 t=0.5 处 0.984375 vs 默认 0.875）
        Assert.Equal(0.984375, ease.Ease(0.5), 9);
        Assert.NotEqual(new SwdmFluentEase().Ease(0.5), ease.Ease(0.5));
    }
}
