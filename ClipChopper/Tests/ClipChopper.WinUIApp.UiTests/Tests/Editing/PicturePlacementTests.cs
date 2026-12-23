using ClipChopper.Editing.Geometry;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Editing;

public sealed class PicturePlacementTests
{
    private const int VideoWidth = 800;
    private const int VideoHeight = 600;
    private const double AspectRatio = 4.0 / 3;
    private const int Digits = 9;
    private static readonly CropSelection ReverseDrag = new(new VideoPoint(300, 250), new VideoPoint(200, 200));

    public PicturePlacementTests()
    {
    }

    [Fact]
    public void WideAreaMapsThePictureBetweenSideBars()
    {
        // The picture is 400 by 300 with a 300 wide bar on each side. One area unit is two pixels.
        var placement = new PicturePlacement(1000, 300, VideoWidth, VideoHeight, AspectRatio, 0);

        AssertPoint(new VideoPoint(200, 200), placement.ToVideo(400, 100));
        AssertPoint(new VideoPoint(0, 200), placement.ToVideo(100, 100));
        AssertPoint(new VideoPoint(VideoWidth, VideoHeight), placement.ToVideo(900, 350));
        AssertPoint(new VideoPoint(100, 0), placement.ToVideo(350, -20));
        AssertArea(new PictureBounds(400, 100, 50, 25), placement.ToArea(ReverseDrag));
    }

    [Fact]
    public void TallAreaMapsThePictureBetweenTopAndBottomBars()
    {
        // The picture is 400 by 300 with a 150 high bar above and below. One area unit is two pixels.
        var placement = new PicturePlacement(400, 600, VideoWidth, VideoHeight, AspectRatio, 0);

        AssertPoint(new VideoPoint(200, 100), placement.ToVideo(100, 200));
        AssertPoint(new VideoPoint(200, 0), placement.ToVideo(100, 50));
        AssertPoint(new VideoPoint(VideoWidth, VideoHeight), placement.ToVideo(500, 590));
        AssertPoint(new VideoPoint(0, 300), placement.ToVideo(-10, 300));
        AssertArea(new PictureBounds(100, 250, 50, 25), placement.ToArea(ReverseDrag));
    }

    [Fact]
    public void ResizedAreaKeepsTheSelectedPixels()
    {
        var small = new PicturePlacement(1000, 300, VideoWidth, VideoHeight, AspectRatio, 0);
        var large = new PicturePlacement(2000, 600, VideoWidth, VideoHeight, AspectRatio, 0);
        var matching = new PicturePlacement(800, 600, VideoWidth, VideoHeight, AspectRatio, 0);

        AssertPoint(new VideoPoint(200, 200), large.ToVideo(800, 200));
        AssertPoint(new VideoPoint(200, 200), matching.ToVideo(200, 200));
        AssertArea(new PictureBounds(400, 100, 50, 25), small.ToArea(ReverseDrag));
        AssertArea(new PictureBounds(800, 200, 100, 50), large.ToArea(ReverseDrag));
        AssertArea(new PictureBounds(200, 200, 100, 50), matching.ToArea(ReverseDrag));
    }

    [Theory]
    [InlineData(90)]
    [InlineData(-90)]
    public void PortraitVideoUsesTheRotatedPictureForTheFrameAndPointer(int rotation)
    {
        var placement = new PicturePlacement(800, 600, 640, 360, 16.0 / 9, rotation);

        AssertArea(new PictureBounds(231.25, 0, 337.5, 600), placement.ToArea(placement.FullFrame));
        AssertPoint(new VideoPoint(180, 320), placement.ToVideo(400, 300));
    }

    private static void AssertPoint(VideoPoint expected, VideoPoint actual)
    {
        Assert.Equal(expected.X, actual.X, Digits);
        Assert.Equal(expected.Y, actual.Y, Digits);
    }

    private static void AssertArea(PictureBounds expected, PictureBounds actual)
    {
        Assert.Equal(expected.X, actual.X, Digits);
        Assert.Equal(expected.Y, actual.Y, Digits);
        Assert.Equal(expected.Width, actual.Width, Digits);
        Assert.Equal(expected.Height, actual.Height, Digits);
    }
}
