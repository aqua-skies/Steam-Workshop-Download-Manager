using System.Windows;
using System.Windows.Media.Animation;

namespace Swdm2.App.Ui.Controls;

/// <summary>A finite WPF timing-system clock sampling one continuous physical trajectory.</summary>
internal sealed class SpringDoubleAnimation : DoubleAnimationBase
{
    internal double Start { get; set; }
    internal double Velocity { get; set; }
    internal double Target { get; set; }
    internal double Frequency { get; set; }
    internal double Damping { get; set; }
    internal SpringSample Sample(double seconds) => SpringMotion.Sample(Start,Velocity,Target,Frequency,Damping,seconds);
    protected override double GetCurrentValueCore(double defaultOriginValue,double defaultDestinationValue,AnimationClock animationClock)
        => Sample(animationClock.CurrentTime?.TotalSeconds ?? 0).Position;
    protected override Freezable CreateInstanceCore() => new SpringDoubleAnimation
        { Start=Start,Velocity=Velocity,Target=Target,Frequency=Frequency,Damping=Damping };
}
