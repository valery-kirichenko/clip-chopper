using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using ClipChopper.WinUIApp.UiTests.Platform;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using Xunit;
using Screen = System.Windows.Forms.Screen;

namespace ClipChopper.WinUIApp.UiTests.Tests;

[Collection("UI")]
public sealed class EditorWindowTests
{
    private static readonly AppLaunchOptions Unchanged = new() { WindowPosition = null, WindowSize = null };
    private readonly TestClipFixture _clip;

    public EditorWindowTests(TestClipFixture clip)
    {
        _clip = clip;
    }

    [UiFact(hiddenOnly: true)]
    public void MoreClosesWhenEditorLosesActivation()
    {
        using var settings = new TestSettingsFolder();
        using var app = _clip.OpenInAppWithSettings(settings.Path, openClip: false);
        app.NotifyActivation(true);
        app.Page.MoreButton.Patterns.Invoke.Pattern.Invoke();
        foreach (var id in new[] { "MicaKind", "PreciseSeeking" })
        {
            var initial = app.WaitForMoreItem(id).Patterns.Toggle.Pattern.ToggleState.Value;

            app.NotifyActivation(false);
            var closed = Retry.WhileFalse(() => app.FindMoreItem(id) == null, UiTiming.Timeout, UiTiming.PollInterval);
            Assert.True(closed.Result, $"{id} stayed open after deactivation.");
            app.NotifyActivation(true);
            app.Page.MoreButton.Patterns.Invoke.Pattern.Invoke();

            var item = app.WaitForMoreItem(id);
            Assert.True(item.Properties.IsKeyboardFocusable.Value);
            var toggle = item.Patterns.Toggle.Pattern;
            Assert.Equal(initial, toggle.ToggleState.Value);
            toggle.Toggle();
            Assert.Equal(initial == ToggleState.On ? ToggleState.Off : ToggleState.On, toggle.ToggleState.Value);
        }
    }

    [UiFact]
    public void FirstLaunchFitsOneWorkArea()
    {
        using var settings = new TestSettingsFolder();
        using var app = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: Unchanged);
        var bounds = app.Window.BoundingRectangle;
        var work = Screen.FromRectangle(bounds).WorkingArea;
        Assert.True(work.Contains(bounds));
        var width = Math.Min(work.Width, CaptureRegions.Scale(EditorDefaults.WindowWidth, app.WindowDpi));
        var height = Math.Min(work.Height, CaptureRegions.Scale(EditorDefaults.WindowHeight, app.WindowDpi));
        Assert.InRange(bounds.Width, width, width + 1);
        Assert.InRange(bounds.Height, height, height + 1);
        Assert.False(app.IsMaximized);
        Assert.False(app.IsMinimized);
    }

    [UiFact]
    public void RestoresNormalBoundsOnTheSameDisplay()
    {
        using var settings = new TestSettingsFolder();
        var target = MonitorWorkAreas.EditorTarget();
        var options = new AppLaunchOptions { WindowPosition = target.Location, WindowSize = target.Size };
        using (var app = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: options))
        {
            Assert.Equal(target, app.Window.BoundingRectangle);
            Assert.True(app.CloseMainWindow());
        }

        using var restarted = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: Unchanged);
        Assert.Equal(target, restarted.Window.BoundingRectangle);
    }

    [UiTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReopensMaximizedWithThePreviousNormalBounds(bool minimizeBeforeClose)
    {
        using var settings = new TestSettingsFolder();
        var bounds = MonitorWorkAreas.EditorTarget();
        var options = new AppLaunchOptions { WindowPosition = bounds.Location, WindowSize = bounds.Size };
        using (var app = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: options))
        {
            app.Maximize();
            Assert.True(app.IsMaximized);
            if (minimizeBeforeClose)
            {
                app.Minimize();
                Assert.True(app.IsMinimized);
            }

            Assert.True(app.CloseMainWindow());
        }

        using var restarted = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: Unchanged);
        Assert.True(restarted.IsMaximized);
        Assert.True(restarted.HasNoActivateStyle);
        restarted.Restore();
        Assert.Equal(bounds, restarted.Window.BoundingRectangle);
    }

    [UiFact]
    public void KeepsMaximizedStateAfterClosingWithAShortNormalWindow()
    {
        using var settings = new TestSettingsFolder();
        var options = new AppLaunchOptions { WindowSize = new System.Drawing.Size(900, 180) };
        using (var app = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: options))
        {
            app.Maximize();
            Assert.True(app.CloseMainWindow());
        }

        using var restarted = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: Unchanged);
        Assert.True(restarted.IsMaximized);
        restarted.Restore();
        Assert.True(restarted.Window.BoundingRectangle.Height >= EditorDefaults.MinimumWindowHeight);
    }

    [UiTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RestoresOnTheLastDisplayAfterMovingAMaximizedWindow(bool returnToFirst)
    {
        using var settings = new TestSettingsFolder();
        var screens = MonitorWorkAreas.Read();
        var target = screens.Last();
        var first = screens.First();
        var normal = new System.Drawing.Rectangle(first.Left + 40, first.Top + 35,
            Math.Min(first.Width - 80, 2048), Math.Min(first.Height - 70, 1100));
        var options = new AppLaunchOptions { WindowPosition = normal.Location, WindowSize = normal.Size };
        using (var app = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: options))
        {
            app.Maximize();
            var handle = app.Window.Properties.NativeWindowHandle.Value;
            DesktopWindows.MoveMaximized(handle, target);
            Assert.True(app.IsMaximized);
            Assert.True(app.Window.BoundingRectangle.Contains(target.Left + target.Width / 2, target.Top + target.Height / 2),
                $"Expected a maximized window on {target}, got {app.Window.BoundingRectangle}.");
            if (returnToFirst)
            {
                DesktopWindows.MoveMaximized(handle, first);
                Assert.True(app.IsMaximized);
            }

            Assert.True(app.CloseMainWindow());
        }

        using var restarted = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: Unchanged);
        Assert.True(restarted.IsMaximized);
        restarted.Restore();
        if (returnToFirst)
        {
            Assert.Equal(normal, restarted.Window.BoundingRectangle);
        }
        else
        {
            Assert.True(target.Contains(restarted.Window.BoundingRectangle),
                $"Expected the restored window on {target}, got {restarted.Window.BoundingRectangle}.");
        }
    }

    [UiFact]
    public void CentersTheEditorAtTheNewScaleWhenTheSavedMonitorIsMissing()
    {
        using var settings = new TestSettingsFolder();
        // The missing display used 200% scaling.
        var missing = new WindowSettings(-30000, -30000, 960, 576, 192, false);
        Assert.True(new SettingsFile(settings.Path).TrySaveWindow(missing));
        using var app = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: Unchanged);
        var bounds = app.Window.BoundingRectangle;
        var work = Screen.FromPoint(System.Drawing.Point.Empty).WorkingArea;
        Assert.True(work.Contains(bounds));
        Assert.InRange(Math.Abs((bounds.Left - work.Left) - (work.Right - bounds.Right)), 0, 1);
        Assert.InRange(Math.Abs((bounds.Top - work.Top) - (work.Bottom - bounds.Bottom)), 0, 1);
        Assert.Equal(Math.Min(work.Width, CaptureRegions.Scale(480, app.WindowDpi)), bounds.Width);
        Assert.Equal(Math.Min(work.Height, CaptureRegions.Scale(288, app.WindowDpi)), bounds.Height);
    }

    [UiFact]
    public void RestoresTheWholeTitleBarWhenTheSavedWindowCrossesTheTopAndRightEdges()
    {
        using var settings = new TestSettingsFolder();
        var work = MonitorWorkAreas.Read().MaxBy(area => area.Width);
        var saved = new WindowSettings(work.Right - 720, work.Top - 48, 960, 576, 96, false);
        Assert.True(new SettingsFile(settings.Path).TrySaveWindow(saved));
        using var app = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: Unchanged);
        var bounds = app.Window.BoundingRectangle;
        Assert.True(work.Contains(bounds));
        Assert.Equal(work.Top, bounds.Top);
        Assert.Equal(work.Right, bounds.Right);
        Assert.Equal(Math.Min(work.Width, CaptureRegions.Scale(960, app.WindowDpi)), bounds.Width);
        Assert.Equal(Math.Min(work.Height, CaptureRegions.Scale(576, app.WindowDpi)), bounds.Height);
    }

    [UiFact]
    public void FitsAnOversizedNormalWindowToTheWorkArea()
    {
        using var settings = new TestSettingsFolder();
        var oversized = new WindowSettings(-30000, -30000, 24000, 24000, 96, false);
        Assert.True(new SettingsFile(settings.Path).TrySaveWindow(oversized));
        using var app = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: Unchanged);
        Assert.False(app.IsMaximized);
        Assert.Contains(app.Window.BoundingRectangle, MonitorWorkAreas.Read());
    }

    [UiFact]
    public void RestoresTheLastNormalBoundsAfterMinimize()
    {
        using var settings = new TestSettingsFolder();
        var bounds = MonitorWorkAreas.EditorTarget();
        var options = new AppLaunchOptions { WindowPosition = bounds.Location, WindowSize = bounds.Size };
        using (var app = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: options))
        {
            app.Minimize();
            Assert.True(app.IsMinimized);
            Assert.True(app.CloseMainWindow());
        }

        using var restarted = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: Unchanged);
        Assert.False(restarted.IsMinimized);
        Assert.Equal(bounds, restarted.Window.BoundingRectangle);
    }
}
