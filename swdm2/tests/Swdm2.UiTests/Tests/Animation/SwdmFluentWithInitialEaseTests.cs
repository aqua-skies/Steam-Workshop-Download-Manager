using System.Windows.Media.Animation;
using Swdm2.App.Ui.Controls;
using Xunit;

namespace Swdm2.UiTests.Tests.Animation;

/// <summary>
/// M5 自研「保留初速度的平滑结束」缓动数学性质测试（gui 域 2.1 波次 2）。
/// <para>
/// 被测：<see cref="SwdmFluentWithInitialEase"/>（Ui/Controls/SwdmFluentWithInitialEase.cs），
/// PCL2 <c>AniEaseOutFluentWithInitial</c> 等价（<c>ModAnimation.vb:638-654</c> 只读对照）：
/// α=v0·T/D−1（钳 ≥0），Ease(t)=(α+1)t/(1+αt)。构造默认 EasingMode=EaseOut，
/// WPF 基类分派 1-EaseInCore(1-t) 恒等恢复 PCL2 公式（镜像恒等式数值证明见交付报告
/// m5_fluent_ease.md §4，误差 ≤3.3e-16）。
/// </para>
/// <para>
/// 数值基准=双源核验：①本测试内独立公式复算 oracle；②Python 3.12.10 math_computation
/// 回执（2026-10-10，runId vibe-math-v5-C-Users-Lenovo-Desktop-steam-mod-program-ed838977eac1，
/// scriptHash eace5b27，回执 sha256 9a8b313d）。
/// </para>
/// <para>
/// ⚠️SP-2 编译纪律：本测试全部使用 [WpfFact] + 方法内联用例数组循环（Xunit.StaFact 2.1.7
/// 无 WpfInlineData；裸 [Theory]/[InlineData] 撞 xunit 双义 CS0433；禁 MemberData）。
/// </para>
/// <para>
/// ⚠️[参数须实测重标定]：v0/T/D 量纲组合（PCL2 MyCard.vb:228-249: 4000/5000 px/s 等）为
/// VB 栈起点值，SWDM 栈落地后须实测重标定（经验复验纪律；DEV_PLAN_2.1 §11）。
/// </para>
/// </summary>
public sealed class SwdmFluentWithInitialEaseTests
{
    /// <summary>PCL2 AniEaseOutFluentWithInitial 公式独立复算（测试 oracle，源 1）。</summary>
    private static double Pcl2WithInitial(double t, double alpha) =>
        (alpha + 1.0) * t / (1.0 + alpha * t);

    // ===== α 推导（PCL2 ModAnimation.vb:645-648 语义） =====

    [WpfFact]
    public void Alpha_Derivation_Matches_Pcl2_Semantics()
    {
        // (v0 px/s, T s, D px, 期望 α)：α=v0·T/D−1，钳 ≥0
        var cases = new[]
        {
            (v0: 200.0, t: 1.0, d: 100.0, alpha: 1.0),   // 归一化初速度=2
            (v0: 500.0, t: 0.3, d: 100.0, alpha: 0.5),   // 类默认量纲组合
            (v0: 300.0, t: 1.0, d: 100.0, alpha: 2.0),   // 归一化初速度=3
            (v0: 600.0, t: 0.5, d: 200.0, alpha: 0.5),   // 量纲缩放不变性
            (v0: 100.0, t: 1.0, d: 100.0, alpha: 0.0),   // 边界：初速度=平均速度 → 线性
            (v0: 50.0, t: 1.0, d: 100.0, alpha: 0.0),    // 初速度低于平均速度 → 钳 0（PCL2 原语义）
        };
        foreach (var (v0, t, d, alpha) in cases)
        {
            var ease = new SwdmFluentWithInitialEase(v0, t, d);
            Assert.Equal(alpha, ease.Alpha, 9);
        }
    }

    // ===== 端点 =====

    [WpfFact]
    public void Endpoints_Normalized_To_Zero_And_One()
    {
        foreach (var (v0, t, d) in new[]
        {
            (200.0, 1.0, 100.0),   // α=1
            (500.0, 0.3, 100.0),   // α=0.5（默认）
            (300.0, 1.0, 100.0),   // α=2
            (50.0, 1.0, 100.0),    // α=0（退化为线性）
        })
        {
            var ease = new SwdmFluentWithInitialEase(v0, t, d);
            Assert.Equal(0.0, ease.Ease(0.0), 9);
            Assert.Equal(1.0, ease.Ease(1.0), 9);
        }
    }

    // ===== 与 PCL2 公式逐点比对（EaseOut 分派接线验证） =====

    [WpfFact]
    public void EaseOut_Dispatch_Matches_Pcl2_Formula_On_Grid()
    {
        // 分派恒等式 1-EaseInCore(1-t) ≡ (α+1)t/(1+αt) 的运行时实证（数值证明见报告 §4）
        foreach (var alpha in new[] { 0.5, 1.0, 2.0 })
        {
            // 由量纲组合反推 α：取 T=1,D=100，v0=100·(1+α)
            var ease = new SwdmFluentWithInitialEase(100.0 * (1.0 + alpha), 1.0, 100.0);
            Assert.Equal(alpha, ease.Alpha, 9);
            for (var i = 0; i <= 20; i++)
            {
                var t = i / 20.0;
                Assert.Equal(Pcl2WithInitial(t, alpha), ease.Ease(t), 9);
            }
        }
    }

    [WpfFact]
    public void Sample_Points_Match_Reference_Values()
    {
        // α=1（v0=200,T=1,D=100）样本值（Python 回执 §3 双源一致）：
        var ease = new SwdmFluentWithInitialEase(200.0, 1.0, 100.0);
        Assert.Equal(0.4, ease.Ease(0.25), 9);          // 2·0.25/1.25
        Assert.Equal(2.0 / 3.0, ease.Ease(0.5), 9);     // 2·0.5/1.5
        Assert.Equal(6.0 / 7.0, ease.Ease(0.75), 9);    // 2·0.75/1.75
    }

    // ===== 曲线形状不变量（单调增 + 凹 = 持续减速，无过冲） =====

    [WpfFact]
    public void Curve_Is_Monotone_Increasing_And_Concave()
    {
        var ease = new SwdmFluentWithInitialEase(200.0, 1.0, 100.0); // α=1
        var prev = -1.0;
        var prevSlope = double.PositiveInfinity;
        const int n = 200;
        for (var i = 0; i <= n; i++)
        {
            var t = i / (double)n;
            var v = ease.Ease(t);
            Assert.True(v >= prev - 1e-12, "WithInitial 全程单调递增");
            if (i > 0)
            {
                var slope = v - prev;
                Assert.True(slope <= prevSlope + 1e-9, "斜率单调不增=平滑减速到停止");
                prevSlope = slope;
            }
            prev = v;
        }
        Assert.Equal(1.0, prev, 9);
    }

    [WpfFact]
    public void Curve_Stays_Above_Linear_And_Within_Bounds()
    {
        // f(t)-t = αt(1-t)/(1+αt) ≥ 0：先快后慢，且全程不越 [0,1]
        var ease = new SwdmFluentWithInitialEase(200.0, 1.0, 100.0); // α=1
        for (var i = 0; i <= 200; i++)
        {
            var t = i / 200.0;
            var v = ease.Ease(t);
            Assert.True(v >= t - 1e-12, $"f({t})={v} dips below linear");
            Assert.True(v >= 0.0 && v <= 1.0 + 1e-12, $"f({t})={v} 越界 [0,1]");
        }
    }

    // ===== 初速度保留量纲（核心不变量） =====

    [WpfFact]
    public void Initial_Velocity_Preserved_In_Physical_Dimensions()
    {
        // f'(0)=α+1=v0·T/D：首帧归一化斜率=归一化初速度 → 反推物理初速度 v0=f'(0)·D/T
        var cases = new[]
        {
            (v0: 200.0, t: 1.0, d: 100.0),  // α=1 → f'(0)=2
            (v0: 500.0, t: 0.3, d: 100.0),  // α=0.5 → f'(0)=1.5
            (v0: 300.0, t: 1.0, d: 100.0),  // α=2 → f'(0)=3
        };
        const double h = 1e-6;
        foreach (var (v0, t, d) in cases)
        {
            var ease = new SwdmFluentWithInitialEase(v0, t, d);
            var slope0 = (ease.Ease(h) - ease.Ease(0.0)) / h;
            var v0Measured = slope0 * d / t; // px/s
            // 精度 2：一阶差分误差 O(α·h·v0)≈6e-4（α=2 档），precision=3 的 5e-4 容差不足
            Assert.Equal(v0, v0Measured, 2);
        }
    }

    [WpfFact]
    public void Terminal_Velocity_Attenuates_As_Expected()
    {
        // f'(1)=1/(1+α)：末速衰减（平滑减速到接近停止，非瞬停）
        var ease = new SwdmFluentWithInitialEase(200.0, 1.0, 100.0); // α=1 → f'(1)=0.5
        const double h = 1e-6;
        var slope1 = (ease.Ease(1.0) - ease.Ease(1.0 - h)) / h;
        Assert.Equal(0.5, slope1, 4);
    }

    // ===== PCL2 退化语义（初速度低于平均速度 → 线性） =====

    [WpfFact]
    public void Below_Average_Initial_Velocity_Degrades_To_Linear()
    {
        // PCL2 ModAnimation.vb:647「初速度小于平均速度时，退化为线性」
        var ease = new SwdmFluentWithInitialEase(50.0, 1.0, 100.0); // α=-0.5 → 钳 0
        Assert.Equal(0.0, ease.Alpha, 9);
        for (var i = 0; i <= 20; i++)
        {
            var t = i / 20.0;
            Assert.Equal(t, ease.Ease(t), 9);
        }
    }

    // ===== WPF 动画集成形态 =====

    [WpfFact]
    public void DoubleAnimation_Accepts_Easing_Function()
    {
        var ease = new SwdmFluentWithInitialEase();
        var anim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(300))
        {
            EasingFunction = ease
        };
        Assert.Same(ease, anim.EasingFunction);
        Assert.Equal(EasingMode.EaseOut, ease.EasingMode); // 默认 Out 语义（PCL2 平价）
    }

    [WpfFact]
    public void Constructor_Defaults_And_Dependency_Properties()
    {
        // 无参构造默认量纲组合：v0=500,T=0.3,D=100 → α=0.5
        var ease = new SwdmFluentWithInitialEase();
        Assert.Equal(SwdmFluentWithInitialEase.DefaultInitialVelocity, ease.InitialVelocity);
        Assert.Equal(SwdmFluentWithInitialEase.DefaultDurationSeconds, ease.DurationSeconds);
        Assert.Equal(SwdmFluentWithInitialEase.DefaultTotalDistance, ease.TotalDistance);
        Assert.Equal(0.5, ease.Alpha, 9);

        // 依赖属性可写且影响曲线输出（重标定通道）
        // 量纲重设：T=1（精确整除 300·1/100−1=2；默认 T=0.3 时 300·0.3/100=0.9 → α 钳 0）
        ease.DurationSeconds = 1.0;
        ease.InitialVelocity = 300.0; // → α=2
        Assert.Equal(2.0, ease.Alpha, 9);
        Assert.Equal(0.75, ease.Ease(0.5), 9); // 3·0.5/(1+2·0.5)
        Assert.NotEqual(new SwdmFluentWithInitialEase().Ease(0.5), ease.Ease(0.5));

        // 量纲非法一并退化为线性（XAML 安全，不抛异常）
        var bad = new SwdmFluentWithInitialEase(-10.0, 0.0, 0.0);
        Assert.Equal(0.0, bad.Alpha, 9);
        Assert.Equal(0.5, bad.Ease(0.5), 9);
    }

    [WpfFact]
    public void EaseIn_Mode_Yields_Swdm_Mirror_Curve()
    {
        // 显式 EaseIn=SWDM 镜像项「保留末速度的平滑开始」：u/(1+α(1-u))
        // （PCL2 无对应类，为 Out 曲线的数学镜像；首速 1/(1+α)、末速 1+α）
        var ease = new SwdmFluentWithInitialEase(300.0, 1.0, 100.0) // α=2
        {
            EasingMode = EasingMode.EaseIn
        };
        Assert.Equal(0.25, ease.Ease(0.5), 9); // 0.5/(1+2·0.5)=0.5/2
        // 镜像独立复算：1−Pcl2WithInitial(1−t)（与 Core 的 u/(1+α(1−u)) 不同计算路径）
        for (var i = 0; i <= 20; i++)
        {
            var t = i / 20.0;
            Assert.Equal(1.0 - Pcl2WithInitial(1.0 - t, 2.0), ease.Ease(t), 9);
        }
    }

    [WpfFact]
    public void Clone_Preserves_Parameters_And_Mode()
    {
        // Freezable 克隆钩子：Storyboard 冻结场景所需，参数/模式完整携带
        var ease = new SwdmFluentWithInitialEase(200.0, 1.0, 100.0); // α=1, EaseOut
        var clone = (SwdmFluentWithInitialEase)ease.Clone();
        Assert.NotSame(ease, clone);
        Assert.Equal(200.0, clone.InitialVelocity, 9);
        Assert.Equal(1.0, clone.DurationSeconds, 9);
        Assert.Equal(100.0, clone.TotalDistance, 9);
        Assert.Equal(1.0, clone.Alpha, 9);
        Assert.Equal(EasingMode.EaseOut, clone.EasingMode);
        Assert.Equal(ease.Ease(0.5), clone.Ease(0.5), 9);
    }
}
