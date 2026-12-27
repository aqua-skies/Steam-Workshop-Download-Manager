using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Swdm2.App.Ui.Controls.HomeSphere;
using Swdm2.App.Ui.Pages;
using Xunit;

namespace Swdm2.UiTests.Tests.HomeSphere;

public sealed class DefaultGameCardMotionTests
{
    [Fact]
    public void Hover_Press_Release_And_Leave_Change_Targets_Without_Resetting_Position_Or_Velocity()
    {
        var state = new DefaultGameCardMotion();
        for (var i = 0; i < 90; i++) state.Advance(1d / 60);
        foreach (var input in new[] { (true, false, false), (true, false, true),
                     (true, false, false), (false, true, false), (false, false, false) })
        {
            var before = (state.X, state.Y, state.Scale, state.VerticalVelocity);
            state.SetInteraction(input.Item1, input.Item2, input.Item3, 1, -1);
            Assert.Equal(before, (state.X, state.Y, state.Scale, state.VerticalVelocity));
            state.Advance(0.001);
            Assert.InRange(Math.Abs(state.Y - before.Y), 0, 0.03);
            for (var i = 0; i < 30; i++) state.Advance(1d / 60);
        }
    }

    [Fact]
    public void Keyboard_Focus_Settles_Reading_And_Reset_Discards_All_Momentum()
    {
        var state = new DefaultGameCardMotion();
        for (var i = 0; i < 120; i++) state.Advance(1d / 60);
        state.SetInteraction(true, true, false, 1, 1);
        for (var i = 0; i < 240; i++) state.Advance(1d / 60);
        Assert.InRange(Math.Abs(state.X), 0, 0.00001);
        Assert.Equal(-1.2, state.Y, 5);
        Assert.InRange(Math.Abs(state.VerticalVelocity), 0, 0.00001);
        state.SetInteraction(true, false, true, -1, 1);
        state.Advance(0.04);
        state.Reset();
        Assert.Equal(0, state.X);
        Assert.Equal(0, state.Y);
        Assert.Equal(0, state.VerticalVelocity);
        Assert.Equal(1, state.Scale);
        var fresh = new DefaultGameCardMotion();
        state.Advance(1d / 60);
        fresh.Advance(1d / 60);
        Assert.Equal((fresh.X, fresh.Y, fresh.Scale), (state.X, state.Y, state.Scale));
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    public void Pointer_Is_Bounded_And_Release_Settles_At_Different_Frame_Rates(int framesPerSecond)
    {
        var state = new DefaultGameCardMotion();
        state.SetInteraction(true, false, true, 100, -100);
        for (var i = 0; i < framesPerSecond * 2; i++) state.Advance(1d / framesPerSecond);
        Assert.InRange(state.X, 1.19, 1.21);
        Assert.InRange(state.Y, -1.21, -1.19);
        Assert.InRange(state.Scale, 0.991, 0.993);
        state.SetInteraction(true, false, false, 100, -100);
        for (var i = 0; i < framesPerSecond * 2; i++) state.Advance(1d / framesPerSecond);
        Assert.Equal(1, state.Scale, 5);
        Assert.Equal(-1.8, state.Y, 5);
    }

    [WpfFact]
    public void Visual_Motion_Leaves_Navigation_And_Hit_Frame_Independent_And_Excludes_Actual_Visual_Bounds()
    {
        foreach (var size in new[] { new Size(810, 370), new Size(900, 500), new Size(1600, 900) })
        {
            var page = new SphereHomePage();
            foreach (var dictionary in new[] { "Common", "Controls", "Dark" })
                page.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Swdm2.App;component/Ui/Themes/{dictionary}.xaml")
                });
            page.Measure(size);
            page.Arrange(new Rect(size));
            page.UpdateLayout();
            var shell = (Border)page.FindName("LeftTabStrip");
            var visual = (Grid)page.FindName("CardVisual");
            var scene = (HomeSphereControl)page.FindName("SphereHostControl");
            var outerTransform = shell.RenderTransform;
            var move = (TranslateTransform)page.FindName("CardFloatTransform");
            move.X = 1.2;
            move.Y = -1.8;
            typeof(SphereHomePage).GetMethod("UpdateDetailExclusion", BindingFlags.NonPublic | BindingFlags.Instance)!
                .Invoke(page, null);
            Assert.Same(outerTransform, shell.RenderTransform);
            Assert.NotSame(shell.RenderTransform, visual.RenderTransform);
            var shellBounds = shell.TransformToVisual(scene).TransformBounds(new Rect(shell.RenderSize));
            var visualBounds = visual.TransformToVisual(scene).TransformBounds(new Rect(visual.RenderSize));
            Assert.True(scene.DetailExclusionBounds.Contains(shellBounds));
            Assert.True(scene.DetailExclusionBounds.Contains(visualBounds));
            var motion = (DefaultGameCardMotion)typeof(SphereHomePage)
                .GetField("_cardMotion", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(page)!;
            motion.SetInteraction(true, false, true, 1, 1);
            motion.Advance(0.05);
            page.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent, page));
            Assert.Equal(0, move.X);
            Assert.Equal(0, move.Y);
            Assert.Equal(0, motion.VerticalVelocity);
            Assert.Equal(1, motion.Scale);
        }
    }
}
