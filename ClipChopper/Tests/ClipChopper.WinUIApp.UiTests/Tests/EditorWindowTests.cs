using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using ClipChopper.WinUIApp.UiTests.Platform;
using Xunit;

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

    [UiFact]
    public void FirstLaunchFitsOneWorkArea()
    {
        using var settings = new TestSettingsFolder();
        using var app = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: Unchanged);
        var bounds = app.Window.BoundingRectangle;
        Assert.Contains(MonitorWorkAreas.Read(), area => area.Contains(bounds));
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

    [UiFact]
    public void RestoresOnTheLastDisplayAfterMovingAMaximizedWindow()
    {
        using var settings = new TestSettingsFolder();
        var screens = MonitorWorkAreas.Read();
        var target = screens.Last();
        var options = new AppLaunchOptions { WindowPosition = screens.First().Location };
        using (var app = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: options))
        {
            app.Maximize();
            DesktopWindows.MoveMaximized(app.Window.Properties.NativeWindowHandle.Value, target);
            Assert.True(app.IsMaximized);
            Assert.True(app.Window.BoundingRectangle.Contains(target.Left + target.Width / 2, target.Top + target.Height / 2),
                $"Expected a maximized window on {target}, got {app.Window.BoundingRectangle}.");
            Assert.True(app.CloseMainWindow());
        }

        using var restarted = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: Unchanged);
        Assert.True(restarted.IsMaximized);
        restarted.Restore();
        Assert.True(target.Contains(restarted.Window.BoundingRectangle),
            $"Expected the restored window on {target}, got {restarted.Window.BoundingRectangle}.");
    }

    [UiFact]
    public void FitsTheEditorWhenTheSavedMonitorIsMissing()
    {
        using var settings = new TestSettingsFolder();
        var missing = new WindowSettings(-30000, -30000, 8000, 5000, 96, false);
        Assert.True(new SettingsFile(settings.Path).TrySaveWindow(missing));
        using var app = _clip.OpenInAppWithSettings(settings.Path, openClip: false, options: Unchanged);
        var bounds = app.Window.BoundingRectangle;
        Assert.Contains(MonitorWorkAreas.Read(), area => area.Contains(bounds));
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
