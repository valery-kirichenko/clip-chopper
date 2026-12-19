using System.Globalization;
using System.Text.Json;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FlaUI.Core.Tools;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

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

        Assert.True(app.CloseMainWindow());

        Assert.Equal(target, Assert.Single(Directory.GetFiles(output.Path, "*.mp4")));
        using var video = ClipProbe.Probe(target);
        var streams = video.RootElement.GetProperty("streams").EnumerateArray();
        var stream = Assert.Single(streams, item => item.GetProperty("codec_type").GetString() == "video");
        var seconds = double.Parse(stream.GetProperty("duration").ToString(), CultureInfo.InvariantCulture);
        var expectedMs = range.StopMs - range.StartMs;
        Assert.InRange(Math.Abs(seconds * 1000 - expectedMs), 0, MainWindowPage.FrameToleranceMs);
        Assert.Equal(Path.GetFileName(target), Assert.Single(SavedOutput.Read(output.Path)).Output);
        // The profile has no window section, so only the close can add one.
        Assert.NotNull(new SettingsFile(settings.Path).Load().WindowSettings);
    }

    [UiFact]
    public void ClosingDuringEncodingKeepsAHistoryWarningVisible()
    {
        using var settings = new TestSettingsFolder();
        using var output = new TestSettingsFolder();
        WriteProfile(settings, output);
        var history = SavedOutput.HistoryPath(output.Path);
        const string unrelated = "A different program wrote this file.\n";
        File.WriteAllText(history, unrelated);
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        var target = StartExport(app, output);

        ClipChopperApp.InvokeCloseButton(app.Window);

        var warning = Retry.WhileNull(
            () => app.Window.FindFirstDescendant(factory => factory.ByAutomationId("SaveHistoryWarning")),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        ).Result;
        Assert.NotNull(warning);
        Assert.Contains(Path.GetFileName(history), warning.Name);
        Assert.Equal(unrelated, File.ReadAllText(history));
        Assert.True(File.Exists(target));
    }

    private static void WriteProfile(TestSettingsFolder settings, TestSettingsFolder output)
    {
        var profile = new
        {
            UserSettings = new { OutputFolder = output.Path },
            ShareSettings = new { SeparateFile = false },
            NamingSettings = new { ShareTemplate = ShareName },
            VideoSettings = new { Reencode = true, Encoder = "libx264", Preset = "medium", Height = 720 },
        };
        File.WriteAllText(settings.FilePath, JsonSerializer.Serialize(profile));
    }

    private static string StartExport(ClipChopperApp app, TestSettingsFolder output)
    {
        var target = Path.Combine(output.Path, ShareName + ".mp4");
        app.Page.SaveButton.Patterns.Invoke.Pattern.Invoke();
        Retry.WhileFalse(
            () => Directory.EnumerateFiles(output.Path, "*.mp4").Any(path => path != target && new FileInfo(path).Length > 0),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true,
            ignoreException: true
        );
        return target;
    }
}
