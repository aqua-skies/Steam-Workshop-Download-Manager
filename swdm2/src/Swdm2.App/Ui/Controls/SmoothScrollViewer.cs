using System.Windows;
using System.Windows.Controls;

namespace Swdm2.App.Ui.Controls;

/// <summary>Compatibility viewer using the same attached behavior as ordinary ScrollViewer instances.</summary>
public class SmoothScrollViewer : ScrollViewer
{
    public SmoothScrollViewer() => SmoothScrollBehavior.SetEnable(this,true);
    public void ScrollToVerticalOffsetSmooth(double offset) => SmoothScrollBehavior.ScrollTo(this,offset);
}

/// <summary>ScrollViewer 动画偏移附加属性（Storyboard 不能直接动画 ScrollViewer.VerticalOffset——DP 注册到行为附加属性）。</summary>
public static class ScrollViewerBehavior
{
    public static readonly DependencyProperty VerticalOffsetProperty =
        DependencyProperty.RegisterAttached("VerticalOffset", typeof(double), typeof(ScrollViewerBehavior),
            new PropertyMetadata(0d, OnVerticalOffsetChanged));

    public static double GetVerticalOffset(DependencyObject obj)
        => (double)obj.GetValue(VerticalOffsetProperty);

    public static void SetVerticalOffset(DependencyObject obj, double value)
        => obj.SetValue(VerticalOffsetProperty, value);

    private static void OnVerticalOffsetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ScrollViewer viewer)
            viewer.ScrollToVerticalOffset((double)e.NewValue);
    }
}
