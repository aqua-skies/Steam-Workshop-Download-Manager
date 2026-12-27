using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;

namespace Swdm2.App.Ui.Controls;

/// <summary>Compatibility attachment to a ListBox's existing virtualized internal scroller; never adds an outer viewer.</summary>
public static class SmoothScrollAttach
{
    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached("IsEnabled", typeof(bool), typeof(SmoothScrollAttach),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d,DependencyPropertyChangedEventArgs e)
    {
        if (d is not ListBox listBox) return;
        listBox.Loaded -= HookInternalScroller;
        if ((bool)e.NewValue)
        {
            listBox.Loaded += HookInternalScroller;
            HookInternalScroller(listBox,new RoutedEventArgs());
        }
        else if (FindInternalScrollViewer(listBox) is { } scroller)
        {
            SmoothScrollBehavior.Cancel(scroller);
            scroller.ClearValue(SmoothScrollBehavior.EnableProperty);
        }
    }
    private static void HookInternalScroller(object? sender,RoutedEventArgs e)
    {
        if (sender is ListBox listBox && FindInternalScrollViewer(listBox) is { } scroller)
            SmoothScrollBehavior.SetEnable(scroller,true);
    }
    public static void SmoothTo(ScrollViewer scroller,double targetVerticalOffset) =>
        SmoothScrollBehavior.ScrollTo(scroller,targetVerticalOffset);

    /// <summary>定位 ListBox 内部 ScrollViewer（VSP 的滚动提供者=A2 不变量④)。</summary>
    public static ScrollViewer? FindInternalScrollViewer(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is ScrollViewer sv) return sv;
            var nested = FindInternalScrollViewer(child);
            if (nested is not null) return nested;
        }
        return null;
    }
}
