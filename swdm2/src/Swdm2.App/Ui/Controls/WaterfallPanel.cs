using System.Windows;
using System.Windows.Controls;

namespace Swdm2.App.Ui.Controls;

/// <summary>Responsive shortest-column layout for the bounded news feed.</summary>
public sealed class WaterfallPanel : Panel
{
    public double MinimumColumnWidth { get; set; } = 280;
    public double Gap { get; set; } = 12;
    private int Columns(double width) => double.IsInfinity(width) ? 1
        : Math.Max(1, (int)((width + Gap) / (MinimumColumnWidth + Gap)));
    protected override Size MeasureOverride(Size availableSize)
    {
        var columns = Columns(availableSize.Width);
        var width = double.IsInfinity(availableSize.Width) ? MinimumColumnWidth : availableSize.Width;
        var cellWidth = Math.Max(0, (width - Gap * (columns - 1)) / columns);
        var heights = new double[columns];
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(cellWidth, double.PositiveInfinity));
            var column = Array.IndexOf(heights, heights.Min());
            heights[column] += child.DesiredSize.Height + Gap;
        }
        return new Size(width, Math.Max(0, heights.Max() - Gap));
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        var columns = Columns(finalSize.Width);
        var width = Math.Max(0, (finalSize.Width - Gap * (columns - 1)) / columns);
        var heights = new double[columns];
        foreach (UIElement child in InternalChildren)
        {
            var column = Array.IndexOf(heights, heights.Min());
            child.Arrange(new Rect(column * (width + Gap), heights[column], width, child.DesiredSize.Height));
            heights[column] += child.DesiredSize.Height + Gap;
        }
        return finalSize;
    }
}
