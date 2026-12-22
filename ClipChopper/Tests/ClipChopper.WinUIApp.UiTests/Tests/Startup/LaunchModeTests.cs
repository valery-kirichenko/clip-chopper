using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using ClipChopper.WinUIApp.UiTests.Platform;
using Xunit;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.TestClipFixture;

namespace ClipChopper.WinUIApp.UiTests.Tests.Startup;

[Collection("UI")]
public sealed class LaunchModeTests
{
    private readonly TestClipFixture _clip;

    public LaunchModeTests(TestClipFixture clip)
    {
        _clip = clip;
    }

    [UiFact]
    public void ShowsWindowOnlyOnExpectedDesktop()
    {
        using var app = _clip.OpenInApp();
        app.Page.SeekTo(StartMs);
        app.Page.MarkStart(StartMs);

        var windowsOnInputDesktop = InputDesktop.FindVisibleWindows(app.ProcessId);

        if (UiTestMode.IsVisible)
        {
            Assert.NotEmpty(windowsOnInputDesktop);
        }
        else
        {
            Assert.Empty(windowsOnInputDesktop);
            Assert.NotEqual(app.DesktopName, InputDesktop.ReadName());
        }
    }

    /// <summary>
    /// Check the window style in every launch mode. A hidden desktop receives no input,
    /// so the foreground check alone cannot catch an incorrect window style.
    /// </summary>
    [UiFact]
    public void NeverTakesForeground()
    {
        using var watcher = ForegroundWatcher.Start();
        using var app = _clip.OpenInApp();
        app.Page.MarkRange(StartMs, EndMs);
        app.Capture("foreground").Dispose();

        var foregroundProcessIds = watcher.Stop();

        Assert.True(foregroundProcessIds.Count > 0, "The watcher saw no foreground window, so the focus check proves nothing.");
        Assert.DoesNotContain(app.ProcessId, foregroundProcessIds);
        Assert.True(app.HasNoActivateStyle, "The app window does not have WS_EX_NOACTIVATE.");
        if (!UiTestMode.IsVisible)
        {
            Assert.NotEqual(app.DesktopName, InputDesktop.ReadName());
        }
    }

    [UiFact]
    public void KeepsPlayerMutedInTestMode()
    {
        using var app = _clip.OpenInApp();
        app.Page.SeekTo(StartMs);
        app.Page.MarkStart(StartMs);
        app.Capture("muted").Dispose();

        Assert.True(app.Page.IsMuted(), "The player must stay muted after the video opens.");
        var volume = app.Page.VolumeSlider.Patterns.RangeValue.Pattern;
        var maximum = volume.Maximum.Value;
        Assert.True(maximum > 0);
        volume.SetValue(maximum);
        Assert.Equal(maximum, volume.Value.Value);
        Assert.True(app.Page.IsMuted(), "Changing the slider must not change the player volume in test mode.");
    }
}
