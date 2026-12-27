using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Swdm2.App.Ui.Controls;

namespace Swdm2.UiTests.Tests.Downloads;

public sealed class TaskArrivalHighlightTests
{
    [WpfFact]
    public void Row_Identity_Plays_Only_Once_Across_New_Containers_And_Unload_Clears_Clocks()
    {
        var previous = MotionPreferences.UserReducedMotion;
        MotionPreferences.UserReducedMotion = false;
        var row = new object();
        var first = new TaskArrivalHighlight { DataContext = row };
        var returning = new TaskArrivalHighlight { DataContext = row };
        try
        {
            first.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            Assert.Equal(1, first.AnimationStarts); Assert.True(first.HasAnimatedProperties);
            first.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            Assert.False(first.HasAnimatedProperties); Assert.Equal(0, first.Opacity);
            first.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            Assert.Equal(1, first.AnimationStarts); Assert.False(first.HasAnimatedProperties);
            returning.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            Assert.Equal(0, returning.AnimationStarts); Assert.False(returning.HasAnimatedProperties);
        }
        finally
        {
            first.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            returning.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            MotionPreferences.UserReducedMotion = previous;
        }
    }

    [WpfFact]
    public void Reduced_Motion_Consumes_Arrival_And_Stops_An_Active_Decoration_Immediately()
    {
        var previous = MotionPreferences.UserReducedMotion;
        MotionPreferences.UserReducedMotion = true;
        var reduced = new TaskArrivalHighlight { DataContext = new object() };
        var active = new TaskArrivalHighlight { DataContext = new object() };
        try
        {
            reduced.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            Assert.Equal(0, reduced.AnimationStarts); Assert.False(reduced.HasAnimatedProperties);
            MotionPreferences.UserReducedMotion = false;
            reduced.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            Assert.Equal(0, reduced.AnimationStarts);
            active.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            Assert.Equal(1, active.AnimationStarts); Assert.True(active.HasAnimatedProperties);
            MotionPreferences.UserReducedMotion = true;
            Assert.False(active.HasAnimatedProperties); Assert.Equal(0, active.Opacity);
            MotionPreferences.UserReducedMotion = false;
            active.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            Assert.Equal(1, active.AnimationStarts); Assert.False(active.HasAnimatedProperties);
        }
        finally
        {
            reduced.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            active.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            MotionPreferences.UserReducedMotion = previous;
        }
    }

    [WpfFact]
    public async Task Arrival_Decoration_Leaves_Text_Cancel_And_Row_Geometry_Stable_And_Settles()
    {
        var previous = MotionPreferences.UserReducedMotion;
        MotionPreferences.UserReducedMotion = false;
        var grid = new Grid { DataContext = new object() };
        var text = new TextBlock { Text = "New task / Preparing", VerticalAlignment = VerticalAlignment.Center };
        var cancel = new Button { Content = "Cancel", HorizontalAlignment = HorizontalAlignment.Right, Width = 80 };
        var highlight = new TaskArrivalHighlight { BorderBrush = Brushes.Cyan, BorderThickness = new Thickness(1), Margin = new Thickness(-5) };
        grid.Children.Add(highlight); grid.Children.Add(text); grid.Children.Add(cancel);
        var window = new Window { Content = grid, Width = 420, Height = 140, ShowInTaskbar = false };
        try
        {
            window.Show(); window.UpdateLayout();
            var textRect = text.TransformToAncestor(window).TransformBounds(new Rect(text.RenderSize));
            var cancelRect = cancel.TransformToAncestor(window).TransformBounds(new Rect(cancel.RenderSize));
            var rowSize = grid.RenderSize;
            Assert.Equal(1, highlight.AnimationStarts);
            Assert.True(highlight.HasAnimatedProperties); Assert.False(highlight.IsHitTestVisible);
            void CheckContent()
            {
                Assert.Equal(1, grid.Opacity); Assert.Equal(1, text.Opacity); Assert.Equal(1, cancel.Opacity);
                Assert.Same(Transform.Identity, grid.RenderTransform);
                Assert.Same(Transform.Identity, text.RenderTransform);
                Assert.Same(Transform.Identity, cancel.RenderTransform);
                Assert.False(text.HasAnimatedProperties); Assert.False(cancel.HasAnimatedProperties);
                Assert.Equal(textRect, text.TransformToAncestor(window).TransformBounds(new Rect(text.RenderSize)));
                Assert.Equal(cancelRect, cancel.TransformToAncestor(window).TransformBounds(new Rect(cancel.RenderSize)));
                Assert.Equal(rowSize, grid.RenderSize);
            }
            CheckContent();
            await Task.Delay(80); CheckContent();
            await Task.Delay(180); CheckContent();
            Assert.False(highlight.HasAnimatedProperties); Assert.Equal(0, highlight.Opacity);
            highlight.DataContext = new object(); // A recycled container may present a genuinely new row.
            Assert.Equal(2, highlight.AnimationStarts);
            Assert.Equal(1, text.Opacity); Assert.Equal(1, cancel.Opacity);
        }
        finally { window.Close(); MotionPreferences.UserReducedMotion = previous; }
    }
}
