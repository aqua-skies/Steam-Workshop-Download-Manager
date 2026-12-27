using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Swdm2.App.Ui.Controls;
using Xunit;

namespace Swdm2.UiTests.Tests.Animation;

public sealed class SmoothScrollBehaviorTests
{
    [WpfFact]
    public void Retarget_Accumulates_Every_Input_And_Preserves_Current_Position_And_Velocity()
    {
        var motion = new ScrollMotion(); motion.Reset(0,2000);
        motion.Accumulate(120); motion.Advance(0.05);
        var position = motion.Position; var speed = motion.Velocity;
        Assert.True(position>0 && speed>0);
        motion.Accumulate(30); motion.Accumulate(90);
        Assert.Equal(240,motion.Target);
        Assert.Equal(position,motion.Position); Assert.Equal(speed,motion.Velocity);
        motion.Advance(0.016);
        Assert.True(motion.Position>position && motion.Velocity>speed);
        for (var i=0;i<120;i++) motion.Advance(1/60.0);
        Assert.Equal(240,motion.Position); Assert.Equal(0,motion.Velocity);
    }
    [WpfFact]
    public void Reversal_Brakes_Without_Resetting_Speed_And_Bounds_Never_Overflow()
    {
        var motion = new ScrollMotion(); motion.Reset(300,600);
        motion.Retarget(550); motion.Advance(0.05);
        var velocity = motion.Velocity;
        motion.Retarget(100);
        Assert.Equal(velocity,motion.Velocity);
        motion.Advance(0.03);
        Assert.True(motion.Velocity<velocity);
        for (var i=0;i<120;i++) { motion.Advance(1/60.0); Assert.InRange(motion.Position,0,600); }
        Assert.Equal(100,motion.Position);
        motion.Accumulate(-10000); Assert.Equal(0,motion.Target);
        motion.Advance(1); Assert.InRange(motion.Position,0,600);
        motion.Accumulate(10000); Assert.Equal(600,motion.Target);
        motion.SetBounds(50); Assert.InRange(motion.Position,0,50); Assert.Equal(50,motion.Target);
    }
    [WpfFact]
    public void Analytic_Motion_Is_Frame_Rate_Independent_And_Wheel_Preserves_Magnitude()
    {
        var one = new ScrollMotion(); var many = new ScrollMotion();
        one.Reset(0,2000); many.Reset(0,2000); one.Retarget(500); many.Retarget(500);
        one.Advance(0.1); for(var i=0;i<6;i++) many.Advance(1/60.0);
        Assert.Equal(one.Position,many.Position,8); Assert.Equal(one.Velocity,many.Velocity,8);
        Assert.Equal(SmoothScrollBehavior.WheelDistance(-120,3,400,16),4*SmoothScrollBehavior.WheelDistance(-30,3,400,16));
        Assert.Equal(-48,SmoothScrollBehavior.WheelDistance(120,3,400,16));
        Assert.Equal(400,SmoothScrollBehavior.WheelDistance(-120,-1,400,16));
        Assert.Equal(0,SmoothScrollBehavior.WheelDistance(-120,0,400,16));
    }
    [WpfFact]
    public void Actual_Nested_Viewers_Choose_Inner_Until_Boundary_Then_Parent_And_Empty_TextBox_Does_Not_Swallow()
    {
        var leaf = new Border { Height=500 };
        var inner = new ScrollViewer { Height=100,Content=leaf,VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
        var stack = new StackPanel(); stack.Children.Add(inner); stack.Children.Add(new Border { Height=500 });
        var outer = new ScrollViewer { Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
        Layout(outer);
        Assert.True(inner.ScrollableHeight>0 && outer.ScrollableHeight>0);
        Assert.Same(inner,SmoothScrollBehavior.SelectWheelOwner(leaf,-120));
        inner.ScrollToBottom(); Flush(outer);
        Assert.Equal(inner.ScrollableHeight,inner.VerticalOffset);
        Assert.Same(outer,SmoothScrollBehavior.SelectWheelOwner(leaf,-120));
        Assert.Same(inner,SmoothScrollBehavior.SelectWheelOwner(leaf,120));
        outer.ScrollToBottom(); Flush(outer);
        Assert.Null(SmoothScrollBehavior.SelectWheelOwner(leaf,-120));
        var text = new TextBox { Text="One editable line",Height=30,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden };
        stack.Children.Insert(0,text); Layout(outer);
        outer.ScrollToTop(); Flush(outer);
        Assert.Same(outer,SmoothScrollBehavior.SelectWheelOwner(text,-120));
    }
    [WpfFact]
    public void Attached_Wheel_Uses_One_Owner_And_Preserves_Rapid_Deltas_In_Reduced_Mode()
    {
        var old = MotionPreferences.UserReducedMotion;
        try
        {
            MotionPreferences.UserReducedMotion=true;
            var leaf = new Border { Height=1000 };
            var inner = new ScrollViewer { Height=100,Content=leaf };
            var stack = new StackPanel(); stack.Children.Add(inner); stack.Children.Add(new Border { Height=500 });
            var outer = new ScrollViewer { Content=stack };
            Layout(outer);
            SmoothScrollBehavior.SetEnable(outer,true); SmoothScrollBehavior.SetEnable(inner,true);
            var events = Enumerable.Range(0,4).Select(_ => new MouseWheelEventArgs(Mouse.PrimaryDevice,Environment.TickCount,-30)
                { RoutedEvent=Mouse.PreviewMouseWheelEvent }).ToArray();
            foreach(var input in events) leaf.RaiseEvent(input);
            Flush(outer);
            Assert.All(events,input=>Assert.Equal(SystemParameters.WheelScrollLines != 0,input.Handled));
            var expected = SmoothScrollBehavior.WheelDistance(-120,SystemParameters.WheelScrollLines,inner.ViewportHeight,
                Math.Max(12,(double)inner.GetValue(System.Windows.Documents.TextElement.FontSizeProperty)*1.2));
            Assert.Equal(expected,inner.VerticalOffset,3);
            Assert.Equal(0,outer.VerticalOffset);
            Assert.False(SmoothScrollClock.IsSubscribed);
            SmoothScrollBehavior.SetEnable(inner,false); SmoothScrollBehavior.SetEnable(outer,false);
        }
        finally { MotionPreferences.UserReducedMotion=old; }
    }
    [WpfFact]
    public void Pixel_Virtualization_Provider_Is_Preserved_And_Not_Mistaken_For_Item_Units()
    {
        var panel = new FrameworkElementFactory(typeof(VirtualizingStackPanel));
        panel.SetValue(VirtualizingPanel.ScrollUnitProperty,ScrollUnit.Pixel);
        var list = new ListBox
        {
            ItemsSource=Enumerable.Range(0,100).Select(i=>$"Item {i}"),
            ItemsPanel=new ItemsPanelTemplate(panel)
        };
        ScrollViewer.SetCanContentScroll(list,true);
        // The native ItemsControl template and virtualization provider need a presentation source.
        var window = new Window { Content=list, Width=300, Height=220, ShowInTaskbar=false };
        try
        {
        window.Show(); list.ApplyTemplate(); Layout(list);
        var viewer = SmoothScrollAttach.FindInternalScrollViewer(list);
        Assert.NotNull(viewer);
        Assert.True(viewer!.CanContentScroll);
        Assert.False(SmoothScrollBehavior.LogicalUnits(viewer));
        SmoothScrollAttach.SetIsEnabled(list,true);
        Assert.True(SmoothScrollBehavior.GetEnable(viewer));
        Assert.True(viewer.CanContentScroll);
        SmoothScrollAttach.SetIsEnabled(list,false);
        }
        finally { window.Close(); }
    }
    [WpfFact]
    public void Shared_Clock_Subscribes_Only_While_Moving_And_Unload_Disable_Cancel_Real_State()
    {
        Func<double,bool> first = _=>true; Func<double,bool> completed = _=>false;
        Func<double,bool>? tick = null;
        try
        {
            SmoothScrollClock.Add(first); SmoothScrollClock.Add(first); SmoothScrollClock.Add(completed);
            Assert.Equal(2,SmoothScrollClock.ActiveCount); Assert.True(SmoothScrollClock.IsSubscribed);
            SmoothScrollClock.Pulse(1);
            Assert.Equal(1,SmoothScrollClock.ActiveCount);
            SmoothScrollClock.Remove(first); Assert.False(SmoothScrollClock.IsSubscribed);
            var viewer = new SmoothScrollViewer();
            var stateProperty = (DependencyProperty)typeof(SmoothScrollBehavior).GetField("StateProperty",BindingFlags.NonPublic|BindingFlags.Static)!.GetValue(null)!;
            var state = viewer.GetValue(stateProperty);
            tick = (Func<double,bool>)state.GetType().GetMethod("Tick",BindingFlags.Instance|BindingFlags.NonPublic)!.CreateDelegate(typeof(Func<double,bool>),state);
            SmoothScrollClock.Add(tick);
            viewer.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            Assert.Equal(0,SmoothScrollClock.ActiveCount); Assert.False(SmoothScrollClock.IsSubscribed);
            SmoothScrollClock.Add(tick); SmoothScrollBehavior.SetEnable(viewer,false);
            Assert.Equal(0,SmoothScrollClock.ActiveCount); Assert.False(SmoothScrollClock.IsSubscribed);
        }
        finally
        {
            SmoothScrollClock.Remove(first); SmoothScrollClock.Remove(completed);
            if(tick is not null) SmoothScrollClock.Remove(tick);
        }
    }
    private static void Layout(FrameworkElement element)
    {
        element.Measure(new Size(300,200)); element.Arrange(new Rect(0,0,300,200)); Flush(element);
    }
    private static void Flush(FrameworkElement element)
    {
        element.UpdateLayout(); Dispatcher.CurrentDispatcher.Invoke(()=>{},DispatcherPriority.Background); element.UpdateLayout();
    }
}
