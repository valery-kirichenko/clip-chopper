using System.Drawing;
using ClipChopper.WinUIApp.UiTests.Driver;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.TestHost;

public sealed class CaptureRegionsTests
{
    public CaptureRegionsTests()
    {
    }

    [Theory]
    [InlineData(96u, 1280, 720)]
    [InlineData(120u, 1600, 900)]
    [InlineData(144u, 1920, 1080)]
    public void ScalesALogicalWindowSizeToPhysicalPixels(uint dpi, int expectedWidth, int expectedHeight)
    {
        var size = AppLaunchOptions.DefaultWindowSize;
        Assert.Equal(expectedWidth, CaptureRegions.Scale(size.Width, dpi));
        Assert.Equal(expectedHeight, CaptureRegions.Scale(size.Height, dpi));
    }

    [Theory]
    [InlineData(96u, 150)]
    [InlineData(120u, 187)]
    [InlineData(144u, 225)]
    public void ScalesTheVolumeSliderWidth(uint dpi, int expectedWidth)
    {
        Assert.Equal(expectedWidth, CaptureRegions.Scale(CaptureRegions.VolumeSliderWidth, dpi));
    }

    [Fact]
    public void LocatesTrackSamplesAndThumbAt150PercentScale()
    {
        const uint dpi = 144;
        var bounds = new Rectangle(100, 40, 225, 30);

        var seekPoint = CaptureRegions.SeekTrack(bounds, startRatio: 0.4);
        var volumePoint = CaptureRegions.VolumeTrack(bounds, dpi);
        var thumbCenter = CaptureRegions.VolumeThumbCenter(bounds, volumeRatio: 0.25, dpi);

        Assert.Equal(new Point(145, 55), seekPoint);
        Assert.Equal(new Point(313, 55), volumePoint);
        Assert.Equal(163.75, thumbCenter);
    }
}
