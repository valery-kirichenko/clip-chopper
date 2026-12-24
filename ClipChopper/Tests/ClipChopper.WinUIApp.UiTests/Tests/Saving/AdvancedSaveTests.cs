using System.Drawing;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FlaUI.Core.Tools;
using Xunit;
using Screen = System.Windows.Forms.Screen;

namespace ClipChopper.WinUIApp.UiTests.Tests.Saving;

[Collection("UI")]
public sealed class AdvancedSaveTests
{
    private const string TwoFileProfile = """
        {
          "VideoSettings":{"Reencode":true,"Encoder":"libx264","Preset":"ultrafast","BitrateKbps":2500},
          "ShareSettings":{"SeparateFile":true},
          "NamingSettings":{"TrimTemplate":"Cut <FILENAME>","ShareTemplate":"Send <FILENAME>"}
        }
        """;

    private readonly TestClipFixture _clip;

    public AdvancedSaveTests(TestClipFixture clip)
    {
        _clip = clip;
    }

    [UiFact]
    public void CentersNewWindowsOnTheCurrentEditorDisplay()
    {
        using var app = _clip.OpenInApp();
        foreach (var screen in Screen.AllScreens.OrderBy(screen => screen.Primary))
        {
            MoveEditor(app, screen);
            var advanced = app.OpenAdvancedSave();
            AssertCentered(app, advanced, screen.WorkingArea);
            advanced.Close();
        }
    }

    [UiFact]
    public void MovesTheOpenWindowOnlyWhenTheEditorChangesDisplays()
    {
        using var app = _clip.OpenInApp();
        var advanced = app.OpenAdvancedSave();
        var original = Screen.FromRectangle(app.Window.BoundingRectangle);
        var area = original.WorkingArea;
        var manual = advanced.MoveTo(area.Location);

        Assert.Equal(advanced.Handle, app.OpenAdvancedSave().Handle);
        Assert.Equal(manual, advanced.Bounds);

        foreach (var screen in Screen.AllScreens.Where(screen => !screen.Equals(original)))
        {
            MoveEditor(app, screen);
            Assert.Equal(advanced.Handle, app.OpenAdvancedSave().Handle);
            AssertCentered(app, advanced, screen.WorkingArea);

            advanced.Minimize();
            MoveEditor(app, original);
            Assert.Equal(advanced.Handle, app.OpenAdvancedSave().Handle);
            AssertCentered(app, advanced, area);
        }
    }

    [UiFact]
    public void RestoresTheMinimizedWindowAtItsManualPosition()
    {
        using var app = _clip.OpenInApp();
        var advanced = app.OpenAdvancedSave();
        var area = Screen.FromRectangle(app.Window.BoundingRectangle).WorkingArea;
        var manual = advanced.MoveTo(area.Location);
        advanced.Minimize();

        Assert.Equal(advanced.Handle, app.OpenAdvancedSave().Handle);
        AssertBounds(advanced, manual);
    }

    [UiFact]
    public void EditedNamesSurviveTemplateChangesUntilReset()
    {
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, TwoFileProfile);
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        var saving = app.OpenSettings();
        saving.Select("SavingTab");
        var page = app.OpenAdvancedSave(saving);
        page.SelectTab("Output");
        page.SelectVideoValue("TrimStem", "One time");
        saving.ShowNames();
        saving.SetTemplate("TrimTemplate", "New trim");
        saving.SetTemplate("ShareTemplate", "New copy");
        saving.Invoke("SaveNames");

        Retry.WhileFalse(() => page.SelectedVideoValue("ShareStem") == "New copy",
            UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
        Assert.Equal("One time", page.SelectedVideoValue("TrimStem"));
        page.ResetTrimName();
        Assert.Equal("New trim", page.SelectedVideoValue("TrimStem"));
    }

    [UiFact]
    public void EditedNamesFollowTheActiveOutputsAndResetOnSourceChange()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        var directory = Path.GetDirectoryName(clip.ClipPath)!;
        File.Copy(clip.ClipPath, Path.Combine(directory, "next.mp4"));
        File.WriteAllText(settings.FilePath, TwoFileProfile);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(TestClipFixture.StartMs, TestClipFixture.EndMs);
        var page = app.OpenAdvancedSave();
        page.SelectTab("Output");
        Assert.Equal("Cut test-clip", page.SelectedVideoValue("TrimStem"));
        page.SelectVideoValue("ShareStem", "Final round");
        page.SelectVideoValue("TrimStem", "CON");
        Assert.Contains("Windows", page.WaitForText("TrimNameError"));
        Assert.False(page.CanPreview);
        Assert.False(page.HasControl("SaveOnce"));
        page.Capture("output-invalid");

        page.ToggleSeparateFile();
        Assert.True(page.CanPreview);
        Assert.True(page.HasControl("SaveOnce"));
        page.ToggleSeparateFile();
        Assert.False(page.CanPreview);
        page.ResetTrimName();
        Assert.Equal("Cut test-clip", page.SelectedVideoValue("TrimStem"));
        Assert.Equal("Final round", page.SelectedVideoValue("ShareStem"));
        page.SelectVideoValue("TrimStem", "Full match");
        page.Capture("output-edited");
        page.SelectTab("Preview");
        Assert.Equal("Full match.mp4", page.WaitForText("TrimName"));
        Assert.Equal("Final round.mp4", page.WaitForText("ShareName"));

        page.SelectTab("Output");
        app.Page.SelectFile("next.mp4");
        Retry.WhileFalse(() => page.SelectedVideoValue("ShareStem") == "Send next",
            UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
        Assert.Equal("Cut next", page.SelectedVideoValue("TrimStem"));
    }

    [UiFact]
    public void ReusesOneWindowWhileTheEditorStaysAvailable()
    {
        using var app = _clip.OpenInApp();
        var advanced = app.OpenAdvancedSave();

        const string videoHeading = "Video quality";
        const string audioHeading = "Audio tracks";
        Assert.True(advanced.ShowsOnlyHeading(videoHeading, audioHeading));
        Assert.True(advanced.HasSaveButton);

        advanced.SelectTab("Audio");
        Assert.True(advanced.ShowsOnlyHeading(audioHeading, videoHeading));

        advanced.SelectTab("Output");
        Assert.Equal("Same as source", advanced.SelectedVideoValue("FileTypes"));
        Assert.True(advanced.ShowsOnlyHeading("Output files", audioHeading));
        advanced.Capture("quick-save-output");
        Assert.Contains("Copy video", advanced.TrimHint);
        Assert.False(advanced.ShowsControl("ShareType"));
        Assert.False(advanced.ShowsControl("SeparateFile"));
        Assert.True(advanced.HasSaveButton);

        app.Page.SeekTo(TestClipFixture.StartMs);
        app.Page.MarkStart(TestClipFixture.StartMs);
        var reopened = app.OpenAdvancedSave();

        Assert.Equal(advanced.Handle, reopened.Handle);
        Assert.True(app.CloseMainWindow(), "Closing the main window must exit the app.");
    }

    [UiFact]
    public void ChangingTheStartMarkWhilePickingRejectsTheOldSaveRequest()
    {
        using var settings = new TestSettingsFolder();
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(TestClipFixture.StartMs, TestClipFixture.EndMs);
        const int newStart = 4000;
        app.Page.SeekTo(newStart);
        var page = app.OpenAdvancedSave();
        var picker = app.OpenPicker(PickerButton.SaveClip);
        try
        {
            app.Page.MarkStart(newStart);
        }
        catch
        {
            picker.Cancel();
            throw;
        }
        var path = Path.Combine(settings.Path, "stale.mp4");
        picker.SaveAs(path);
        Retry.WhileFalse(() => app.Page.SaveButton.IsEnabled, UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
        Assert.False(File.Exists(path));
        Assert.Equal(page.Handle, app.OpenAdvancedSave().Handle);
        page.SelectTab("Preview");
        var start = TimeSpan.FromMilliseconds(Assert.IsType<MarkedRange>(app.Page.ReadRange()).StartMs);
        Assert.StartsWith($"{start:g} – ", page.WaitForText("PreviewRange"));
    }

    [UiFact]
    public void TargetSizeChecksThePickedFormatBeforeClosingTheDraft()
    {
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, TwoFileProfile);
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(TestClipFixture.StartMs, TestClipFixture.EndMs);
        var page = app.OpenAdvancedSave();
        page.SelectVideoValue("RateMode", "Target size");
        page.SelectVideoValue("TargetMegabytes", "0.083");
        page.SelectTab("Output");
        page.ToggleSeparateFile();
        page.SelectVideoValue("ShareType", "WebM");
        Assert.False(page.CanPreview);

        // The size fits MP4 but falls below the MKV minimum for a five-second mix.
        var picker = app.OpenPicker(PickerButton.SaveClip);
        picker.ChooseFileType(".mkv");
        picker.SaveAs(Path.Combine(settings.Path, "small.mkv"));
        Assert.Contains($"{0.083119m} MB", page.WaitForText("SaveStatus"));
        Assert.Empty(Directory.GetFiles(settings.Path, "*.mkv"));
        page.Capture("target-picked");
        page.SelectTab("Video");
        Assert.Equal("0.083", page.SelectedVideoValue("TargetMegabytes"));
        page.SelectVideoValue("TargetMegabytes", "0.5");
        Assert.Contains("WebM", page.WaitForText("TargetError"));
        page.Capture("target-incompatible");
        var path = Path.Combine(settings.Path, "picked.mp4");
        picker = app.OpenPicker(PickerButton.SaveClip);
        picker.ChooseFileType(".mp4");
        picker.SaveAs(path);
        Retry.WhileFalse(
            () => File.Exists(path) && app.Page.SaveButton.IsEnabled,
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        );
        Assert.Equal(path, Assert.Single(Directory.GetFiles(settings.Path, "*.mp4")));
    }

    [UiFact]
    public void TargetSizeTracksTheMarksAndRestoresTheManualProfile()
    {
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, TwoFileProfile);
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(TestClipFixture.StartMs, TestClipFixture.EndMs);
        var page = app.OpenAdvancedSave();
        page.SelectVideoValue("Resolution", "480");
        page.SelectVideoValue("FrameRate", "24");
        page.SelectVideoValue("RateMode", "Target size");
        Assert.Empty(page.SelectedVideoValue("TargetMegabytes"));
        Assert.False(page.CanPreview);
        Assert.False(page.HasControl("SaveOnce"));
        page.Capture("target-empty");

        page.SelectVideoValue("TargetMegabytes", "0.001");
        Assert.Contains($"{0.082271m} MB", page.WaitForText("TargetError"));
        Assert.False(page.CanPreview);
        page.Capture("target-minimum");

        page.SelectVideoValue("TargetMegabytes", "0.5");
        Assert.True(page.CanPreview);
        Assert.True(page.HasControl("SaveOnce"));
        Assert.False(page.HasControl("SaveDefault"));
        Assert.Contains("-b:v 656k", page.VideoOptions);
        page.Capture("target-valid");
        app.Page.SeekTo(5000);
        app.Page.MarkStart(5000);
        Retry.WhileFalse(
            () => page.VideoOptions.Contains("-b:v 1832k"),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        );
        page.SelectTab("Preview");
        Assert.Contains("1832 kb/s", page.WaitForText("ShareOptions"));
        page.Capture("target-preview");
        page.SelectTab("Video");
        page.SelectOption("Keep as is (faster)");
        Assert.Equal("-c:v copy", page.VideoOptions);
        page.SelectOption("Re-encode (slower)...");
        Assert.Equal("0.5", page.SelectedVideoValue("TargetMegabytes"));
        page.SelectVideoValue("RateMode", "Bitrate");
        Assert.Equal("480", page.SelectedVideoValue("Resolution"));
        Assert.Equal("24", page.SelectedVideoValue("FrameRate"));
        Assert.Equal("2500", page.SelectedVideoValue("Bitrate"));
        Assert.True(page.HasControl("SaveDefault"));
    }

    [UiFact]
    public void EditedBitrateAndMarksUpdateTheMainEstimate()
    {
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, TwoFileProfile);
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(TestClipFixture.StartMs, TestClipFixture.EndMs);
        var page = app.OpenAdvancedSave();
        Retry.WhileFalse(() => page.WaitForText("MainFileEstimate").Contains('≈'),
            UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);

        var initial = page.WaitForText("MainFileEstimate");
        page.SelectVideoValue("Bitrate", "8000");
        var longer = page.WaitForText("MainFileEstimate");
        Assert.NotEqual(initial, longer);
        app.Page.SeekTo(5000);
        app.Page.MarkStart(5000);
        var shorter = page.WaitForText("MainFileEstimate");
        Assert.NotEqual(longer, shorter);
        page.Capture("video-estimate");

        page.SelectTab("Preview");
        Assert.Equal($"Main file · {page.WaitForText("ShareSize")}", shorter);
    }

    [UiFact]
    public void SwitchingFromSourceBitrateToCopyNeedsNoMeasurement()
    {
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, """{"VideoSettings":{"Reencode":true,"Encoder":"libx264","Preset":"fast","Height":720,"FrameRate":30,"BitrateKbps":8000}}""");
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        var advanced = app.OpenAdvancedSave();

        Assert.True(advanced.HasControl("Encoder"));
        Assert.True(advanced.HasControl("Preset"));
        Assert.True(advanced.HasControl("Resolution"));
        Assert.True(advanced.HasControl("FrameRate"));
        Assert.True(advanced.HasControl("Bitrate"));
        Assert.Contains("-b:v 8000k", advanced.VideoOptions);
        advanced.OpenSuggestions("Bitrate");
        app.ChooseSuggestion("Source");
        Assert.Equal("Source", advanced.SelectedVideoValue("Bitrate"));
        Assert.Matches(@"-b:v [1-9]\d*$", advanced.WaitForText("VideoOptions"));
        advanced.Capture("video-source");
        advanced.SelectOption("Keep as is (faster)");
        Assert.Equal("-c:v copy", advanced.VideoOptions);
    }

    [UiFact]
    public void InvalidVideoTextSurvivesNavigationAndBlocksExportUntilCorrected()
    {
        const string invalid = "2147483648";
        const string height = "900";
        const string rate = "48";
        const string bitrate = "1045";
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, """{"VideoSettings":{"Reencode":true,"Encoder":"libx264"}}""");
        using (var app = _clip.OpenInAppWithSettings(settings.Path))
        {
            var advanced = app.OpenAdvancedSave();
            advanced.SelectVideoValue("Resolution", "901");
            advanced.SelectVideoValue("FrameRate", string.Empty);
            advanced.SelectVideoValue("Bitrate", invalid);
            Assert.Contains("even", advanced.WaitForText("ResolutionError"));
            Assert.Contains("frame rate", advanced.WaitForText("FrameRateError"));
            Assert.Contains("bitrate", advanced.WaitForText("BitrateError"));
            Assert.Contains("unknown", advanced.WaitForText("MainFileEstimate"));
            advanced.Capture("video-invalid");
            advanced.SelectTab("Audio");
            advanced.SelectTab("Video");
            Assert.Equal(invalid, advanced.SelectedVideoValue("Bitrate"));
            Assert.Empty(advanced.SelectedVideoValue("FrameRate"));
            advanced.SelectOption("Keep as is (faster)");
            Assert.False(advanced.HasControl("SaveDefault"));
            advanced.SelectOption("Re-encode (slower)...");
            Assert.Equal(invalid, advanced.SelectedVideoValue("Bitrate"));
            advanced.SelectVideoValue("Resolution", height);
            advanced.SelectVideoValue("FrameRate", rate);
            Assert.False(advanced.CanPreview);
            Assert.False(advanced.HasControl("SaveOnce"));
            Assert.False(advanced.HasControl("SaveDefault"));
            advanced.SelectTab("Audio");
            app.InvokeSaveAs();
            Assert.Contains("bitrate", advanced.WaitForText("BitrateError"));
            Assert.False(advanced.HasSaveMessage);
            advanced.Capture("video-save-as");

            advanced.SelectVideoValue("Bitrate", bitrate);
            app.Page.MarkRange(TestClipFixture.StartMs, TestClipFixture.EndMs);
            Assert.True(advanced.CanPreview);
            Assert.True(advanced.HasControl("SaveOnce"));
            Assert.True(advanced.HasControl("SaveDefault"));
            advanced.Capture("video-custom");
            advanced.SelectTab("Preview");
            advanced.WaitForText("ShareName");
            advanced.Capture("video-preview");
            advanced.ShowCommands();
            var commands = advanced.WaitForText("Commands");
            Assert.Contains($"fps={rate},scale=-2:{height}", commands);
            Assert.Contains($"-b:v {bitrate}k", commands);
            advanced.SaveAsDefault();
            Assert.True(app.CloseMainWindow());
        }

        using var restarted = _clip.OpenInAppWithSettings(settings.Path);
        var restored = restarted.OpenAdvancedSave();
        Assert.Equal(height, restored.SelectedVideoValue("Resolution"));
        Assert.Equal(rate, restored.SelectedVideoValue("FrameRate"));
        Assert.Equal(bitrate, restored.SelectedVideoValue("Bitrate"));
        restored.Capture("video-restored");
    }

    [UiFact]
    public void MissingSourceBitrateNeedsAnExplicitValue()
    {
        using var clip = new TestClipFixture(twoAudioTracks: false, extension: ".mkv");
        const string measured = "measured.mp4";
        File.Copy(_clip.ClipPath, Path.Combine(Path.GetDirectoryName(clip.ClipPath)!, measured));
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, """{"VideoSettings":{"Reencode":true,"Encoder":"libx264","BitrateKbps":null}}""");
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var advanced = app.OpenAdvancedSave();
        Retry.WhileFalse(
            () => advanced.WaitForText("BitrateError").Contains("unknown"),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        );
        Assert.False(advanced.CanPreview);
        Assert.False(advanced.HasControl("SaveOnce"));
        Assert.False(advanced.HasControl("SaveDefault"));
        Assert.Contains("unknown", advanced.WaitForText("MainFileEstimate"));
        advanced.Capture("video-missing");
        app.Page.SelectFile(measured);
        Assert.Matches(@"-b:v [1-9]\d*$", advanced.WaitForText("VideoOptions"));
        Assert.True(advanced.CanPreview);
        Retry.WhileFalse(() => advanced.WaitForText("MainFileEstimate").Contains('≈'),
            UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
        app.Page.SelectFile(clip.FileName);
        Retry.WhileFalse(
            () => advanced.WaitForText("BitrateError").Contains("unknown"),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        );
        Assert.False(advanced.CanPreview);
        advanced.OpenSuggestions("Bitrate");
        app.ChooseSuggestion("2500");
        Assert.True(advanced.CanPreview);
        Assert.Contains("-b:v 2500k", advanced.VideoOptions);
    }

    [UiFact]
    public void ChangingEncoderReplacesIncompatiblePresetsAndRestoresTheProfileOnRestart()
    {
        const string cpuPreset = "slower";
        const string nvencPreset = "p6";
        const string encoder = "H.265 / HEVC (CPU)";
        const string preset = "fast";
        const string height = "720";
        const string frameRate = "30";
        const string bitrate = "2500";
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, $$"""
            {
              "VideoPresets": { "Cpu": "{{cpuPreset}}", "Nvenc": "{{nvencPreset}}" },
              "VideoSettings": { "Encoder": "h264_nvenc", "Reencode": true }
            }
            """);
        string preview;
        using (var app = _clip.OpenInAppWithSettings(settings.Path))
        {
            var advanced = app.OpenAdvancedSave();
            Assert.Equal(nvencPreset, advanced.SelectedVideoValue("Preset"));
            advanced.SelectVideoValue("Encoder", encoder);
            Assert.Equal(cpuPreset, advanced.SelectedVideoValue("Preset"));
            Assert.Contains($"-preset {cpuPreset}", advanced.VideoOptions);
            advanced.SelectVideoValue("Preset", preset);
            advanced.OpenSuggestions("Resolution");
            app.ChooseSuggestion(height);
            advanced.OpenSuggestions("FrameRate");
            app.ChooseSuggestion(frameRate);
            advanced.OpenSuggestions("Bitrate");
            app.ChooseSuggestion(bitrate);
            advanced.Capture("video-suggestions");
            preview = advanced.VideoOptions;
            Assert.Contains("-c:v libx265", preview);
            Assert.Contains($"-preset {preset}", preview);
            Assert.Contains($"fps={frameRate},scale=-2:{height}", preview);
            Assert.Contains($"-b:v {bitrate}k", preview);
            advanced.SaveAsDefault();
            Assert.True(app.CloseMainWindow());
        }

        using var restarted = _clip.OpenInAppWithSettings(settings.Path);
        var restored = restarted.OpenAdvancedSave();
        Assert.Equal(preview, restored.VideoOptions);
        Assert.Equal(encoder, restored.SelectedVideoValue("Encoder"));
        Assert.Equal(preset, restored.SelectedVideoValue("Preset"));
        Assert.Equal(height, restored.SelectedVideoValue("Resolution"));
        Assert.Equal(frameRate, restored.SelectedVideoValue("FrameRate"));
        Assert.Equal(bitrate, restored.SelectedVideoValue("Bitrate"));
        restored.SelectVideoValue("Encoder", "AV1 (NVIDIA)");
        Assert.Contains("-c:v av1_nvenc", restored.VideoOptions);
        Assert.Contains($"-preset {nvencPreset}", restored.VideoOptions);
        Assert.Contains($"fps={frameRate},scale=-2:{height}", restored.VideoOptions);
        restored.SelectVideoValue("Resolution", "Source");
        restored.SelectVideoValue("FrameRate", "Source");
        Assert.DoesNotContain("-vf", restored.VideoOptions);
        Assert.Contains($"-b:v {bitrate}k", restored.VideoOptions);
    }

    [UiFact]
    public void InvalidNameDuringEncoderCheckKeepsTheDraft()
    {
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, TwoFileProfile);
        using var clip = new TestClipFixture(twoAudioTracks: true);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var page = app.OpenAdvancedSave();
        page.WaitForEncoderCheck();
        page.RecheckEncoders();
        page.SelectTab("Output");
        page.TrySave();
        Assert.Equal("Checking encoders…", app.Window.FindFirstDescendant(f => f.ByAutomationId("ExportLabel"))?.Name);
        page.SelectVideoValue("ShareStem", "CON");
        Assert.False(page.CanPreview);
        Retry.WhileFalse(() => app.Page.SaveButton.IsEnabled, UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
        var files = Directory.GetFiles(Path.GetDirectoryName(clip.ClipPath)!);
        Assert.Equal(clip.ClipPath, Assert.Single(files));
        Assert.Equal("CON", page.SelectedVideoValue("ShareStem"));
        page.Capture("late-invalid-name");
    }

    [UiFact]
    public void FailedDefaultKeepsTheOldProfileAndLeavesTheDraftOpenForRetry()
    {
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, """{"VideoSettings":{"Reencode":true}}""");
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        var advanced = app.OpenAdvancedSave();
        var original = advanced.VideoOptions;
        advanced.SelectOption("Keep as is (faster)");
        using (File.OpenRead(settings.FilePath))
        {
            advanced.TrySaveAsDefault();
            Assert.Contains("Could not update", advanced.WaitForText("SaveStatus"));
            Assert.Equal("-c:v copy", advanced.VideoOptions);
        }
        advanced.Close();
        var reopened = app.OpenAdvancedSave();
        Assert.Equal(original, reopened.VideoOptions);
        Assert.True(new SettingsFile(settings.Path).LoadAsUser().VideoSettings.Reencode);
    }

    [UiFact]
    public void ClosingDropsTheTrackSelectionEvenForTheSameClip()
    {
        using var clip = new TestClipFixture(twoAudioTracks: true);
        using var app = clip.OpenInApp();
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Audio");

        const string selected = "Keep only selected tracks...";
        advanced.SelectOption(selected);
        Assert.Equal([true, true], advanced.SelectedTracks(2));
        advanced.ToggleAllTracks();
        advanced.SelectOption("Keep as is");
        Assert.False(advanced.ShowsTracks);
        advanced.SelectOption("Mix selected tracks into one");
        Assert.Equal([false, false], advanced.SelectedTracks(2));
        advanced.SelectOption(selected);
        Assert.Equal([false, false], advanced.SelectedTracks(2));
        advanced.SelectTrack(index: 1, count: 2);
        advanced.SelectOption("Keep as is");
        advanced.SelectOption(selected);
        Assert.Equal([false, true], advanced.SelectedTracks(2));
        advanced.Close();

        var reopened = app.OpenAdvancedSave();
        reopened.SelectTab("Audio");
        Assert.False(reopened.IsOptionSelected(selected));
        reopened.SelectOption(selected);
        Assert.Equal([true, true], reopened.SelectedTracks(2));
    }

    [UiTheory]
    [InlineData(true, "Keep only selected tracks...")]
    [InlineData(false, "Keep only selected tracks...")]
    [InlineData(true, "Mix selected tracks into one")]
    [InlineData(false, "Mix selected tracks into one")]
    public void OpeningAnotherVideoAppliesTheTrackDefaultsForTheMode(bool closeBeforeSwitch, string mode)
    {
        using var clip = new TestClipFixture(twoAudioTracks: true);
        const string next = "single-track.mp4";
        var folder = Path.GetDirectoryName(clip.ClipPath) ?? throw new InvalidOperationException("The test clip has no folder.");
        File.Copy(_clip.ClipPath, Path.Combine(folder, next));
        using var settings = new TestSettingsFolder();
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Audio");
        advanced.SelectOption(mode);
        advanced.SelectTrack(index: 1, count: 2);
        Assert.Equal([false, true], advanced.SelectedTracks(2));

        if (closeBeforeSwitch)
        {
            advanced.SaveAsDefault();
            advanced.Close();
        }

        app.Page.SelectFile(next);
        if (closeBeforeSwitch)
        {
            app.Page.WaitUntilAudioTracksLoaded(UiTiming.Timeout);
            advanced = app.OpenAdvancedSave();
            advanced.SelectTab("Audio");
        }

        Assert.True(advanced.IsOptionSelected(mode));
        Assert.Equal([true], advanced.SelectedTracks(1));
    }

    [UiTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void RecheckingAfterFFmpegDisappearsBlocksOnlySavesThatNeedAnEncoder(bool crop)
    {
        const string encoder = "libx264";
        using var folder = new FFmpegTestFolder();
        File.WriteAllText(folder.ConfigPath, $$$"""{"VideoSettings":{"Reencode":true,"Encoder":"{{{encoder}}}"}}""");
        folder.Install();
        using var app = folder.LaunchSetup(_clip);
        app.Page.WaitUntilOpened(UiTiming.Timeout);
        var advanced = app.OpenAdvancedSave();
        var initial = advanced.WaitForEncoderCheck();
        Assert.Contains("H.265 / HEVC (NVIDIA)", initial);
        Assert.DoesNotContain("H.264 (CPU)", initial);
        Assert.DoesNotContain("No encoders", initial);
        var options = advanced.VideoOptions;
        Assert.Contains($"-c:v {encoder}", options);

        var tool = Path.Combine(folder.Bin, AppConstants.FFmpegExecutable);
        File.Move(tool, tool + ".off");
        advanced.RecheckEncoders();
        Retry.WhileFalse(
            () => advanced.WaitForEncoderCheck().Contains("No encoders"),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        );
        Assert.Equal(options, advanced.VideoOptions);
        if (crop)
        {
            advanced.SelectOption("Keep as is (faster)");
            advanced.SaveAsDefault();
        }
        advanced.Close();
        if (crop)
        {
            app.OpenPicker(PickerButton.SaveClip).Cancel();
            Retry.WhileFalse(() => app.Page.SaveButton.IsEnabled, UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
            app.Page.CropButton.Patterns.Toggle.Pattern.Toggle();
            var cropped = app.OpenAdvancedSave();
            cropped.TrySave();
            Assert.Contains("Turn off Crop", cropped.WaitForText("SaveStatus"));
            app.Page.CropButton.Patterns.Toggle.Pattern.Toggle();
            Assert.False(cropped.HasSaveMessage);
            app.Page.CropButton.Patterns.Toggle.Pattern.Toggle();
            cropped.Cancel();
        }

        app.Page.SaveButton.Patterns.Invoke.Pattern.Invoke();
        var error = Retry.WhileNull(
            () => app.Window.FindFirstDescendant(factory => factory.ByAutomationId("EncoderError")),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        ).Result;
        Assert.NotNull(error);
        Assert.Contains(crop ? EditorDefaults.CropEncoder.Name : encoder, error.Name);
        var close = app.Window.FindFirstDescendant(factory => factory.ByAutomationId("CloseButton"));
        Assert.NotNull(close);
        close.Patterns.Invoke.Pattern.Invoke();
        Retry.WhileTrue(
            () => !app.Page.SaveButton.IsEnabled || app.Window.FindFirstDescendant(factory => factory.ByAutomationId("EncoderError")) != null,
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        );
        Assert.True(app.CloseMainWindow());
    }

    [UiFact]
    public void RestoresTheFileTypeInSaveAndAdvancedSaveAfterRestart()
    {
        const string fileType = "MKV";
        using var settings = new TestSettingsFolder();
        using (var app = _clip.OpenInAppWithSettings(settings.Path))
        {
            var advanced = app.OpenAdvancedSave();
            advanced.SelectTab("Output");
            Assert.Equal("Same as source", advanced.SelectedVideoValue("FileTypes"));
            Assert.False(File.Exists(settings.FilePath));
            advanced.SelectVideoValue("FileTypes", fileType);
            advanced.SelectTab("Video");
            advanced.SelectOption("Keep as is (faster)");
            advanced.SaveAsDefault();
            Assert.True(app.CloseMainWindow(), "Closing the main window must exit the app.");
        }

        using var restarted = _clip.OpenInAppWithSettings(settings.Path);
        var picker = restarted.OpenPicker(PickerButton.SaveClip);
        var selectedType = picker.ReadFileType();
        picker.Cancel();
        Assert.Contains("*.mkv", selectedType, StringComparison.OrdinalIgnoreCase);

        var restored = restarted.OpenAdvancedSave();
        restored.SelectTab("Output");
        Assert.Equal(fileType, restored.SelectedVideoValue("FileTypes"));
    }

    [UiFact]
    public void InvalidNameInSettingsLeavesSaveAsAndTheOpenDraftAlone()
    {
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, """{"VideoSettings":{"Reencode":false}}""");
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        var page = app.OpenSettings();
        page.Select("SavingTab");
        var advanced = app.OpenAdvancedSave(page);
        advanced.SelectTab("Output");
        advanced.SelectVideoValue("FileTypes", "MKV");
        var file = new SettingsFile(settings.Path);
        var original = file.LoadAsUser();
        page.ShowNames();
        page.SetTemplate("TrimTemplate", "<unknown>");
        Assert.Contains("Trim", page.Find("NamingError").Name);
        Assert.False(page.Find("SaveNames").IsEnabled);
        var picker = app.OpenPicker(PickerButton.SaveClip);
        var fileType = picker.ReadFileType();
        picker.Cancel();
        Assert.Contains("*.mkv", fileType, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(original.NamingSettings, file.LoadAsUser().NamingSettings);
        Assert.Equal(original.UserSettings.Saving, file.LoadAsUser().UserSettings.Saving);
        page.Select("GeneralTab");
        page.Select("SavingTab");
        Assert.Equal(advanced.Handle, app.OpenAdvancedSave(page).Handle);
        Assert.Equal("MKV", advanced.SelectedVideoValue("FileTypes"));
    }

    [UiFact]
    public void CancelDropsAnUnsavedFileTypeAfterCancellingSaveAs()
    {
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, """{"VideoSettings":{"Reencode":false}}""");
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Output");
        advanced.SelectVideoValue("FileTypes", "MKV");

        var current = app.OpenPicker(PickerButton.SaveClip);
        var currentType = current.ReadFileType();
        current.Cancel();
        Assert.Contains("*.mkv", currentType, StringComparison.OrdinalIgnoreCase);
        advanced.Cancel();

        var picker = app.OpenPicker(PickerButton.SaveClip);
        var selectedType = picker.ReadFileType();
        picker.Cancel();
        Assert.Contains("*.mp4", selectedType, StringComparison.OrdinalIgnoreCase);
        var reopened = app.OpenAdvancedSave();
        reopened.SelectTab("Output");
        Assert.Equal("Same as source", reopened.SelectedVideoValue("FileTypes"));
    }

    [UiFact]
    public void ChangingRecordingsInvalidatesThePreviewAndRefreshUsesTheNewName()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: false);
        File.WriteAllText(settings.FilePath, """{"VideoSettings":{"Reencode":false}}""");
        const string next = "another.mp4";
        clip.CopyClipAs(next);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Preview");
        Assert.Equal($"Trimmed {clip.FileName}", advanced.WaitForText("TrimName"));

        app.Page.SelectFile(next);
        app.Page.WaitUntilAudioTracksLoaded(UiTiming.Timeout);
        Assert.Contains("Refresh", advanced.WaitForText("PreviewStatus"));
        advanced.RefreshPreview();
        Assert.Equal($"Trimmed {next}", advanced.WaitForText("TrimName"));
    }

    private static void MoveEditor(ClipChopperApp app, Screen screen)
    {
        var area = screen.WorkingArea;
        app.Window.Patterns.Transform.Pattern.Move(area.Left, area.Top);
        Assert.Equal(screen, Screen.FromRectangle(app.Window.BoundingRectangle));
    }

    private static void AssertCentered(ClipChopperApp app, AdvancedSavePage advanced, Rectangle area)
    {
        var width = Math.Min(area.Width, CaptureRegions.Scale(EditorDefaults.AdvancedSaveWidth, app.WindowDpi));
        var height = Math.Min(area.Height, CaptureRegions.Scale(EditorDefaults.AdvancedSaveHeight, app.WindowDpi));
        var x = area.Left + (area.Width - width) / 2;
        var y = area.Top + (area.Height - height) / 2;
        AssertBounds(advanced, new Rectangle(x, y, width, height));
    }

    private static void AssertBounds(AdvancedSavePage advanced, Rectangle expected)
    {
        Retry.WhileFalse(
            () => !advanced.IsMinimized && advanced.Bounds == expected,
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: false
        );
        Assert.False(advanced.IsMinimized);
        Assert.Equal(expected, advanced.Bounds);
    }
}
