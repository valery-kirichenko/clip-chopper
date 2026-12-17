using System.Text.Json;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FlaUI.Core.Tools;
using Xunit;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.ClipProbe;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.TestClipFixture;

namespace ClipChopper.WinUIApp.UiTests.Tests;

[Collection("UI")]
public sealed class QuickSaveTests
{
    public QuickSaveTests()
    {
    }

    [UiFact]
    public void SaveKeepsTheMarkedTrimAndShareBesideTheSourceWithoutReplacingAnEarlierClip()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        File.WriteAllText(settings.FilePath, """{"VideoSettings":{"Reencode":true,"Encoder":"libx264","Preset":"ultrafast"}}""");
        var existing = clip.CopyClipAs($"Trimmed {clip.FileName}");
        var source = File.ReadAllBytes(clip.ClipPath);
        var trim = Path.ChangeExtension(existing, null) + " (1).mp4";
        var copy = Path.ChangeExtension(trim, ".share.mp4");
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(StartMs, EndMs);

        SaveAndWait(app, copy);

        Assert.Equal(source, File.ReadAllBytes(clip.ClipPath));
        Assert.Equal(source, File.ReadAllBytes(existing));
        using var trimmed = Probe(trim);
        var streams = trimmed.RootElement.GetProperty("streams").EnumerateArray();
        var video = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "video");
        AssertMarkedDuration(video, 3 * MainWindowPage.FrameToleranceMs);
        Assert.Equal(FirstVideoPacketHash(clip.ClipPath, StartMs), FirstVideoPacketHash(trim, 0));
        Assert.Equal(2, streams.Count(stream => stream.GetProperty("codec_type").GetString() == "audio"));
        AssertAudioTones(copy, includeFirstTrack: true);
    }

    [UiTheory]
    [InlineData(".mp4")]
    [InlineData(".mkv")]
    [InlineData(".mov")]
    public void MovWithTimecodeKeepsVideoAndBothAudioTracks(string extension)
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(FFmpegPath, twoAudioTracks: true, extension: ".mov", cameraData: true);
        using var source = Probe(clip.ClipPath);
        var input = source.RootElement.GetProperty("streams").EnumerateArray();
        Assert.Contains(input, stream => stream.GetProperty("codec_tag_string").GetString() == "tmcd");
        Assert.Contains(input, stream => stream.GetProperty("codec_tag_string").GetString() == "gpmd");
        var options = new { UserSettings = new { OutputExtension = extension }, VideoSettings = new { Reencode = false } };
        File.WriteAllText(settings.FilePath, JsonSerializer.Serialize(options));
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(StartMs, EndMs);
        var directory = Path.GetDirectoryName(clip.ClipPath) ?? throw new InvalidOperationException("Missing source folder.");
        var trim = Path.Combine(directory, Path.ChangeExtension($"Trimmed {clip.FileName}", extension));

        SaveAndWait(app, trim);

        using var output = Probe(trim);
        var streams = output.RootElement.GetProperty("streams").EnumerateArray();
        var video = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "video");
        Assert.Equal("h264", video.GetProperty("codec_name").GetString());
        var audio = streams.Where(stream => stream.GetProperty("codec_type").GetString() == "audio").ToArray();
        Assert.Equal(2, audio.Length);
        Assert.All(audio, track => Assert.Equal("aac", track.GetProperty("codec_name").GetString()));
        if (extension != ".mkv")
        {
            Assert.Contains(streams, stream => stream.GetProperty("codec_tag_string").GetString() == "tmcd");
            Assert.Contains(streams, stream => stream.GetProperty("codec_tag_string").GetString() == "gpmd");
        }
        else
        {
            Assert.DoesNotContain(streams, stream => stream.GetProperty("codec_type").GetString() == "data");
        }
    }

    [UiFact]
    public void OutputFolderSurvivesRestartAndCanReturnToTheSource()
    {
        using var settings = new TestSettingsFolder();
        using var folder = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: false);
        File.WriteAllText(settings.FilePath, """{"VideoSettings":{"Reencode":false}}""");
        var name = Path.ChangeExtension($"Trimmed {clip.FileName}", ".mkv");
        using (var app = clip.OpenInAppWithSettings(settings.Path))
        {
            var output = app.OpenAdvancedSave();
            output.SelectTab("Output");
            output.SelectOption("MKV");
            app.OpenOutputFolderPicker(output).SelectFolder(folder.Path);
            Retry.WhileFalse(() => output.HasControl("UseSourceFolder"), UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
            Assert.True(app.CloseMainWindow());
        }

        using var restarted = clip.OpenInAppWithSettings(settings.Path);
        var custom = Path.Combine(folder.Path, name);
        SaveAndWait(restarted, custom);
        Assert.Equal(custom, Assert.Single(Directory.GetFiles(folder.Path)));

        var advanced = restarted.OpenAdvancedSave();
        advanced.SelectTab("Output");
        advanced.UseSourceFolder();
        advanced.Close();
        var saved = new SettingsFile(settings.Path).Load().UserSettings;
        Assert.Null(saved.OutputFolder);
        Assert.Equal(Path.GetExtension(name), saved.OutputExtension?.Suffix);
        var source = Path.GetDirectoryName(clip.ClipPath) ?? throw new InvalidOperationException("Missing source folder.");
        SaveAndWait(restarted, Path.Combine(source, name));
        Assert.Equal(custom, Assert.Single(Directory.GetFiles(folder.Path)));
    }

    [UiFact]
    public void CompressedOnlySkipsAnIncompatibleTrimAndPreservesAnEarlierCopy()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        File.WriteAllText(settings.FilePath, """
            {
              "VideoSettings": { "Reencode": true, "Encoder": "libx264", "Preset": "ultrafast", "Height": 480 },
              "UserSettings": { "OutputExtension": ".webm" },
              "ShareSettings": { "SeparateFile": false, "UseTrimmedFile": true }
            }
            """);
        var earlier = clip.CopyClipAs(Path.ChangeExtension(clip.FileName, ".share.mp4"));
        var next = Path.ChangeExtension(earlier, null) + " (1).mp4";
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(StartMs, EndMs);

        SaveAndWait(app, next);

        Assert.Equal(File.ReadAllBytes(clip.ClipPath), File.ReadAllBytes(earlier));
        var folder = Path.GetDirectoryName(clip.ClipPath) ?? throw new InvalidOperationException("Missing source folder.");
        Assert.Equal(next, Assert.Single(Directory.GetFiles(folder).Except([clip.ClipPath, earlier])));
        using var media = Probe(next);
        var streams = media.RootElement.GetProperty("streams").EnumerateArray();
        var video = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "video");
        Assert.Equal(480, video.GetProperty("height").GetInt32());
        AssertMarkedDuration(video, MainWindowPage.FrameToleranceMs);
        AssertAudioTones(next, includeFirstTrack: true);
    }

    private static void SaveAndWait(ClipChopperApp app, string output)
    {
        app.Page.SaveButton.Patterns.Invoke.Pattern.Invoke();
        Retry.WhileFalse(
            () => File.Exists(output) && app.Page.SaveButton.IsEnabled,
            TimeSpan.FromSeconds(30),
            UiTiming.PollInterval,
            throwOnTimeout: true
        );
    }
}
