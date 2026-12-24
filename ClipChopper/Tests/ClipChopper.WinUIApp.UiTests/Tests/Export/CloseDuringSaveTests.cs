using System.Globalization;
using System.Text.Json;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Export;

[Collection("UI")]
public sealed class CloseDuringSaveTests
{
    private const string ShareName = "share";
    private readonly TestClipFixture _clip;

    public CloseDuringSaveTests(TestClipFixture clip)
    {
        _clip = clip;
    }

    [UiFact]
    public void ClosingDuringEncodingLeavesNoUnpublishedVideo()
    {
        using var settings = new TestSettingsFolder();
        using var output = new TestSettingsFolder();
        WriteProfile(settings, output);
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        var range = app.Page.ReadRange();
        Assert.NotNull(range);
        var target = StartExport(app, output);

        ClipChopperApp.InvokeCloseButton(app.Window);
        Find(app, "PrimaryButton").Patterns.Invoke.Pattern.Invoke();
        WaitForExit(app);

        Assert.Equal(target, Assert.Single(Directory.GetFiles(output.Path, "*.mp4")));
        using var video = ClipProbe.Probe(target);
        var streams = video.RootElement.GetProperty("streams").EnumerateArray();
        var stream = Assert.Single(streams, item => item.GetProperty("codec_type").GetString() == "video");
        var seconds = double.Parse(stream.GetProperty("duration").ToString(), CultureInfo.InvariantCulture);
        var expectedMs = range.StopMs - range.StartMs;
        Assert.InRange(Math.Abs(seconds * 1000 - expectedMs), 0, MainWindowPage.FrameToleranceMs);
        Assert.Equal(target, Assert.Single(SavedOutput.Read(settings.Path)).Output);
        // The profile has no window section, so only the close can add one.
        Assert.NotNull(new SettingsFile(settings.Path).LoadAsUser().WindowSettings);
    }

    [UiTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClosingDuringEncodingKeepsAHistoryWarningVisible(bool chooseFinish)
    {
        using var settings = new TestSettingsFolder();
        using var output = new TestSettingsFolder();
        WriteProfile(settings, output);
        var history = SavedOutput.HistoryPath(settings.Path);
        const string unrelated = "A different program wrote this file.\n";
        File.WriteAllText(history, unrelated);
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        var target = StartExport(app, output);

        ClipChopperApp.InvokeCloseButton(app.Window);
        var finish = Find(app, "PrimaryButton");
        if (chooseFinish)
        {
            finish.Patterns.Invoke.Pattern.Invoke();
        }

        var warning = Retry.WhileNull(
            () => app.Window.FindFirstDescendant(factory => factory.ByAutomationId("SaveHistoryWarning")),
            TimeSpan.FromSeconds(45),
            UiTiming.PollInterval,
            throwOnTimeout: true
        ).Result;
        Assert.NotNull(warning);
        Assert.Contains(Path.GetFileName(history), warning.Name);
        Assert.Equal(unrelated, File.ReadAllText(history));
        Assert.True(File.Exists(target));
    }

    [UiTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACompletedExportKeepsTheChoiceOpenAndDisablesCancel(bool close)
    {
        using var settings = new TestSettingsFolder();
        using var output = new TestSettingsFolder();
        WriteProfile(settings, output);
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        var target = StartExport(app, output);

        ClipChopperApp.InvokeCloseButton(app.Window);
        var cancel = Find(app, "SecondaryButton");
        Assert.True(cancel.IsEnabled);
        var status = Find(app, "CloseStatus");
        Retry.WhileFalse(() => status.Name.Contains('%'), UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
        var first = status.Name;
        Retry.WhileFalse(() => status.Name != first, UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
        var finish = Find(app, "PrimaryButton");
        var stay = Find(app, "CloseButton");
        Assert.False(app.Page.CropButton.IsEnabled);
        Assert.False(app.Page.SeekSlider.IsEnabled);
        Assert.False(Find(app, "CancelExport").IsEnabled);
        Assert.True(stay.Properties.HasKeyboardFocus.ValueOrDefault);
        var cancelBounds = cancel.BoundingRectangle;
        var stayBounds = stay.BoundingRectangle;
        Assert.True(finish.BoundingRectangle.Right <= cancelBounds.Left);
        Assert.True(cancelBounds.Right <= stayBounds.Left);
        var detail = Find(app, "CloseDetail");
        Retry.WhileFalse(() => detail.Name.Contains(Path.GetFileName(target)), TimeSpan.FromSeconds(45),
            UiTiming.PollInterval, throwOnTimeout: true);
        Assert.False(cancel.IsEnabled);
        Assert.True(File.Exists(target));
        Assert.Equal(cancelBounds, cancel.BoundingRectangle);
        Assert.Equal(stayBounds, stay.BoundingRectangle);
        if (close)
        {
            finish.Patterns.Invoke.Pattern.Invoke();
            WaitForExit(app);
            Assert.Equal(target, Assert.Single(SavedOutput.Read(settings.Path)).Output);
            return;
        }
        stay.Patterns.Invoke.Pattern.Invoke();
        Retry.WhileFalse(() => app.Page.SaveButton.IsEnabled, UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
        Assert.True(app.Page.CropButton.IsEnabled);
        Assert.True(app.Page.SeekSlider.IsEnabled);
        Assert.False(app.HasExited);
    }

    [UiTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClosingAMinimizedEditorShowsTheQuestionBeforeExit(bool alreadyChoosing)
    {
        using var settings = new TestSettingsFolder();
        using var output = new TestSettingsFolder();
        WriteProfile(settings, output);
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        StartExport(app, output);
        if (alreadyChoosing)
        {
            Assert.True(app.RequestMainWindowClose());
            Find(app, "SecondaryButton");
        }
        app.Minimize();
        Assert.True(app.IsMinimized);
        Assert.True(app.RequestMainWindowClose());

        var restored = Retry.WhileFalse(() => !app.IsMinimized, TimeSpan.FromSeconds(3),
            UiTiming.PollInterval, throwOnTimeout: false).Result;
        if (!restored)
        {
            // Let the driver dismiss a hidden question before reporting the failure.
            app.Restore();
        }
        Find(app, "SecondaryButton").Patterns.Invoke.Pattern.Invoke();
        WaitForExit(app);
        Assert.True(restored, "The close question stayed in a minimized window.");
        Assert.Empty(Directory.GetFiles(output.Path));
        Assert.False(File.Exists(SavedOutput.HistoryPath(settings.Path)));
    }

    [UiFact]
    public void StayOpenInTheStatusBarRevokesThePendingClose()
    {
        using var settings = new TestSettingsFolder();
        using var output = new TestSettingsFolder();
        WriteProfile(settings, output);
        var options = new AppLaunchOptions { LogicalWindowSize = AppLaunchOptions.DefaultWindowSize };
        using var app = _clip.OpenInAppWithSettings(settings.Path, openClip: true, options);
        var target = StartExport(app, output);

        ClipChopperApp.InvokeCloseButton(app.Window);
        Find(app, "PrimaryButton").Patterns.Invoke.Pattern.Invoke();
        var stay = Retry.WhileNull(
            () => app.Window.FindFirstDescendant(f => f.ByAutomationId("StayOpen")),
            TimeSpan.FromSeconds(3), UiTiming.PollInterval, throwOnTimeout: false, ignoreException: true
        ).Result;
        if (stay == null)
        {
            WaitForExit(app);
            Assert.Fail("Finish and close left no way to stay open in the status bar.");
        }
        Assert.False(Find(app, "CloseNotice").IsOffscreen);
        Assert.False(stay.IsOffscreen);
        var cancel = Find(app, "CancelExport");
        Assert.True(cancel.IsEnabled);
        var width = CaptureRegions.Scale(EditorDefaults.MinimumWindowWidth, app.WindowDpi);
        var original = app.Window.BoundingRectangle;
        app.Window.Patterns.Transform.Pattern.Resize(width, original.Height);
        var fits = Retry.WhileFalse(() => app.Window.BoundingRectangle.Width == width && !stay.IsOffscreen && !cancel.IsOffscreen &&
            app.Window.BoundingRectangle.Contains(stay.BoundingRectangle) &&
            app.Window.BoundingRectangle.Contains(cancel.BoundingRectangle) &&
            stay.BoundingRectangle.Right <= cancel.BoundingRectangle.Left,
            TimeSpan.FromSeconds(3), UiTiming.PollInterval, throwOnTimeout: false).Result;
        if (!fits)
        {
            app.Window.Patterns.Transform.Pattern.Resize(original.Width, original.Height);
        }
        stay.Patterns.Invoke.Pattern.Invoke();
        Retry.WhileFalse(() => app.Window.FindFirstDescendant(f => f.ByAutomationId("StayOpen")) == null,
            UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
        Retry.WhileFalse(() => File.Exists(target) && app.Page.SaveButton.IsEnabled,
            TimeSpan.FromSeconds(45), UiTiming.PollInterval, throwOnTimeout: true);
        Assert.True(fits, "Stay open and Cancel must fit at the minimum editor width.");
        Assert.Equal(target, Assert.Single(SavedOutput.Read(settings.Path)).Output);
    }

    [UiFact]
    public void StayOnASecondCloseRequestLetsTheExportFinishInTheEditor()
    {
        using var settings = new TestSettingsFolder();
        using var output = new TestSettingsFolder();
        WriteProfile(settings, output);
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        var target = StartExport(app, output);

        ClipChopperApp.InvokeCloseButton(app.Window);
        Find(app, "PrimaryButton").Patterns.Invoke.Pattern.Invoke();
        Retry.WhileFalse(() => app.Window.FindFirstDescendant(f => f.ByAutomationId("PrimaryButton")) == null,
            UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
        ClipChopperApp.InvokeCloseButton(app.Window);
        Find(app, "CloseButton").Patterns.Invoke.Pattern.Invoke();
        Retry.WhileFalse(() => File.Exists(target) && app.Page.SaveButton.IsEnabled,
            TimeSpan.FromSeconds(45), UiTiming.PollInterval, throwOnTimeout: true);
        Assert.Null(app.Window.FindFirstDescendant(f => f.ByAutomationId("StayOpen")));
        Assert.False(app.HasExited);
        Assert.Equal(target, Assert.Single(SavedOutput.Read(settings.Path)).Output);
    }

    [UiFact]
    public void CancelAndCloseWaitsForCleanupAndKeepsTheTrim()
    {
        using var settings = new TestSettingsFolder();
        using var output = new TestSettingsFolder();
        WriteProfile(settings, output, separate: true);
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        StartExport(app, output);

        ClipChopperApp.InvokeCloseButton(app.Window);
        Find(app, "SecondaryButton").Patterns.Invoke.Pattern.Invoke();
        WaitForExit(app);
        var trim = Assert.Single(Directory.GetFiles(output.Path, "*.mp4"));
        Assert.Equal("cut.mp4", Path.GetFileName(trim));
        Assert.Equal(trim, Assert.Single(SavedOutput.Read(settings.Path)).Output);
    }

    private static AutomationElement Find(ClipChopperApp app, string id)
    {
        var control = Retry.WhileNull(
            () => app.Window.FindFirstDescendant(factory => factory.ByAutomationId(id)),
            UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true, ignoreException: true
        ).Result;
        return control ?? throw new TimeoutException($"Missing dialog control {id}.");
    }

    private static void WaitForExit(ClipChopperApp app) =>
        Retry.WhileFalse(() => app.HasExited, TimeSpan.FromSeconds(45), UiTiming.PollInterval, throwOnTimeout: true);

    private static void WriteProfile(TestSettingsFolder settings, TestSettingsFolder output) =>
        WriteProfile(settings, output, separate: false);

    private static void WriteProfile(TestSettingsFolder settings, TestSettingsFolder output, bool separate)
    {
        var profile = new
        {
            UserSettings = new { Saving = new { OutputFolder = output.Path, SaveHistoryEnabled = true } },
            ShareSettings = new { SeparateFile = separate },
            NamingSettings = new { TrimTemplate = "cut", ShareTemplate = ShareName },
            VideoSettings = new { Reencode = true, Encoder = "libx264", Preset = "veryslow", Height = 1080 },
        };
        File.WriteAllText(settings.FilePath, JsonSerializer.Serialize(profile));
    }

    private static string StartExport(ClipChopperApp app, TestSettingsFolder output)
    {
        var target = Path.Combine(output.Path, ShareName + ".mp4");
        app.Page.SaveButton.Patterns.Invoke.Pattern.Invoke();
        Retry.WhileFalse(
            () => Directory.EnumerateFiles(output.Path, "*.mp4").Any(path => path != target &&
                Path.GetFileName(path) != "cut.mp4" && new FileInfo(path).Length > 0) &&
                app.Window.FindFirstDescendant(factory => factory.ByAutomationId("ExportLabel"))?.Name == $"Encoding {Path.GetFileName(target)}",
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true,
            ignoreException: true
        );
        return target;
    }
}
