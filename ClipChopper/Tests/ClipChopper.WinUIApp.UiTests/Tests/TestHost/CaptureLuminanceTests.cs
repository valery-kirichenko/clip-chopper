using System.Drawing;
using ClipChopper.WinUIApp.UiTests.Driver;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.TestHost;

public sealed class CaptureLuminanceTests
{
    public CaptureLuminanceTests()
    {
    }

    [Fact]
    public void MeasuresOnlyTheSelectedPixels()
    {
        using var bitmap = new Bitmap(5, 4);
        bitmap.SetPixel(1, 1, Color.White);
        bitmap.SetPixel(2, 1, Color.Red);
        bitmap.SetPixel(3, 1, Color.Red);
        bitmap.SetPixel(2, 2, Color.Blue);
        bitmap.SetPixel(3, 2, Color.Red);

        var sample = CaptureLuminance.Measure(bitmap, new Rectangle(2, 1, 2, 2));

        // The sample contains three red pixels at 54.213 and one blue pixel at 18.411.
        Assert.Equal(45.2625, sample.Mean, precision: 6);
        Assert.Equal(15.502721, sample.Deviation, precision: 6);
    }

    [Fact]
    public void AUniformRegionHasNoVariation()
    {
        using var bitmap = new Bitmap(2, 1);
        bitmap.SetPixel(0, 0, Color.Lime);
        bitmap.SetPixel(1, 0, Color.Lime);

        var sample = CaptureLuminance.Measure(bitmap, new Rectangle(0, 0, 2, 1));

        Assert.Equal(182.376, sample.Mean, precision: 6);
        Assert.Equal(0.0, sample.Deviation);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void RejectsAnEmptyRegion(int width, int height)
    {
        using var bitmap = new Bitmap(1, 1);
        var area = new Rectangle(0, 0, width, height);

        Assert.Throws<ArgumentOutOfRangeException>(() => CaptureLuminance.Measure(bitmap, area));
    }
}
