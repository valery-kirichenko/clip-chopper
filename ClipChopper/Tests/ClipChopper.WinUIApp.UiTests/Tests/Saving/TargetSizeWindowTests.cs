using System.Globalization;
using System.Text.Json;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FlaUI.Core.Tools;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Saving;

[Collection("UI")]
public sealed class TargetSizeWindowTests
{
    public TargetSizeWindowTests()
    {
    }

    [UiFact]
    public void OversizedMainFileShowsItsMeasuredSizeAndKeepsTheTrim()
    {
        // Arrange.
        const decimal limit = 0.01m;
        using var settings = new TestSettingsFolder();
        using var output = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        File.WriteAllText(settings.FilePath, JsonSerializer.Serialize(new
        {
            UserSettings = new { Saving = new { OutputFolder = output.Path } },
            ShareSettings = new { SeparateFile = true },
            NamingSettings = new { TrimTemplate = "cut", ShareTemplate = "share" },
            VideoSettings = new { Reencode = true, Encoder = "libx264", Preset = "slow" },
        }));
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.Page.WaitUntilAudioTracksLoaded(UiTiming.Timeout);
        var page = app.OpenAdvancedSave();
        page.SelectTab("Audio");
        page.SelectOption("Keep only selected tracks...");
        page.ToggleAllTracks();
        page.SelectTab("Video");
        page.SelectVideoValue("RateMode", "Target size");
        page.SelectVideoValue("TargetMegabytes", limit.ToString(CultureInfo.InvariantCulture));
        Retry.WhileFalse(
            () => page.HasControl("SaveOnce"),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        );

        // Act.
        page.Save();
        Assert.True(app.RequestMainWindowClose());
        var captured = new HashSet<string>();
        var closedStatus = Retry.WhileNull(
            () =>
            {
                var text = app.Window.FindFirstDescendant(f => f.ByAutomationId("CloseStatus"))?.Name;
                if (text == null || text.Contains("Limit"))
                {
                    return text;
                }
                var stage = text.Contains("Retry 2") ? "retry-2" : text.Contains("Retry 1") ? "retry-1" : "first";
                if (text.Contains("share.mp4") && captured.Add(stage))
                {
                    app.Capture($"progress-{stage}").Dispose();
                }
                return null;
            },
            TimeSpan.FromSeconds(30),
            UiTiming.PollInterval,
            throwOnTimeout: true
        ).Result;
        app.Capture("target-size-dialog").Dispose();
        var stay = app.Window.FindFirstDescendant(f => f.ByAutomationId("CloseButton"));
        Assert.NotNull(stay);
        stay.Patterns.Invoke.Pattern.Invoke();
        var notice = Retry.WhileNull(
            () => app.Page.SaveButton.IsEnabled ? app.Window.FindFirstDescendant(f => f.ByAutomationId("ExportNotice")) : null,
            TimeSpan.FromSeconds(30),
            UiTiming.PollInterval,
            throwOnTimeout: true
        ).Result;

        // Assert.
        Assert.NotNull(notice);
        Assert.False(notice.IsOffscreen);
        app.Capture("target-size-overshoot").Dispose();
        var main = Path.Combine(output.Path, "share.mp4");
        var actual = new FileInfo(main).Length / 1_000_000m;
        Assert.True(actual > limit);
        Assert.Equal($"Saved {actual:0.######} MB · Limit {limit:0.######} MB", closedStatus);
        Assert.Equal($"{closedStatus} · share.mp4 · Kept cut.mp4", notice.Name);
        Assert.Equal(2, Directory.GetFiles(output.Path).Length);
        using var encoded = ClipProbe.Probe(main);
        Assert.Equal(1, encoded.RootElement.GetProperty("streams").GetArrayLength());
        using var trim = ClipProbe.Probe(Path.Combine(output.Path, "cut.mp4"));
        Assert.Equal(3, trim.RootElement.GetProperty("streams").GetArrayLength());
    }
}
