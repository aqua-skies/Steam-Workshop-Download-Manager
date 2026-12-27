using Swdm2.App.Ui.Chrome;
using Xunit;

namespace Swdm2.UiTests.Tests.ZZChrome;

public sealed class MonitorWorkAreaChromeTests
{
    [Theory]
    [InlineData(0, 0, 1920, 1080, 0, 0, 1920, 1040, 0, 0, 1920, 1040)]
    [InlineData(-2560, -180, 0, 1260, -2500, -180, 0, 1260, 60, 0, 2500, 1440)]
    [InlineData(1920, 0, 5760, 2160, 1920, 60, 5760, 2160, 0, 60, 3840, 2100)]
    public void Maximize_Uses_Current_Monitor_Work_Rect_In_Physical_Pixels(
        int left, int top, int right, int bottom, int workLeft, int workTop, int workRight, int workBottom,
        int x, int y, int width, int height)
    {
        var info = new MonitorWorkAreaChrome.MinMaxInfo
        {
            MinTrackSize = new() { X = 810, Y = 470 },
            MaxTrackSize = new() { X = 9000, Y = 9000 },
        };
        MonitorWorkAreaChrome.ApplyWorkArea(ref info,
            new() { Left = left, Top = top, Right = right, Bottom = bottom },
            new() { Left = workLeft, Top = workTop, Right = workRight, Bottom = workBottom });
        Assert.Equal(x, info.MaxPosition.X);
        Assert.Equal(y, info.MaxPosition.Y);
        Assert.Equal(width, info.MaxSize.X);
        Assert.Equal(height, info.MaxSize.Y);
        Assert.Equal(810, info.MinTrackSize.X);
        Assert.Equal(470, info.MinTrackSize.Y);
        Assert.Equal(9000, info.MaxTrackSize.X);
    }

    [Theory]
    [InlineData(1, 810, 470)]
    [InlineData(1.25, 1013, 588)]
    [InlineData(1.5, 1215, 705)]
    [InlineData(2, 1620, 940)]
    public void Minimum_Dip_Size_Is_Converted_Once_At_Current_Window_Dpi(double scale, int width, int height)
    {
        var minimum = MonitorWorkAreaChrome.MinimumTrackSize(810, 470, scale, scale);
        Assert.Equal(width, minimum.X);
        Assert.Equal(height, minimum.Y);
    }
}
