using System.Windows;
using Swdm2.App.Ui.Controls;
using Swdm2.Downloads.Queue;
using Xunit;

namespace Swdm2.UiTests.Tests.Downloads;

public sealed class SmoothDownloadProgressTests
{
    [WpfFact]
    public async Task Real_Target_Changes_Immediately_While_The_Painted_Fill_Catches_Up_Without_Overshoot()
    {
        var previous = MotionPreferences.UserReducedMotion;
        var progress = new SmoothDownloadProgress { Fraction = 0.3, Phase = DownloadState.Downloading };
        var window = new Window { Width = 360, Height = 100, Content = progress, ShowInTaskbar = false };
        try
        {
            MotionPreferences.UserReducedMotion = false;
            window.Show();
            await Task.Delay(80);
            progress.Fraction = 0.4;
            Assert.Equal(0.4, progress.Value);
            await Task.Delay(50);
            Assert.InRange(progress.DisplayedProgress, 0.3, 0.4);
            if (!MotionPreferences.ReduceMotion) Assert.True(progress.DisplayedProgress < 0.4);
            // An interrupted target continues from the currently visible position.
            var intermediate = progress.DisplayedProgress;
            progress.Fraction = 0.7;
            Assert.InRange(progress.DisplayedProgress, intermediate, 0.7);
            await Task.Delay(800);
            Assert.Equal(0.7, progress.DisplayedProgress, 5);
            Assert.Equal(DownloadState.Downloading, progress.Phase);
        }
        finally { window.Close(); MotionPreferences.UserReducedMotion = previous; }
    }

    [WpfFact]
    public async Task Pause_Freezes_The_Painted_Fill_And_Resume_Uses_The_Latest_Real_Target()
    {
        var progress = new SmoothDownloadProgress { Fraction = 0.3, Phase = DownloadState.Downloading };
        var window = new Window { Width = 360, Height = 100, Content = progress, ShowInTaskbar = false };
        try
        {
            window.Show();
            progress.Fraction = 0.9;
            await Task.Delay(40);
            progress.Phase = DownloadState.Paused;
            var stopped = progress.DisplayedProgress;
            await Task.Delay(180);
            Assert.Equal(stopped, progress.DisplayedProgress, 5);
            Assert.Equal(0.9, progress.Value);
            progress.Phase = DownloadState.Downloading;
            await Task.Delay(800);
            Assert.Equal(0.9, progress.DisplayedProgress, 5);
        }
        finally { window.Close(); }
    }

    [WpfFact]
    public void Unknown_Total_Does_Not_Invent_A_Percentage_And_Only_Confirmed_Completion_Fills_The_Track()
    {
        var progress = new SmoothDownloadProgress { Phase = DownloadState.Downloading };
        Assert.True(progress.IsIndeterminate);
        Assert.Equal(0, progress.Value);
        progress.Phase = DownloadState.Paused;
        Assert.False(progress.IsIndeterminate);
        Assert.Equal(0, progress.DisplayedProgress);
        progress.Phase = DownloadState.Failed;
        Assert.Equal(0, progress.Value);
        progress.Phase = DownloadState.Completed;
        Assert.False(progress.IsIndeterminate);
        Assert.Equal(1, progress.Value);
        Assert.Equal(1, progress.DisplayedProgress);
    }
}
