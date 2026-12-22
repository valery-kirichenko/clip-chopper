using ClipChopper.Configuration;
using ClipChopper.Editing.Playback;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Playback;

public sealed class WheelVolumeTests
{
    private const int PlayerMaximum = 150;
    private const int WheelNotch = 120;

    public WheelVolumeTests()
    {
    }

    [Fact]
    public void WheelAmplifiesPastTheStartupLimitUpToThePlayerMaximum()
    {
        var louder = EditorSession.ScrollVolume(98, WheelNotch, PlayerMaximum);

        Assert.Equal(103, louder);
        Assert.True(louder > EditorSettings.MaximumVolume);
        Assert.Equal(PlayerMaximum, EditorSession.ScrollVolume(148, WheelNotch, PlayerMaximum));
        Assert.Equal(PlayerMaximum, EditorSession.ScrollVolume(PlayerMaximum, WheelNotch, PlayerMaximum));
    }

    [Fact]
    public void WheelStopsAtSilence()
    {
        Assert.Equal(0, EditorSession.ScrollVolume(3, -WheelNotch, PlayerMaximum));
        Assert.Equal(0, EditorSession.ScrollVolume(0, -WheelNotch, PlayerMaximum));
    }

    [Fact]
    public void WheelChangesVolumeOnlyInWholeSteps()
    {
        Assert.Equal(50, EditorSession.ScrollVolume(50, 23, PlayerMaximum));
        Assert.Equal(50, EditorSession.ScrollVolume(50, -23, PlayerMaximum));
        Assert.Equal(52, EditorSession.ScrollVolume(50, 48, PlayerMaximum));
        Assert.Equal(48, EditorSession.ScrollVolume(50, -71, PlayerMaximum));
    }
}
