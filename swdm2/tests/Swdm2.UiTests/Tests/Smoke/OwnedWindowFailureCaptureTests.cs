using Xunit;

namespace Swdm2.UiTests.Tests.Smoke;

public sealed class OwnedWindowFailureCaptureTests
{
    [Fact]
    public void Ownership_Requires_Exact_Absolute_Executable_Path()
    {
        Assert.True(OwnedWindowFailureCapture.MatchesExecutable(@"C:\isolated\Swdm2.App.exe", @"c:\ISOLATED\Swdm2.App.exe"));
        Assert.False(OwnedWindowFailureCapture.MatchesExecutable(@"C:\isolated\Swdm2.App.exe", @"C:\other\Swdm2.App.exe"));
        Assert.False(OwnedWindowFailureCapture.MatchesExecutable("Swdm2.App.exe", @"C:\isolated\Swdm2.App.exe"));
        Assert.False(OwnedWindowFailureCapture.MatchesExecutable(null, null));
    }

    [Fact]
    public void Bounds_Reject_Empty_Inverted_And_Overflowing_Rectangles()
    {
        Assert.True(OwnedWindowFailureCapture.ValidBounds(-1920, -100, -100, 980));
        Assert.False(OwnedWindowFailureCapture.ValidBounds(0, 0, 0, 100));
        Assert.False(OwnedWindowFailureCapture.ValidBounds(100, 0, 10, 100));
        Assert.False(OwnedWindowFailureCapture.ValidBounds(int.MinValue, 0, int.MaxValue, 100));
    }
}
