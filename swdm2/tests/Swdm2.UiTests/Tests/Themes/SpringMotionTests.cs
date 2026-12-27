using Swdm2.App.Ui.Controls;
using Xunit;

namespace Swdm2.UiTests.Tests.Themes;

public sealed class SpringMotionTests
{
    [Theory]
    [InlineData(0.65)]
    [InlineData(1.0)]
    [InlineData(1.8)]
    public void Subdivision_Preserves_Position_And_Velocity_And_Settles(double damping)
    {
        var whole=SpringMotion.Sample(0.975,0.12,1,30,damping,0.137);
        var first=SpringMotion.Sample(0.975,0.12,1,30,damping,0.057);
        var split=SpringMotion.Sample(first.Position,first.Velocity,1,30,damping,0.080);
        Assert.Equal(whole.Position,split.Position,11);
        Assert.Equal(whole.Velocity,split.Velocity,11);
        var final=SpringMotion.Sample(0.975,0.12,1,30,damping,10);
        Assert.Equal(1,final.Position,10);Assert.Equal(0,final.Velocity,10);
    }
    [Fact]
    public void MidPress_Retarget_Is_C1_And_Release_Does_Not_Inject_A_New_Bounce()
    {
        var press=SpringMotion.Sample(1,0,0.975,80,1,0.025);
        var start=SpringMotion.Sample(press.Position,press.Velocity,1,30,0.65,0);
        Assert.Equal(press,start);
        const double dt=1e-7;
        var next=SpringMotion.Sample(start.Position,start.Velocity,1,30,0.65,dt);
        Assert.InRange(Math.Abs((next.Position-start.Position)/dt-start.Velocity),0,0.0001);
        var atRest=SpringMotion.Sample(1,0,1,30,0.65,0.1);
        Assert.Equal(new SpringSample(1,0),atRest);
        var down=SpringMotion.Sample(1,0,0.975,80,1,0.075);
        Assert.InRange(down.Position,0.975,0.976);
        for(var i=0;i<=300;i++)
            Assert.InRange(SpringMotion.Sample(down.Position,down.Velocity,1,30,0.65,i/1000d).Position,0.974,1.018);
    }
    [Fact]
    public void Glass_Release_Has_A_Small_Visible_Peak_And_Settles_After_200ms()
    {
        var samples = Enumerable.Range(0, 501).Select(ms =>
            SpringMotion.Sample(0.975, 0, 1, GlassInteraction.ReleaseFrequency,
                GlassInteraction.ReleaseDamping, ms / 1000d).Position).ToArray();
        Assert.InRange(samples.Max(), 1.010, 1.012);
        Assert.InRange(Array.IndexOf(samples, samples.Max()), 45, 70);
        Assert.All(samples.Skip(200), position => Assert.InRange(position, 0.9985, 1.0015));
    }

    [Fact]
    public void Invalid_Inputs_And_Large_Intervals_Remain_Finite()
    {
        Assert.Equal(new SpringSample(1,0),SpringMotion.Sample(double.NaN,double.NaN,1,30,1,1e100));
        Assert.Equal(new SpringSample(1,0),SpringMotion.Sample(0,4,1,30,0.65,double.PositiveInfinity));
        Assert.Equal(new SpringSample(0.8,2),SpringMotion.Sample(0.8,2,1,30,1,-1));
        Assert.Equal(new SpringSample(1,0),SpringMotion.Sample(0,1,1,0,1,1));
        foreach(var z in new[]{0.65,1,2})
        {
            var sample=SpringMotion.Sample(1,20,0,100,z,1e50);
            Assert.True(double.IsFinite(sample.Position)&&double.IsFinite(sample.Velocity));
            Assert.Equal(0,sample.Position,10);Assert.Equal(0,sample.Velocity,10);
        }
    }
}
