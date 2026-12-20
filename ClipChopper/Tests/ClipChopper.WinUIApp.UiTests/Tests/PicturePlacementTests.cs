using ClipChopper.Editing;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class PicturePlacementTests
{
    private const int VideoWidth = 800;
    private const int VideoHeight = 600;
    private const double AspectRatio = 4.0 / 3;
    private const int Digits = 9;

    public PicturePlacementTests()
    {
    }

    [Fact]
    public void WideAreaMapsThePictureBetweenSideBars()
    {
        // The picture is 400 by 300 with a 300 wide bar on each side. One area unit is two pixels.
        var placement = new PicturePlacement(1000, 300, VideoWidth, VideoHeight, AspectRatio);

        AssertPoint((200, 200), placement.ToVideo(400, 100));
        AssertPoint((0, 200), placement.ToVideo(100, 100));
        AssertPoint((VideoWidth, VideoHeight), placement.ToVideo(900, 350));
        AssertPoint((100, 0), placement.ToVideo(350, -20));
        AssertArea((400, 100, 50, 25), placement.ToArea(200, 200, 100, 50));
    }

    [Fact]
    public void TallAreaMapsThePictureBetweenTopAndBottomBars()
    {
        // The picture is 400 by 300 with a 150 high bar above and below. One area unit is two pixels.
        var placement = new PicturePlacement(400, 600, VideoWidth, VideoHeight, AspectRatio);

        AssertPoint((200, 100), placement.ToVideo(100, 200));
        AssertPoint((200, 0), placement.ToVideo(100, 50));
        AssertPoint((VideoWidth, VideoHeight), placement.ToVideo(500, 590));
        AssertPoint((0, 300), placement.ToVideo(-10, 300));
        AssertArea((100, 250, 50, 25), placement.ToArea(200, 200, 100, 50));
    }

    [Fact]
    public void ResizedAreaKeepsTheSelectedPixels()
    {
        var small = new PicturePlacement(1000, 300, VideoWidth, VideoHeight, AspectRatio);
        var large = new PicturePlacement(2000, 600, VideoWidth, VideoHeight, AspectRatio);
        var matching = new PicturePlacement(800, 600, VideoWidth, VideoHeight, AspectRatio);

        AssertPoint((200, 200), large.ToVideo(800, 200));
        AssertPoint((200, 200), matching.ToVideo(200, 200));
        AssertArea((400, 100, 50, 25), small.ToArea(200, 200, 100, 50));
        AssertArea((800, 200, 100, 50), large.ToArea(200, 200, 100, 50));
        AssertArea((200, 200, 100, 50), matching.ToArea(200, 200, 100, 50));
    }

    private static void AssertPoint((double X, double Y) expected, (double X, double Y) actual)
    {
        Assert.Equal(expected.X, actual.X, Digits);
        Assert.Equal(expected.Y, actual.Y, Digits);
    }

    private static void AssertArea(
        (double X, double Y, double Width, double Height) expected,
        (double X, double Y, double Width, double Height) actual
    )
    {
        Assert.Equal(expected.X, actual.X, Digits);
        Assert.Equal(expected.Y, actual.Y, Digits);
        Assert.Equal(expected.Width, actual.Width, Digits);
        Assert.Equal(expected.Height, actual.Height, Digits);
    }
}
