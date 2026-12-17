using ClipChopper.Configuration;
using Windows.Graphics;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class EditorWindowBoundsTests
{
    public EditorWindowBoundsTests()
    {
    }

    [Fact]
    public void FirstLaunchFitsASmallScreenAboveTheTaskbar()
    {
        var work = new RectInt32(0, 0, 1024, 688);
        Assert.Equal(work, EditorWindowBounds.Fit(null, work, 144));
    }

    [Fact]
    public void CentersTheWindowWhenTheUpperMonitorIsGone()
    {
        var saved = new WindowSettings(1625, -1032, 1120, 680, 96, false);
        var work = new RectInt32(40, 0, 1600, 1040);
        Assert.Equal(new RectInt32(280, 180, 1120, 680), EditorWindowBounds.Fit(saved, work, 96));
    }

    [Fact]
    public void KeepsTheWholeTitleBarVisibleAfterScaleAndWorkAreaChanges()
    {
        var saved = new WindowSettings(2350, -1080, 800, 600, 96, false);
        var work = new RectInt32(1591, -1040, 1920, 1040);
        Assert.Equal(new RectInt32(2311, -1040, 1200, 900), EditorWindowBounds.Fit(saved, work, 144));
    }
}
