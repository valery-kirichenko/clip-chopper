using System.Drawing;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using ClipChopper.WinUIApp.UiTests.Platform;
using FlaUI.Core.Tools;
using Xunit;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.ClipProbe;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.TestClipFixture;

namespace ClipChopper.WinUIApp.UiTests.Tests.Export;

[Collection("UI")]
public sealed class ContainerWindowTests
{
    private const string Profile = """
        {
          "ShareSettings": { "SeparateFile": false },
          "NamingSettings": { "ShareTemplate": "Shared <FILENAME>" },
          "VideoSettings": { "Reencode": true, "Encoder": "libx264", "Preset": "slow", "BitrateKbps": 2500 },
          "AudioSettings": { "Mode": "Mix" }
        }
        """;

    [UiFact]
    public void ExistingProfileStillPreviewsAndSavesMp4WithAac()
    {
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, Profile);
        using var clip = new TestClipFixture(twoAudioTracks: true);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(StartMs, EndMs);
        var page = app.OpenAdvancedSave();
        page.WaitForEncoderCheck();
        Assert.Equal("H.264 (CPU)", page.SelectedVideoValue("Encoder"));
        page.Capture("container-mp4-video");
        page.SelectTab("Output");
        Assert.Equal("MP4", page.SelectedVideoValue("ShareType"));
        Assert.False(page.ShowsControl("FileTypes"));
        Assert.Contains("Mix to AAC", page.ShareHint);
        page.Capture("container-mp4-output");
        page.SelectTab("Preview");
        Assert.Equal("Shared test-clip.mp4", page.WaitForText("ShareName"));
        Assert.Contains("Mix to AAC", page.WaitForText("ShareOptions"));
        page.Capture("container-mp4-preview");

        page.Save();
        CheckExport(app, clip, "mp4", "h264", "aac");
    }

    [UiFact]
    public void WebMRejectsAnIncompatibleDefaultAndSavesTheCorrectedVp9Mix()
    {
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, Profile);
        using var clip = new TestClipFixture(twoAudioTracks: true);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(StartMs, EndMs);
        var page = app.OpenAdvancedSave();
        page.WaitForEncoderCheck();
        page.SelectTab("Output");
        Assert.Equal("MP4", page.SelectedVideoValue("ShareType"));
        page.SelectVideoValue("ShareType", "WebM");
        Assert.Contains("Opus", page.ShareHint);
        Assert.Contains("MP4", page.WaitForText("OutputNotice"));
        page.Capture("container-webm-output");

        var original = File.ReadAllText(settings.FilePath);
        page.TrySaveAsDefault();
        var error = page.WaitForText("SaveStatus");
        Assert.Contains("WebM", error);
        Assert.Contains("VP9", error);
        Assert.Equal(original, File.ReadAllText(settings.FilePath));
        page.Capture("container-webm-invalid-default");
        page.SelectTab("Preview");
        Retry.WhileFalse(() => page.WaitForText("PreviewStatus") == error,
            UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
        Assert.False(page.ShowsSaveStatus);
        page.Capture("container-webm-invalid-preview");
        page.SelectTab("Output");
        page.TrySave();
        Retry.WhileFalse(
            () => !OwnedDialogFinder.IsOpen(page.Handle) || page.ShowsSaveStatus,
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true,
            ignoreException: true
        );
        if (!OwnedDialogFinder.IsOpen(page.Handle))
        {
            // Close an unexpected error dialog so a regression cannot block editor shutdown.
            var close = Retry.WhileNull(
                () => app.Window.FindFirstDescendant(f => f.ByAutomationId("CloseButton")),
                UiTiming.Timeout,
                UiTiming.PollInterval,
                throwOnTimeout: false
            ).Result;
            close?.Patterns.Invoke.Pattern.Invoke();
            Assert.Fail("An incompatible encoder must leave the export draft open.");
        }
        Assert.Equal(error, page.WaitForText("SaveStatus"));
        Assert.Equal("WebM", page.SelectedVideoValue("ShareType"));
        Assert.Equal(original, File.ReadAllText(settings.FilePath));
        page.Capture("container-webm-invalid-save");
        page.SelectTab("Video");
        Assert.Equal(error, page.VideoOptions);
        page.Capture("container-webm-invalid-video");
        page.SelectVideoValue("Encoder", "VP9 (CPU)");
        Assert.Contains("-c:v libvpx-vp9", page.VideoOptions);
        Assert.Contains("-cpu-used", page.VideoOptions);
        Assert.Contains("Audio estimate incomplete", page.WaitForText("MainFileEstimate"));
        page.Capture("container-webm-video");
        page.SaveAsDefault();
        page.Cancel();

        var restored = app.OpenAdvancedSave();
        Assert.Equal("VP9 (CPU)", restored.SelectedVideoValue("Encoder"));
        restored.SelectTab("Output");
        Assert.Equal("WebM", restored.SelectedVideoValue("ShareType"));
        restored.SelectTab("Preview");
        Assert.Equal("Shared test-clip.webm", restored.WaitForText("ShareName"));
        Assert.Contains("Mix to Opus", restored.WaitForText("ShareOptions"));
        Assert.Contains("excludes the mix", restored.WaitForText("PreviewNote"));
        restored.Capture("container-webm-preview");
        restored.ShowCommands();
        Assert.Contains("-c:a libopus", restored.WaitForText("Commands"));
        Assert.Equal(clip.ClipPath, Assert.Single(Directory.GetFiles(Path.GetDirectoryName(clip.ClipPath)!)));

        restored.Save();
        CheckExport(app, clip, "webm", "vp9", "opus");
    }

    private static void CheckExport(ClipChopperApp app, TestClipFixture clip, string extension, string video, string audio)
    {
        var directory = Path.GetDirectoryName(clip.ClipPath)!;
        var path = Path.Combine(directory, $"Shared test-clip.{extension}");
        var captured = new HashSet<string>();
        Retry.WhileFalse(() =>
        {
            if (File.Exists(path) && app.Page.SaveButton.IsEnabled)
            {
                return true;
            }

            // Some stages finish between polls. Capture only the controls, without the source folder.
            var label = app.Window.FindFirstDescendant(f => f.ByAutomationId("ExportLabel"))?.Properties.Name.ValueOrDefault;
            var stage = label?.Split(' ')[0];
            if (stage is "Preparing" or "Encoding" or "Finishing" && captured.Add(stage))
            {
                var bounds = app.Window.BoundingRectangle;
                var top = app.Page.SeekSlider.BoundingRectangle.Top - bounds.Top;
                using var capture = WindowCapture.Print(app.Window.Properties.NativeWindowHandle.Value, bounds.Size);
                var controls = Rectangle.FromLTRB(0, top, bounds.Width, bounds.Height);
                ClipChopperApp.SaveRegion(capture, $"container-{extension}-{stage}", controls);
            }
            return false;
        }, TimeSpan.FromSeconds(45), UiTiming.PollInterval, throwOnTimeout: true);

        Assert.Equal(path, Assert.Single(Directory.GetFiles(directory).Except([clip.ClipPath])));
        using var output = Probe(path);
        var streams = output.RootElement.GetProperty("streams").EnumerateArray();
        Assert.Equal([video, audio], streams.Select(stream => stream.GetProperty("codec_name").GetString()));
        AssertAudioTones(path, includeFirstTrack: true);
    }
}
