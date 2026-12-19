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
        const string shareName = "share";
        var profile = new
        {
            UserSettings = new { OutputFolder = output.Path },
            ShareSettings = new { SeparateFile = false },
            NamingSettings = new { ShareTemplate = shareName },
            VideoSettings = new { Reencode = true, Encoder = "libx264", Preset = "medium", Height = 720 },
        };
        File.WriteAllText(settings.FilePath, JsonSerializer.Serialize(profile));
        var target = Path.Combine(output.Path, shareName + ".mp4");
        using (var app = _clip.OpenInAppWithSettings(settings.Path))
        {
            app.Page.SaveButton.Patterns.Invoke.Pattern.Invoke();
            Retry.WhileFalse(
                () => Directory.EnumerateFiles(output.Path, "*.mp4").Any(path => path != target && new FileInfo(path).Length > 0),
                UiTiming.Timeout,
                UiTiming.PollInterval,
                throwOnTimeout: true,
                ignoreException: true
            );
        }

        Assert.Equal(target, Assert.Single(Directory.GetFiles(output.Path, "*.mp4")));
        using var video = ClipProbe.Probe(target);
        Assert.Single(video.RootElement.GetProperty("streams").EnumerateArray(), stream => stream.GetProperty("codec_type").GetString() == "video");
        Assert.Equal(Path.GetFileName(target), Assert.Single(SavedOutput.Read(output.Path)).Output);
        // The profile has no window section, so only the close can add one.
        Assert.NotNull(new SettingsFile(settings.Path).Load().WindowSettings);
    }
}
