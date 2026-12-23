using System.Diagnostics;
using System.Text.Json;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FlaUI.Core.Tools;
using Xunit;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.ClipProbe;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.TestClipFixture;

namespace ClipChopper.WinUIApp.UiTests.Tests.Saving;

[Collection("UI")]
public sealed class ShareSaveTests
{
    private readonly TestClipFixture _clip;

    public ShareSaveTests(TestClipFixture clip)
    {
        _clip = clip;
    }

    [UiFact]
    [Trait("Category", "Smoke")]
    public void SaveKeepsTheTrimAndMixesTheMarkedRangeInAShareCopy()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        const int height = 480;
        var profile = new { NamingSettings = new { ShareTemplate = "my clip.share" }, VideoSettings = new { Reencode = true, Encoder = "libx264", Preset = "ultrafast", Height = height } };
        File.WriteAllText(settings.FilePath, JsonSerializer.Serialize(profile));
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(StartMs, EndMs);
        const string previousCopy = "Keep this file";
        var existing = Path.Combine(settings.Path, "my clip.share.mp4");
        File.WriteAllText(existing, previousCopy);

        var trim = Save(app, settings);
        Assert.Equal(previousCopy, File.ReadAllText(existing));
        using var trimmed = Probe(trim);
        var streams = trimmed.RootElement.GetProperty("streams").EnumerateArray();
        Assert.Equal(2, streams.Count(stream => stream.GetProperty("codec_type").GetString() == "audio"));
        var trimVideo = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "video");

        // Stream copy can include two reordered frames past the end mark.
        AssertMarkedDuration(trimVideo, 3 * MainWindowPage.FrameToleranceMs);
        Assert.Equal(FirstVideoPacketHash(clip.ClipPath, StartMs), FirstVideoPacketHash(trim, 0));

        var copyPath = Path.Combine(settings.Path, "my clip.share (1).mp4");
        using var share = Probe(copyPath);
        var compressed = share.RootElement.GetProperty("streams").EnumerateArray();
        var audio = Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "audio");
        Assert.Equal("aac", audio.GetProperty("codec_name").GetString());
        AssertAudioTones(copyPath, includeFirstTrack: true);
        var video = Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "video");
        Assert.Equal("h264", video.GetProperty("codec_name").GetString());
        Assert.Equal(height, video.GetProperty("height").GetInt32());
        Assert.NotEqual(height, trimVideo.GetProperty("height").GetInt32());
        Assert.Equal(trimVideo.GetProperty("avg_frame_rate").GetString(), video.GetProperty("avg_frame_rate").GetString());
        AssertMarkedDuration(video, MainWindowPage.FrameToleranceMs);
    }

    [UiFact]
    public void HevcShareKeepsOnlyTheSelectedToneAndTrimRetainsBothTracks()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        File.WriteAllText(settings.FilePath, """{"VideoSettings":{"Reencode":true,"Encoder":"libx265","Preset":"ultrafast"}}""");
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Audio");
        advanced.SelectOption("Keep only selected tracks...");
        advanced.SelectTrack(index: 1, count: 2);

        var trim = Save(app, settings);
        using var original = Probe(trim);
        var streams = original.RootElement.GetProperty("streams").EnumerateArray();
        Assert.Equal(2, streams.Count(stream => stream.GetProperty("codec_type").GetString() == "audio"));

        var copyPath = Assert.Single(Directory.GetFiles(settings.Path, "Converted_*.mp4"));
        using var share = Probe(copyPath);
        var compressed = share.RootElement.GetProperty("streams").EnumerateArray();
        Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "audio");
        AssertAudioTones(copyPath, includeFirstTrack: false);
        var video = Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "video");
        Assert.Equal("hevc", video.GetProperty("codec_name").GetString());
        Assert.Equal("hvc1", video.GetProperty("codec_tag_string").GetString());
    }

    [UiFact]
    public void MixSelectedCombinesTwoTonesAndKeepsAllThreeSeparateInTheTrim()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true, extension: ".mkv");
        // Put audio before video so the trim changes all three stream indices.
        var reordered = Path.ChangeExtension(clip.ClipPath, ".reordered.mkv");
        var command = new ProcessStartInfo(FFmpegPath)
        {
            ArgumentList =
            {
                "-v", "error", "-i", clip.ClipPath, "-f", "lavfi", "-i", "sine=frequency=1200:duration=10",
                "-map", "0:a", "-map", "1:a", "-map", "0:v", "-c", "copy", "-c:a:2", "aac", reordered,
            },
        };
        var result = MediaTool.Run(command, "three audio tracks", UiTiming.Timeout);
        Assert.True(result.ExitCode == 0, result.Error);
        File.Move(reordered, clip.ClipPath, overwrite: true);

        WriteCpuProfile(settings);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(StartMs, EndMs);
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Audio");
        const string mix = "Mix selected tracks into one";
        Assert.True(advanced.IsOptionSelected(mix));
        Assert.Equal([true, true, true], advanced.SelectedTracks(3));
        advanced.SelectTab("Preview");
        var fullMix = advanced.WaitForText("ShareOptions");
        Assert.Contains("Source audio tracks 1, 2, 3", fullMix);
        advanced.SelectTab("Audio");
        advanced.ToggleAllTracks();
        Assert.Equal([false, false, false], advanced.SelectedTracks(3));
        advanced.SelectTab("Preview");
        Assert.Contains("No audio", advanced.WaitForText("ShareOptions"));
        advanced.SelectTab("Audio");
        advanced.ToggleAllTracks();
        advanced.SelectTab("Preview");
        Assert.Equal(fullMix, advanced.WaitForText("ShareOptions"));
        advanced.SelectTab("Audio");
        advanced.SelectOption("Keep as is");
        advanced.SelectOption(mix);
        Assert.Equal([true, true, true], advanced.SelectedTracks(3));
        advanced.Capture("mix-selected-all");
        advanced.SelectTrack(index: 0, count: 3);
        advanced.AddTrack(index: 2, count: 3);
        Assert.Equal([true, false, true], advanced.SelectedTracks(3));
        advanced.Capture("mix-selected");
        advanced.SelectOption("Keep only selected tracks...");
        advanced.Capture("audio-separate");
        var separate = advanced.SelectedTracks(3);
        advanced.SelectTab("Preview");
        var separatePreview = advanced.WaitForText("ShareOptions");
        Assert.Equal("Trim · MKV", advanced.WaitForText("TrimLabel"));
        Assert.Contains("Source audio tracks 1, 2, 3", advanced.WaitForText("TrimOptions"));
        Assert.Equal("Main file · MP4", advanced.WaitForText("ShareLabel"));
        Assert.Contains("Source audio tracks 1, 3", separatePreview);
        Assert.DoesNotContain("Mix", separatePreview);
        advanced.Capture("preview-separate");
        advanced.SelectTab("Audio");
        advanced.SelectOption("Keep as is");
        advanced.Capture("audio-original");
        Assert.False(advanced.ShowsTracks);
        advanced.SelectTab("Preview");
        Assert.Contains("Source audio tracks 1, 2, 3", advanced.WaitForText("ShareOptions"));
        advanced.SelectTab("Audio");
        advanced.SelectOption(mix);
        advanced.Capture("audio-restored");
        Assert.Equal([true, false, true], separate);
        Assert.Equal(separate, advanced.SelectedTracks(3));
        advanced.SelectTab("Preview");
        Assert.Contains("Source audio tracks 1, 3 · Mix to AAC", advanced.WaitForText("ShareOptions"));
        advanced.Capture("preview-mixed");
        advanced.ShowCommands();
        Assert.Contains("[0:0][0:2]amix=inputs=2", advanced.WaitForText("Commands"));
        advanced.Capture("preview-commands");

        var trim = Save(app, settings, "selected.mkv");
        using var original = Probe(trim);
        var streams = original.RootElement.GetProperty("streams").EnumerateArray();
        Assert.Equal(3, streams.Count(stream => stream.GetProperty("codec_type").GetString() == "audio"));
        AssertAudioTones(trim, 0, 440);
        AssertAudioTones(trim, 1, 880);
        AssertAudioTones(trim, 2, 1200);

        var copyPath = Assert.Single(Directory.GetFiles(settings.Path, "Converted_*.mp4"));
        using var share = Probe(copyPath);
        var compressed = share.RootElement.GetProperty("streams").EnumerateArray();
        var audio = Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "audio");
        Assert.Equal("aac", audio.GetProperty("codec_name").GetString());
        AssertAudioTones(copyPath, 0, 440, 1200);
    }

    [UiTheory]
    [InlineData("Keep only selected tracks...", false)]
    [InlineData("Mix selected tracks into one", true)]
    public void RestartAppliesTheModeWithoutReusingTrackNumbers(string selected, bool mix)
    {
        using var settings = new TestSettingsFolder();
        WriteCpuProfile(settings);
        using (var app = _clip.OpenInAppWithSettings(settings.Path))
        {
            var advanced = app.OpenAdvancedSave();
            advanced.SelectTab("Audio");
            advanced.SelectOption(selected);
            advanced.ToggleAllTracks();
            Assert.Equal([false], advanced.SelectedTracks(1));
            advanced.SaveAsDefault();
            Assert.True(app.CloseMainWindow());
        }

        using var restarted = _clip.OpenInAppWithSettings(settings.Path);
        var restored = restarted.OpenAdvancedSave();
        restored.SelectTab("Audio");
        Assert.True(restored.IsOptionSelected(selected));
        Assert.Equal([true], restored.SelectedTracks(1));
        restored.Close();

        var trim = Save(restarted, settings);
        using var share = Probe(Assert.Single(Directory.GetFiles(settings.Path, "Converted_*.mp4")));
        var streams = share.RootElement.GetProperty("streams").EnumerateArray();
        Assert.Equal(mix, streams.Any(stream => stream.GetProperty("codec_type").GetString() == "audio"));
    }

    [UiFact]
    public void KeepAudioAsIsWritesBothTracksToTheShareCopy()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        File.WriteAllText(settings.FilePath, """
            {"AudioSettings":{"Mode":"Copy"},"VideoSettings":{"Reencode":true,"Encoder":"libx264","Preset":"ultrafast"}}
            """);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Audio");
        Assert.True(advanced.IsOptionSelected("Keep as is"));
        Assert.False(advanced.ShowsTracks);
        advanced.SelectOption("Keep only selected tracks...");
        Assert.Equal([true, true], advanced.SelectedTracks(2));
        advanced.SelectTrack(index: 1, count: 2);
        advanced.SelectOption("Keep as is");
        Assert.False(advanced.ShowsTracks);

        var trim = Save(app, settings);
        using var share = Probe(Assert.Single(Directory.GetFiles(settings.Path, "Converted_*.mp4")));
        var streams = share.RootElement.GetProperty("streams").EnumerateArray();
        Assert.Equal(2, streams.Count(stream => stream.GetProperty("codec_type").GetString() == "audio"));
    }

    [UiFact]
    public void SingleTrackMkvProducesOneAacTrackInTheShareCopy()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: false, extension: ".mkv");
        WriteCpuProfile(settings);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var trim = Save(app, settings, "clip.mkv");
        using var share = Probe(Assert.Single(Directory.GetFiles(settings.Path, "Converted_*.mp4")));
        var streams = share.RootElement.GetProperty("streams").EnumerateArray();
        var audio = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "audio");
        Assert.Equal("aac", audio.GetProperty("codec_name").GetString());
    }

    [UiFact]
    public void LegacyTwoFileProfileStartsTheMp4AtTheMarkEvenWhenTheTrimStartsEarlier()
    {
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, """
            {
              "VideoSettings": { "Reencode": true, "Encoder": "libx264", "Preset": "ultrafast" },
              "ShareSettings": { "SeparateFile": true, "UseTrimmedFile": true }
            }
            """);
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Output");
        advanced.SelectVideoValue("FileTypes", "MKV");
        Assert.Contains("marked frame", advanced.ShareHint);

        // The MKV trim starts at the preceding keyframe, half a second before this mark.
        const int offset = 500;
        app.Page.MarkRange(StartMs + offset, EndMs);
        var trim = Save(app, settings, "clip.mkv");
        using var copy = Probe(Assert.Single(Directory.GetFiles(settings.Path, "Converted_*.mp4")));
        var streams = copy.RootElement.GetProperty("streams").EnumerateArray();
        var video = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "video");
        AssertMarkedDuration(video, 4 * MainWindowPage.FrameToleranceMs, StartMs + offset);
    }

    [UiFact]
    public void ShareKeepsTheSelectedSourceTrackWhenTheTrimReordersStreams()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true, extension: ".mkv");
        // Put both audio tracks before the video. The editor maps the video first in the trim.
        var reordered = Path.ChangeExtension(clip.ClipPath, ".reordered.mkv");
        var command = new ProcessStartInfo(FFmpegPath)
        {
            ArgumentList = { "-v", "error", "-i", clip.ClipPath, "-map", "0:a", "-map", "0:v", "-c", "copy", reordered },
        };
        var result = MediaTool.Run(command, "stream remux", UiTiming.Timeout);
        Assert.True(result.ExitCode == 0, result.Error);
        File.Move(reordered, clip.ClipPath, overwrite: true);
        File.WriteAllText(settings.FilePath, """
            {
              "VideoSettings": { "Reencode": true, "Encoder": "libx264", "Preset": "ultrafast" },
              "ShareSettings": { "UseTrimmedFile": true }
            }
            """);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Audio");
        advanced.SelectOption("Keep only selected tracks...");
        advanced.SelectTrack(index: 1, count: 2);

        var trim = Save(app, settings, "selected.mkv");
        AssertAudioTones(Assert.Single(Directory.GetFiles(settings.Path, "Converted_*.mp4")), includeFirstTrack: false);
    }

    [UiFact]
    public void CompressedOnlyUsesTheOriginalMarksAfterRestartAndHonorsSaveAs()
    {
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, """
            {"UserSettings":{"Saving":{"SaveHistoryEnabled":true}},"VideoSettings":{"Reencode":true,"Encoder":"libx264","Preset":"ultrafast"}}
            """);
        using (var app = _clip.OpenInAppWithSettings(settings.Path))
        {
            var advanced = app.OpenAdvancedSave();
            advanced.SelectTab("Output");
            advanced.SelectVideoValue("FileTypes", "WebM");
            advanced.ToggleSeparateFile();
            advanced.SaveAsDefault();
            Assert.True(app.CloseMainWindow());
        }

        using var restarted = _clip.OpenInAppWithSettings(settings.Path);
        const int betweenKeyframes = StartMs + 500;
        restarted.Page.MarkRange(betweenKeyframes, EndMs);
        var path = Save(restarted, settings, "only.mp4");
        var entry = Assert.Single(SavedOutput.Read(settings.Path));
        Assert.Equal(path, entry.Output);
        Assert.Equal("share", entry.Kind);
        Assert.InRange(Math.Abs(entry.Start.TotalMilliseconds - betweenKeyframes), 0, MainWindowPage.FrameToleranceMs);
        Assert.Equal(path, Assert.Single(Directory.GetFiles(settings.Path).Except([settings.FilePath, SavedOutput.HistoryPath(settings.Path)])));
        using var output = Probe(path);
        var streams = output.RootElement.GetProperty("streams").EnumerateArray();
        var video = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "video");
        AssertMarkedDuration(video, MainWindowPage.FrameToleranceMs, betweenKeyframes);
    }

    [UiFact]
    public void PickedTrimFormatCanEliminateAnInvalidMainName()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(StartMs, EndMs);
        var page = app.OpenAdvancedSave();
        page.SelectTab("Audio");
        page.SelectOption("Keep only selected tracks...");
        page.SelectTab("Output");
        page.SelectVideoValue("ShareStem", "CON");
        page.ToggleSeparateFile();
        page.SelectVideoValue("FileTypes", "MKV");
        Assert.False(page.CanPreview);

        var path = Path.Combine(settings.Path, "picked.mp4");
        var picker = app.OpenPicker(PickerButton.SaveClip);
        picker.ChooseFileType(".mp4");
        picker.SaveAs(path);
        Retry.WhileFalse(() => File.Exists(path) && app.Page.SaveButton.IsEnabled,
            UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
        Assert.Equal(path, Assert.Single(Directory.GetFiles(settings.Path, "*.mp4")));
        using var media = Probe(path);
        Assert.Equal(3, media.RootElement.GetProperty("streams").GetArrayLength());
    }

    [UiFact]
    public void OutputCountFollowsCopiedTracksAndContainerChanges()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(StartMs, EndMs);
        var page = app.OpenAdvancedSave();
        page.SelectTab("Audio");
        page.SelectOption("Keep only selected tracks...");
        page.SelectTab("Output");
        page.SelectVideoValue("ShareStem", "CON");
        Assert.False(page.CanPreview);
        page.ToggleSeparateFile();

        Assert.Contains("Only the trim", page.WaitForText("OutputNotice"));
        Assert.Equal("Save trim", page.WaitForText("SaveOnce"));
        Assert.True(page.CanPreview);
        Assert.False(page.HasControl("ShareStem"));
        page.Capture("output-duplicate");
        var picked = Path.Combine(settings.Path, "edited.mkv");
        var picker = app.OpenPicker(PickerButton.SaveClip);
        picker.ChooseFileType(".mkv");
        picker.SaveAs(picked);
        Assert.Contains("main file name", page.WaitForText("SaveStatus"));
        Assert.False(File.Exists(picked));
        page.Capture("output-picker-format");
        page.SelectTab("Preview");
        Assert.NotEmpty(page.WaitForText("TrimName"));
        Assert.False(page.ShowsControl("ShareName"));

        page.SelectTab("Output");
        page.SelectVideoValue("FileTypes", "MKV");
        Assert.Equal("Save 2 files", page.WaitForText("SaveOnce"));
        Assert.False(page.ShowsControl("OutputNotice"));
        Assert.False(page.CanPreview);
        Assert.Equal("CON", page.SelectedVideoValue("ShareStem"));
        page.SelectVideoValue("ShareStem", "Round");
        Assert.True(page.CanPreview);
        page.Capture("output-distinct");
        page.SelectVideoValue("FileTypes", "WebM");
        Assert.Contains("MKV", page.WaitForText("OutputNotice"));
        Assert.Equal("Save", page.WaitForText("SaveOnce"));
        page.Capture("output-format");
        page.SelectVideoValue("FileTypes", "Same as source");
        page.SelectTab("Audio");
        page.SelectTrack(index: 1, count: 2);
        page.SelectTab("Output");
        Assert.Equal("Save 2 files", page.WaitForText("SaveOnce"));
        page.ToggleSeparateFile();
        Assert.Equal("Save", page.WaitForText("SaveOnce"));
        Assert.False(page.ShowsControl("OutputNotice"));
    }

    [UiFact]
    public void CropKeepsTheOutputChoiceAndAllowsBothFiles()
    {
        using var settings = new TestSettingsFolder();
        WriteCpuProfile(settings);
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Output");
        advanced.Capture("output-pair");
        advanced.ToggleSeparateFile();
        Assert.False(advanced.ShowsControl("FileTypes"));

        app.Page.CropButton.Patterns.Toggle.Pattern.Toggle();
        Assert.False(advanced.ShowsControl("FileTypes"));
        Assert.Contains("Crop and encode", advanced.ShareHint);

        advanced.ToggleSeparateFile();
        Assert.True(advanced.ShowsControl("FileTypes"));
        Assert.Contains("Crop and encode", advanced.ShareHint);
        Assert.Contains("Crop and encode with H.264 (NVIDIA)", advanced.TrimHint);
        advanced.Capture("output-pair-crop");
        Assert.Contains("640 × 360", advanced.TrimHint);
        Assert.Contains("640 × 360", advanced.ShareHint);
        advanced.ToggleSeparateFile();
        app.Page.CropButton.Patterns.Toggle.Pattern.Toggle();
        Assert.False(advanced.ShowsControl("FileTypes"));
        Assert.DoesNotContain("Crop", advanced.ShareHint);
    }

    [UiFact]
    public void CropUpdatesVideoOptionsWithoutReplacingTheProfile()
    {
        using var settings = new TestSettingsFolder();
        WriteCpuProfile(settings);
        using var clip = new TestClipFixture(twoAudioTracks: false);
        var portrait = clip.CreatePortraitCopy(Path.GetDirectoryName(clip.ClipPath)!);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var advanced = app.OpenAdvancedSave();
        app.Page.CropButton.Patterns.Toggle.Pattern.Toggle();
        advanced.SelectTab("Video");
        advanced.Capture("crop-encode");
        const string filter = "crop=640:360:0:0:exact=1";
        Assert.Contains(filter, advanced.WaitForText("VideoOptions"));
        advanced.SelectOption("Crop with H.264 (NVIDIA)");
        advanced.Capture("crop-default");
        var cropped = advanced.WaitForText("VideoOptions");
        Assert.Contains(filter, cropped);
        Assert.Contains("-c:v h264_nvenc", cropped);
        advanced.SelectTab("Output");
        advanced.Capture("crop-trim");
        Assert.False(advanced.ShowsControl("SeparateFile"));
        advanced.SelectTab("Video");
        app.Page.SelectFile(Path.GetFileName(portrait));
        Retry.WhileFalse(
            () => advanced.VideoOptions.Contains("crop=360:640:0:0:exact=1"),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        );
        advanced.Capture("crop-portrait");
        app.Page.CropButton.Patterns.Toggle.Pattern.Toggle();
        Assert.Equal("-c:v copy", advanced.WaitForText("VideoOptions"));
        advanced.SelectOption("Re-encode (slower)...");
        var restored = advanced.WaitForText("VideoOptions");
        Assert.Contains("-c:v libx264", restored);
        Assert.DoesNotContain("crop=", restored);
    }

    [UiTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void KeepAsIsWritesOnlyTheTrim(bool separate)
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        WriteCpuProfile(settings);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var advanced = app.OpenAdvancedSave();
        if (!separate)
        {
            advanced.SelectTab("Output");
            advanced.ToggleSeparateFile();
            advanced.SelectTab("Video");
        }
        advanced.SelectOption("Keep as is (faster)");
        advanced.SelectTab("Output");
        Assert.Contains("Copy video", advanced.TrimHint);
        app.Page.CropButton.Patterns.Toggle.Pattern.Toggle();
        Assert.Contains("Crop and encode", advanced.TrimHint);
        Assert.False(advanced.ShowsControl("SeparateFile"));
        app.Page.CropButton.Patterns.Toggle.Pattern.Toggle();
        Assert.Contains("Copy video", advanced.TrimHint);

        var trim = Save(app, settings);
        Assert.Equal(trim, Assert.Single(Directory.GetFiles(settings.Path, "*.mp4")));
        using var output = Probe(trim);
        var streams = output.RootElement.GetProperty("streams").EnumerateArray();
        Assert.Equal(2, streams.Count(stream => stream.GetProperty("codec_type").GetString() == "audio"));
    }

    [UiTheory]
    [InlineData("Keep only selected tracks...", false)]
    [InlineData("Keep only selected tracks...", true)]
    [InlineData("Mix selected tracks into one", false)]
    public void CopiedVideoUsesTheChosenAudio(string mode, bool mute)
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(StartMs, EndMs);
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Audio");
        Assert.True(advanced.IsOptionSelected("Keep as is"));
        Assert.False(advanced.ShowsTracks);
        advanced.SelectOption(mode);
        if (mute)
        {
            advanced.ToggleAllTracks();
        }
        else if (mode == "Keep only selected tracks...")
        {
            advanced.SelectTrack(index: 1, count: 2);
        }

        advanced.SelectTab("Output");
        Assert.False(advanced.ShowsControl("FileTypes"));
        Assert.Contains("Copy video", advanced.ShareHint);
        var mix = mode == "Mix selected tracks into one";
        Assert.Contains(mute ? "No audio" : mix ? "Mix to AAC" : "Keep selected audio tracks", advanced.ShareHint);
        advanced.Capture(mute ? "output-muted" : mix ? "output-mix" : "output-selected");

        advanced.SelectTab("Preview");
        var options = advanced.WaitForText("ShareOptions");
        Assert.Contains("Copy video", options);
        Assert.Contains(mute ? "No audio" : mix ? "Mix to AAC" : "Source audio track 2", options);
        var path = Save(app, settings);

        Assert.Equal(path, Assert.Single(Directory.GetFiles(settings.Path, "*.mp4")));
        Assert.Equal(FirstVideoPacketHash(clip.ClipPath, StartMs), FirstVideoPacketHash(path, 0));
        using var output = Probe(path);
        Assert.Equal(mute ? 1 : 2, output.RootElement.GetProperty("streams").GetArrayLength());
        if (!mute)
        {
            AssertAudioTones(path, 0, mode == "Mix selected tracks into one" ? [440, 880] : [880]);
        }
    }

    [UiFact]
    public void CopiedVideoDefaultOmitsTrackNumbersAndSilentSourcesHideTheList()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        using (var app = clip.OpenInAppWithSettings(settings.Path))
        {
            var advanced = app.OpenAdvancedSave();
            advanced.SelectTab("Audio");
            advanced.SelectOption("Keep only selected tracks...");
            advanced.SelectTrack(index: 1, count: 2);
            advanced.SaveAsDefault();
            Assert.True(app.CloseMainWindow());
        }

        string silent;
        using (var restarted = clip.OpenInAppWithSettings(settings.Path))
        {
            silent = Save(restarted, settings);
            using var output = Probe(silent);
            Assert.Equal(1, output.RootElement.GetProperty("streams").GetArrayLength());
            Assert.True(restarted.CloseMainWindow());
        }

        using var player = clip.OpenInAppWithSettings(settings.Path, false, new AppLaunchOptions { OpenFile = silent });
        player.Page.WaitUntilOpened(UiTiming.Timeout);
        var page = player.OpenAdvancedSave();
        page.SelectTab("Audio");
        Assert.False(page.ShowsTracks);
        Assert.False(page.HasControl("MixTracks"));
        Assert.Contains("no audio tracks", page.WaitForText("AudioNote"));
        Assert.True(page.HasControl("CopyTracks"));
        page.SelectOption("Keep as is");
        page.SelectTab("Preview");
        Assert.Equal($"Trimmed {Path.GetFileName(silent)}", page.WaitForText("TrimName"));
        Assert.Contains("No audio", page.WaitForText("TrimOptions"));
    }

    private static void WriteCpuProfile(TestSettingsFolder settings)
    {
        File.WriteAllText(settings.FilePath, """{"VideoSettings":{"Reencode":true,"Encoder":"libx264","Preset":"ultrafast"}}""");
    }

    private static string Save(ClipChopperApp app, TestSettingsFolder settings) =>
        Save(app, settings, "my clip.mp4");

    private static string Save(ClipChopperApp app, TestSettingsFolder settings, string fileName)
    {
        var trim = Path.Combine(settings.Path, fileName);
        app.OpenPicker(PickerButton.SaveClip).SaveAs(trim);
        Retry.WhileFalse(
            () => File.Exists(trim) && new FileInfo(trim).Length > 0 && app.Page.SaveButton.IsEnabled,
            TimeSpan.FromSeconds(30),
            UiTiming.PollInterval,
            throwOnTimeout: true
        );
        return trim;
    }
}
