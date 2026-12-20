using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using Xunit;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.ClipProbe;

namespace ClipChopper.WinUIApp.UiTests.Tests;

[Collection("UI")]
public sealed class SaveFailureTests
{
    private readonly TestClipFixture _clip;

    public SaveFailureTests(TestClipFixture clip)
    {
        _clip = clip;
    }

    [UiFact]
    public void IncompatibleTrimShowsFFmpegErrorAndAllowsAnotherSave()
    {
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, """
            {"UserSettings":{"OutputExtension":".webm","SaveHistoryEnabled":true},"VideoSettings":{"Reencode":false}}
            """);
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        var trim = Path.Combine(settings.Path, "test.webm");
        app.OpenPicker(PickerButton.SaveClip).SaveAs(trim);

        var log = ReadErrorAndClose(app, trimSaved: false);
        Assert.Equal(settings.FilePath, Assert.Single(Directory.GetFiles(settings.Path)));
        Assert.Contains("WebM", log);
        Assert.Matches(@"(?i)exit code\s+-?[1-9]\d*", log);
        app.OpenPicker(PickerButton.SaveClip).Cancel();
    }

    [UiFact]
    public void FailedMp4EncodeKeepsTheMkvTrimAndExistingShareCopy()
    {
        const string unsupportedAudio = "wmav2";
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(TestClipFixture.FFmpegPath, extension: ".mkv", audioCodec: unsupportedAudio);
        File.WriteAllText(settings.FilePath, """
            {
              "UserSettings": { "SaveHistoryEnabled": true },
              "VideoSettings": { "Reencode": true, "Encoder": "libx264" },
              "NamingSettings": { "ShareTemplate": "test.share" },
              "AudioSettings": { "Mode": "Copy" }
            }
            """);
        var trim = Path.Combine(settings.Path, "test.mkv");
        var existing = Path.ChangeExtension(trim, ".share.mp4");
        const string previous = "Earlier export";
        File.WriteAllText(existing, previous);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.OpenPicker(PickerButton.SaveClip).SaveAs(trim);

        var log = ReadErrorAndClose(app, trimSaved: true);
        Assert.Contains(unsupportedAudio, log, StringComparison.OrdinalIgnoreCase);
        Assert.Matches(@"(?i)exit code\s+-?[1-9]\d*", log);
        Assert.Equal(previous, File.ReadAllText(existing));
        Assert.Equal(trim, Assert.Single(SavedOutput.Read(settings.Path)).Output);
        Assert.Equal(trim, Assert.Single(Directory.GetFiles(settings.Path).Except([settings.FilePath, existing, SavedOutput.HistoryPath(settings.Path)])));
        using var media = Probe(trim);
        Assert.Contains(
            media.RootElement.GetProperty("streams").EnumerateArray(),
            stream => stream.GetProperty("codec_name").GetString() == unsupportedAudio
        );
    }

    [UiFact]
    public void UnknownSourceBitrateKeepsTheTrimAndExplainsTheShareFailure()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: false, extension: ".mkv");
        File.WriteAllText(settings.FilePath, """
            {"UserSettings":{"SaveHistoryEnabled":true},"VideoSettings":{"Reencode":true,"Encoder":"libx264","BitrateKbps":null}}
            """);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var trim = Path.Combine(settings.Path, "test.mkv");
        app.OpenPicker(PickerButton.SaveClip).SaveAs(trim);

        var log = ReadErrorAndClose(app, trimSaved: true);
        Assert.Contains("bitrate", log, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(trim, Assert.Single(SavedOutput.Read(settings.Path)).Output);
        Assert.Equal(trim, Assert.Single(Directory.GetFiles(settings.Path).Except([settings.FilePath, SavedOutput.HistoryPath(settings.Path)])));
        using var media = Probe(trim);
        Assert.NotEmpty(media.RootElement.GetProperty("streams").EnumerateArray());
    }

    [UiFact]
    public void BlockedHistoryWarnsWithoutLosingTheVideo()
    {
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, """{"UserSettings":{"SaveHistoryEnabled":true},"VideoSettings":{"Reencode":false}}""");
        var history = SavedOutput.HistoryPath(settings.Path);
        const string unrelated = "A different program wrote this file.\n";
        File.WriteAllText(history, unrelated);
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        var trim = Path.Combine(settings.Path, "test.mp4");
        app.OpenPicker(PickerButton.SaveClip).SaveAs(trim);

        var warning = Retry.WhileNull(
            () => app.Window.FindFirstDescendant(factory => factory.ByAutomationId("SaveHistoryWarning")),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: false
        ).Result;
        Assert.NotNull(warning);
        Assert.Contains(Path.GetFileName(history), warning.Name);
        Assert.Equal(unrelated, File.ReadAllText(history));
        using var media = Probe(trim);
        Assert.NotEmpty(media.RootElement.GetProperty("streams").EnumerateArray());
    }

    private static string ReadErrorAndClose(ClipChopperApp app, bool trimSaved)
    {
        var details = Retry.WhileNull(
            () => app.Window.FindFirstDescendant(factory => factory.ByName("View Log")),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        ).Result;
        Assert.NotNull(details);
        var messages = app.Window.FindAllDescendants(factory => factory.ByControlType(ControlType.Text));
        var summary = trimSaved ? "trim is safe" : "could not save the trim";
        Assert.Contains(messages, message => message.Name.Contains(summary, StringComparison.OrdinalIgnoreCase));
        details.Patterns.ExpandCollapse.Pattern.Expand();
        var text = Retry.WhileNull(
            () => details.FindAllDescendants(factory => factory.ByControlType(ControlType.Text)).FirstOrDefault(item => item.Name != "View Log"),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        ).Result;
        Assert.NotNull(text);
        var log = text.Name;
        var close = app.Window.FindFirstDescendant(factory => factory.ByAutomationId("CloseButton"));
        Assert.NotNull(close);
        close.Patterns.Invoke.Pattern.Invoke();
        Retry.WhileFalse(() => app.Page.SaveButton.IsEnabled, UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
        return log;
    }
}
