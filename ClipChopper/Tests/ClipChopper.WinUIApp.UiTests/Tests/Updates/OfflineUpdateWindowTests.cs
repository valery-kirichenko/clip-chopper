using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FlaUI.Core.Tools;
using Xunit;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.TestClipFixture;

namespace ClipChopper.WinUIApp.UiTests.Tests.Updates;

[Collection("UI")]
public sealed class OfflineUpdateWindowTests
{
    [UiFact]
    public void OfflineCheckLeavesEditingAndExportAvailableBeforeRetry()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: false);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var page = app.OpenSettings();
        page.Select("AboutTab");

        // The isolated editor has no local release response yet.
        page.Invoke("CheckUpdates");
        WaitFor(() => page.IsVisible("UpdateStatusText") && page.Find("CheckUpdates").IsEnabled);
        Assert.Equal("Could not reach GitHub. Try again later.", page.Find("UpdateStatusText").Name);
        Assert.False(page.IsVisible("ViewRelease"));
        page.Capture("offline-update");

        app.Page.MarkRange(StartMs, EndMs);
        var trim = Path.Combine(Path.GetDirectoryName(clip.ClipPath)!, $"Trimmed {clip.FileName}");
        app.Page.SaveButton.Patterns.Invoke.Pattern.Invoke();
        Retry.WhileFalse(
            () => File.Exists(trim) && new FileInfo(trim).Length > 0 && app.Page.SaveButton.IsEnabled,
            TimeSpan.FromSeconds(30), UiTiming.PollInterval, throwOnTimeout: true
        );
        using var output = ClipProbe.Probe(trim);
        var streams = output.RootElement.GetProperty("streams").EnumerateArray();
        var video = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "video");
        ClipProbe.AssertMarkedDuration(video, 3 * MainWindowPage.FrameToleranceMs);

        File.WriteAllText(Path.Combine(settings.Path, "test-release.json"),
            """{"tag_name":"v99.0.0","draft":false,"prerelease":false}""");
        page.Invoke("CheckUpdates");
        WaitFor(() => page.IsVisible("ViewRelease"));
        Assert.Contains("99.0.0", page.Find("UpdateStatusText").Name);
    }

    private static void WaitFor(Func<bool> condition)
    {
        Retry.WhileFalse(condition, UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true, ignoreException: true);
    }
}
