using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Xml.Linq;
using Swdm2.App.Ui.Controls;

namespace Swdm2.UiTests.Tests.Themes;

public sealed class GlassInteractionTests
{
    private static StackPanel Host(params Button[] buttons)
    {
        var root = new StackPanel();
        foreach (var name in new[] { "Common.xaml", "Controls.xaml", "Dark.xaml" })
            root.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/Swdm2.App;component/Ui/Themes/{name}", UriKind.Absolute)
            });
        foreach (var button in buttons)
        {
            root.Children.Add(button);
            button.SetResourceReference(FrameworkElement.StyleProperty, "swdm-ButtonStyle");
        }
        root.Measure(new Size(320, 180));
        root.Arrange(new Rect(0, 0, 320, 180));
        root.UpdateLayout();
        foreach (var button in buttons)
            button.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent, button));
        return root;
    }

    private static void Unload(params Button[] buttons)
    {
        foreach (var button in buttons)
            button.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent, button));
    }

    [WpfFact]
    public void Inner_Chrome_Keeps_Hit_Frame_And_Command_Stable_And_Shadow_Off_The_Text_Tree()
    {
        var command = new CountingCommand();
        var externalTransform = new RotateTransform(3);
        var button = new ClickProbe { Content = "执行", RenderTransform = externalTransform,
            DataContext = new { ExecuteCommand = command } };
        var other = new Button { Content = "其它" };
        button.SetBinding(Button.CommandProperty, new Binding("ExecuteCommand"));
        AutomationProperties.SetAutomationId(button, "GlassTest_Execute");
        var host = Host(button, other);
        try
        {
            var frame = Assert.IsType<Grid>(button.Template.FindName("HitFrame", button));
            var chrome = Assert.IsType<Border>(button.Template.FindName("Chrome", button));
            var shadow = Assert.IsType<Border>(button.Template.FindName("ShadowLayer", button));
            var otherShadow = Assert.IsType<Border>(other.Template.FindName("ShadowLayer", other));
            var label = Assert.IsType<ContentPresenter>(button.Template.FindName("Label", button));
            Assert.Same(externalTransform, button.RenderTransform);
            Assert.IsType<TransformGroup>(chrome.RenderTransform);
            Assert.Equal(button.ActualWidth, frame.ActualWidth);
            Assert.Equal(button.ActualHeight, frame.ActualHeight);
            Assert.NotNull(frame.Background);
            Assert.False(shadow.IsHitTestVisible);
            for (DependencyObject? ancestor = label; ancestor is not null && ancestor != button;
                ancestor = VisualTreeHelper.GetParent(ancestor))
                if (ancestor is UIElement element) Assert.Null(element.Effect);

            var effect = Assert.IsType<DropShadowEffect>(shadow.Effect);
            var otherEffect = Assert.IsType<DropShadowEffect>(otherShadow.Effect);
            Assert.NotSame(effect, otherEffect);
            Assert.False(effect.IsFrozen);
            Assert.False(otherEffect.IsFrozen);
            effect.BeginAnimation(DropShadowEffect.ShadowDepthProperty, null);
            var originalOtherDepth = otherEffect.ShadowDepth;
            effect.ShadowDepth = originalOtherDepth + 3;
            Assert.Equal(originalOtherDepth, otherEffect.ShadowDepth);

            Assert.True(button.Focusable && button.IsTabStop);
            Assert.NotNull(button.FocusVisualStyle);
            Assert.Equal("GlassTest_Execute", AutomationProperties.GetAutomationId(button));
            Assert.Equal("ExecuteCommand", BindingOperations.GetBinding(button, Button.CommandProperty)!.Path.Path);
            Assert.Equal(0, command.Executions);
            button.ClickOnce();
            Assert.Equal(1, command.Executions);
            host.UpdateLayout();
            Assert.Equal(button.ActualWidth, frame.ActualWidth);
        }
        finally { Unload(button, other); }
    }

    [WpfFact]
    public void Current_Navigation_Button_Uses_One_Border_Band_For_Hover_And_Selection()
    {
        var button = new Button { Content = "下载", Tag = "Current" };
        var host = Host(button);
        try
        {
            button.SetResourceReference(FrameworkElement.StyleProperty, "swdm-NavigationButtonStyle");
            host.UpdateLayout();
            var chrome = Assert.IsType<Border>(button.Template.FindName("Chrome", button));
            var edge = Assert.IsType<Border>(button.Template.FindName("HoverEdge", button));
            Assert.Equal(new Thickness(1), chrome.BorderThickness);
            Assert.Equal(chrome.BorderThickness, edge.BorderThickness);
            Assert.Equal(new Point(0, 0), edge.TranslatePoint(new Point(), chrome));
            Assert.Equal(chrome.RenderSize, edge.RenderSize);
            Assert.False(edge.IsHitTestVisible);
        }
        finally { Unload(button); }
    }

    [WpfFact]
    public void Space_And_Enter_Replace_Feedback_Without_Handling_Input_Or_Executing_Commands()
    {
        var savedMotion = MotionPreferences.UserReducedMotion;
        var command = new CountingCommand();
        var button = new Button { Content = "反馈", Command = command };
        var host = Host(button);
        try
        {
            MotionPreferences.UserReducedMotion = false;
            var chrome = Assert.IsType<Border>(button.Template.FindName("Chrome", button));
            var transforms = Assert.IsType<TransformGroup>(chrome.RenderTransform);
            var scale = Assert.IsType<ScaleTransform>(transforms.Children[0]);
            var shift = Assert.IsType<TranslateTransform>(transforms.Children[1]);
            var frame = Assert.IsType<Grid>(button.Template.FindName("HitFrame", button));
            var before = new Size(frame.ActualWidth, frame.ActualHeight);
            foreach (var key in new[] { Key.Space, Key.Enter, Key.Space, Key.Enter })
            {
                Assert.False(RaiseKey(button, key, Keyboard.PreviewKeyDownEvent).Handled);
                Assert.Equal(MotionPreferences.ReduceMotion ? 1d : (double)host.FindResource("swdm-ButtonPressScale"),
                    (double)scale.GetAnimationBaseValue(ScaleTransform.ScaleXProperty));
                Assert.False(RaiseKey(button, key, Keyboard.PreviewKeyUpEvent).Handled);
                Assert.Equal(1d, (double)scale.GetAnimationBaseValue(ScaleTransform.ScaleXProperty));
            }
            Assert.Equal(0, command.Executions);
            Assert.Equal(before, new Size(frame.ActualWidth, frame.ActualHeight));

            button.IsEnabled = false;
            Assert.Equal(1d, scale.ScaleX);
            Assert.Equal(1d, scale.ScaleY);
            Assert.Equal(0d, shift.Y);
            Assert.False(scale.HasAnimatedProperties);
            Assert.False(shift.HasAnimatedProperties);
            RaiseKey(button, Key.Enter, Keyboard.PreviewKeyDownEvent);
            Assert.False(scale.HasAnimatedProperties);
            button.IsEnabled = true;

            MotionPreferences.UserReducedMotion = true;
            RaiseKey(button, Key.Space, Keyboard.PreviewKeyDownEvent);
            RaiseKey(button, Key.Space, Keyboard.PreviewKeyUpEvent);
            Assert.Equal(1d, scale.ScaleX);
            Assert.Equal(0d, shift.Y);
            Assert.False(scale.HasAnimatedProperties);
            Assert.False(shift.HasAnimatedProperties);
            Assert.Equal(0, command.Executions);

            Unload(button);
            MotionPreferences.UserReducedMotion = false;
            Assert.False(scale.HasAnimatedProperties);
            Assert.False(shift.HasAnimatedProperties);
        }
        finally
        {
            Unload(button);
            MotionPreferences.UserReducedMotion = savedMotion;
        }
    }

    [WpfFact]
    public void Interrupted_Button_Spring_Carries_Momentum_And_Disable_Discards_Clocks()
    {
        var saved = MotionPreferences.UserReducedMotion;
        var command = new CountingCommand();
        var button = new Button { Content = "连续反馈", Command = command };
        Host(button);
        try
        {
            MotionPreferences.UserReducedMotion = false;
            var chrome = Assert.IsType<Border>(button.Template.FindName("Chrome", button));
            var group = Assert.IsType<TransformGroup>(chrome.RenderTransform);
            var scale = Assert.IsType<ScaleTransform>(group.Children[0]);
            RaiseKey(button, Key.Space, Keyboard.PreviewKeyDownEvent);
            if (MotionPreferences.ReduceMotion)
            {
                Assert.False(scale.HasAnimatedProperties);
                return;
            }
            // Advance the actual finite WPF clock, without wall-clock sleeps or a render loop.
            var state = typeof(GlassInteraction).GetField("StateProperty", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null);
            var instance = button.GetValue((DependencyProperty)state!);
            var motions = (Dictionary<(IAnimatable, DependencyProperty), (SpringDoubleAnimation Motion, AnimationClock Clock)>)instance.GetType()
                .GetField("_motions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(instance)!;
            var down = motions[(scale, ScaleTransform.ScaleXProperty)];
            down.Clock.Controller!.SeekAlignedToLastTick(TimeSpan.FromMilliseconds(25), TimeSeekOrigin.BeginTime);
            var expected = down.Motion.Sample(down.Clock.CurrentTime!.Value.TotalSeconds);
            Assert.True(Math.Abs(expected.Velocity) > 0.01);
            RaiseKey(button, Key.Space, Keyboard.PreviewKeyUpEvent);
            var release = motions[(scale, ScaleTransform.ScaleXProperty)];
            Assert.Equal(expected.Position, release.Motion.Start, 10);
            Assert.Equal(expected.Velocity, release.Motion.Velocity, 10);
            RaiseKey(button, Key.Enter, Keyboard.PreviewKeyDownEvent);
            RaiseKey(button, Key.Enter, Keyboard.PreviewKeyUpEvent);
            Assert.Equal(0, command.Executions);
            button.IsEnabled = false;
            Assert.Empty(motions);
            Assert.False(scale.HasAnimatedProperties);
            Assert.Equal(1d, scale.ScaleX);
        }
        finally { Unload(button); MotionPreferences.UserReducedMotion = saved; }
    }

    [WpfFact]
    public void Reduced_Motion_Keeps_Immediate_Themed_Hover_Press_And_Reset_Without_Clocks()
    {
        var saved = MotionPreferences.UserReducedMotion;
        MotionPreferences.UserReducedMotion = true;
        var button = new Button { Content = "静态反馈" };
        var host = Host(button);
        try
        {
            var chrome = Assert.IsType<Border>(button.Template.FindName("Chrome", button));
            var edge = Assert.IsType<Border>(button.Template.FindName("HoverEdge", button));
            var fill = Assert.IsType<Border>(button.Template.FindName("ReducedFeedbackFill", button));
            var transform = Assert.IsType<TransformGroup>(chrome.RenderTransform);
            var scale = Assert.IsType<ScaleTransform>(transform.Children[0]);
            var shift = Assert.IsType<TranslateTransform>(transform.Children[1]);
            void AssertStationary()
            {
                Assert.Equal(1d, scale.ScaleX);
                Assert.Equal(1d, scale.ScaleY);
                Assert.Equal(0d, shift.Y);
                Assert.False(scale.HasAnimatedProperties);
                Assert.False(shift.HasAnimatedProperties);
                Assert.False(edge.HasAnimatedProperties);
                Assert.False(fill.HasAnimatedProperties);
                Assert.False(fill.IsHitTestVisible);
            }
            button.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount)
                { RoutedEvent = Mouse.MouseEnterEvent });
            Assert.Equal(1d, edge.Opacity);
            Assert.Equal(1d, fill.Opacity);
            Assert.Same(host.FindResource("swdm-SurfaceCardHoverBrush"), fill.Background);
            AssertStationary();
            RaiseKey(button, Key.Space, Keyboard.PreviewKeyDownEvent);
            Assert.Same(host.FindResource("swdm-SurfaceSelectedBrush"), fill.Background);
            AssertStationary();
            RaiseKey(button, Key.Space, Keyboard.PreviewKeyUpEvent);
            Assert.Same(host.FindResource("swdm-SurfaceCardHoverBrush"), fill.Background);
            Assert.Equal(1d, edge.Opacity); // Release while hovered returns to static hover.
            var changedThemeBrush = new SolidColorBrush(Colors.DarkCyan);
            host.Resources["swdm-SurfaceCardHoverBrush"] = changedThemeBrush;
            Assert.Same(changedThemeBrush, fill.Background);
            button.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount)
                { RoutedEvent = Mouse.MouseLeaveEvent });
            Assert.Equal(0d, edge.Opacity);
            Assert.Equal(0d, fill.Opacity);
            RaiseKey(button, Key.Enter, Keyboard.PreviewKeyDownEvent);
            Assert.Equal(1d, fill.Opacity);
            button.IsEnabled = false;
            Assert.Equal(0d, edge.Opacity);
            Assert.Equal(0d, fill.Opacity);
            Assert.Equal(Visibility.Collapsed, fill.Visibility);
            Assert.Equal(Visibility.Collapsed, edge.Visibility);
            RaiseKey(button, Key.Enter, Keyboard.PreviewKeyUpEvent);
            AssertStationary();
            button.IsEnabled = true;
            Assert.Equal(0d, fill.Opacity);
            RaiseKey(button, Key.Space, Keyboard.PreviewKeyDownEvent);
            Assert.Equal(1d, fill.Opacity);
            Unload(button);
            Assert.Equal(0d, fill.Opacity);
            Assert.Equal(0d, edge.Opacity);
            AssertStationary();
        }
        finally
        {
            Unload(button);
            MotionPreferences.UserReducedMotion = saved;
        }
    }

    [WpfFact]
    public void Shell_Defaults_To_Dark_With_Two_Static_Glows_And_No_Outer_Title_Button_Animation()
    {
        var app = XDocument.Load(Path.Combine(TestProjectPaths.AppSource, "App.xaml"));
        var palettes = app.Descendants().Where(element => element.Name.LocalName == "ResourceDictionary")
            .Select(element => (string?)element.Attribute("Source"))
            .Where(source => source?.EndsWith("/Dark.xaml") == true || source?.EndsWith("/Light.xaml") == true).ToList();
        Assert.Single(palettes);
        Assert.EndsWith("/Dark.xaml", palettes[0]);
        var shell = XDocument.Load(Path.Combine(TestProjectPaths.AppSource, "MainWindow.xaml"));
        Assert.Equal(2, shell.Descendants().Count(element => element.Name.LocalName == "Ellipse"));
        Assert.DoesNotContain(shell.Descendants().Attributes(), attribute => attribute.Name.LocalName.Contains("TitleButtonHover"));
        Assert.DoesNotContain(shell.Descendants(), element => element.Name.LocalName == "Button.RenderTransform");
        Assert.Equal("810", (string?)shell.Root!.Attribute("MinWidth"));
        Assert.Equal("470", (string?)shell.Root.Attribute("MinHeight"));
    }

    private static KeyEventArgs RaiseKey(Button button, Key key, RoutedEvent routedEvent)
    {
        var args = new KeyEventArgs(Keyboard.PrimaryDevice, new InputSource(), Environment.TickCount, key)
            { RoutedEvent = routedEvent, Source = button };
        button.RaiseEvent(args);
        return args;
    }

    // A source for routed-event logic tests; physical keyboard/command dispatch remains a desktop acceptance check.
    private sealed class InputSource : PresentationSource
    {
        public override Visual RootVisual { get; set; } = null!;
        public override bool IsDisposed => false;
        protected override CompositionTarget GetCompositionTargetCore() => null!;
    }

    private sealed class ClickProbe : Button { public void ClickOnce() => OnClick(); }

    private sealed class CountingCommand : ICommand
    {
        public int Executions { get; private set; }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => Executions++;
        public event EventHandler? CanExecuteChanged { add { } remove { } }
    }
}
