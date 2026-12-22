using ClipChopper.Domain.Selection;
using ClipChopper.Editing.Geometry;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Editing;

public sealed class CropRegionTests
{
    public CropRegionTests()
    {
    }

    [Fact]
    public void ReversedSelectionKeepsBothEdgesInsideTheFrame()
    {
        var selection = new CropSelection(new VideoPoint(15.5, 11), new VideoPoint(1.5, 3));
        var crop = new CropRegion(selection.Width, selection.Height, selection.X, selection.Y, true);

        Assert.Equal(2, crop.X);
        Assert.Equal(4, crop.Y);
        Assert.Equal(14, crop.X + crop.Width);
        Assert.Equal(10, crop.Y + crop.Height);
        Assert.True(crop.Fits(16, 12));
        Assert.False(crop.Fits(13, 12));
        Assert.False(crop.Fits(16, 9));
        Assert.Equal(crop, new CropRegion(crop.Width, crop.Height, crop.X, crop.Y, true));
    }

    [Fact]
    public void AnOddFrameNeedsAWholeCellInsideEachAxis()
    {
        Assert.True(new CropRegion(3, 3, 0, 0, false).Fits(3, 3));
        Assert.False(new CropRegion(1.5, 3, 1.5, 0, false).Fits(3, 3));
        Assert.False(new CropRegion(3, 1.5, 0, 1.5, false).Fits(3, 3));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public void InvalidCoordinatesCannotProduceAFilterArea(double coordinate)
    {
        Assert.False(new CropRegion(32, 32, coordinate, 0, false).HasPixels);
    }
}
