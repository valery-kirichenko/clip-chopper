using Windows.Graphics;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class WindowBoundsTests
{
    public WindowBoundsTests()
    {
    }

    [Fact]
    public void ScalesOnlyTheWindowOnADisplayAboveAndLeftOfThePrimaryDisplay()
    {
        var area = new RectInt32(-1600, -900, 1600, 860);

        var bounds = WindowBounds.CenterIn(area, scale: 1.5, logicalWidth: 400, logicalHeight: 500);

        Assert.Equal(new RectInt32(-1100, -845, 600, 750), bounds);
    }

    [Fact]
    public void FitsTheScaledWindowInsideASmallWorkArea()
    {
        var area = new RectInt32(48, 32, 800, 700);

        var bounds = WindowBounds.CenterIn(area, scale: 1.25, logicalWidth: 600, logicalHeight: 640);

        Assert.Equal(new RectInt32(73, 32, 750, 700), bounds);
    }
}
