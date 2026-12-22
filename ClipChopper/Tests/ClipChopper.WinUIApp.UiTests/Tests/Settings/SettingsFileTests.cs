using System.Text.Json;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;
using ClipChopper.Domain.Selection;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Settings;

public sealed class SettingsFileTests : IDisposable
{
    private readonly TestSettingsFolder _folder = new();
    private readonly SettingsFile _file;

    public SettingsFileTests()
    {
        _file = new SettingsFile(_folder.Path);
    }

    [Theory]
    [InlineData("""{"SeparateFile":"broken"}""")]
    [InlineData("false")]
    public void InvalidShareSettingsCanBeRepairedWithoutLosingTheOutputType(string section)
    {
        var defaults = _file.LoadAsUser().ShareSettings;
        var json = $$"""{"ShareSettings":{{section}},"UserSettings":{"Saving":{"OutputExtension":".mkv"} } }""";
        File.WriteAllText(_folder.FilePath, json);
        Assert.Equal(defaults, _file.LoadAsUser().ShareSettings);

        var changed = new ShareSettings(!defaults.SeparateFile);
        var profile = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = profile.CreateDraft();
        draft.SetShare(changed);
        Assert.True(profile.TrySaveAsDefault(draft));
        var saved = new SettingsFile(_folder.Path).LoadAsUser();
        Assert.Equal(changed, saved.ShareSettings);
        Assert.Equal(VideoExtension.Mkv, saved.UserSettings.Saving.OutputExtension);
    }

    [Theory]
    [InlineData("""{"Mode":"unknown"}""")]
    [InlineData("false")]
    public void RepairingAnInvalidAudioModePreservesVideoOverrides(string section)
    {
        var defaults = _file.LoadAsUser();
        var json = $$"""{"AudioSettings":{{section}},"VideoSettings":{"FrameRate":30} }""";
        File.WriteAllText(_folder.FilePath, json);
        var loaded = _file.LoadAsUser();
        Assert.Equal(defaults.AudioSettings, loaded.AudioSettings);
        Assert.Equal(30, loaded.VideoSettings.FrameRate);

        var profile = new AdvancedSavePreferences(loaded, _file);
        var draft = profile.CreateDraft();
        draft.SetAudio(new AudioSelection(AudioMode.Selected, []));
        Assert.True(profile.TrySaveAsDefault(draft));
        var restarted = new SettingsFile(_folder.Path).LoadAsUser();
        Assert.Equal(AudioMode.Selected, restarted.AudioSettings.Mode);
        Assert.Equal(loaded.VideoSettings, restarted.VideoSettings);
    }

    [Fact]
    public void PartialVideoOverridesKeepTheOtherSettingsAndDistinguishSourceFromMissingBitrate()
    {
        var defaults = _file.LoadAsUser().VideoSettings;
        File.WriteAllText(_folder.FilePath, """{"VideoSettings":{"FrameRate":30}}""");
        var changed = _file.LoadAsUser().VideoSettings;
        Assert.Equal(defaults with { FrameRate = 30 }, changed);

        File.WriteAllText(_folder.FilePath, """{"VideoSettings":{"FrameRate":30,"BitrateKbps":null}}""");
        Assert.Equal(changed with { BitrateKbps = null }, _file.LoadAsUser().VideoSettings);
        File.Delete(_folder.FilePath);
        Assert.Equal(defaults, _file.LoadAsUser().VideoSettings);
    }

    [Fact]
    public void ChangingOnlyTheEncoderUsesTheConfiguredPresetForItsFamily()
    {
        const string encoder = "libx265";
        const string preset = "slower";
        var json = $$"""
            {
              "VideoSettings": { "Encoder": "{{encoder}}" },
              "VideoPresets": { "Cpu": "{{preset}}" }
            }
            """;
        var defaults = _file.LoadAsUser().VideoSettings;
        File.WriteAllText(_folder.FilePath, json);
        Assert.Equal(defaults.WithEncoder(VideoEncoder.X265, new VideoPresets(preset, "p4")), _file.LoadAsUser().VideoSettings);
    }

    [Fact]
    public void DamagedUserFileRestoresTheEmbeddedVideoProfile()
    {
        var defaults = _file.LoadAsUser().VideoSettings;
        File.WriteAllText(_folder.FilePath, "{");

        Assert.Equal(defaults, _file.LoadAsUser().VideoSettings);
    }

    [Fact]
    public void IncompatibleFamilyPresetsCannotReachTheEncoder()
    {
        var defaults = _file.LoadAsUser();
        File.WriteAllText(_folder.FilePath, """
            {
              "VideoPresets": { "Cpu": "p7", "Nvenc": "fast" },
              "VideoSettings": { "Encoder": "libx264", "Height": 720 }
            }
            """);

        var loaded = _file.LoadAsUser();
        Assert.Equal(defaults.VideoPresets, loaded.VideoPresets);
        var video = defaults.VideoSettings.WithEncoder(VideoEncoder.X264, defaults.VideoPresets);
        Assert.Equal(video with { Height = 720 }, loaded.VideoSettings);
    }

    [Fact]
    public void InvalidProfileKeepsValidFamilyPresets()
    {
        const string presets = """{"Cpu":"slower","Nvenc":"p6"}""";
        File.WriteAllText(_folder.FilePath, $$"""{"VideoPresets":{{presets}} }""");
        var expected = _file.LoadAsUser().VideoSettings;

        File.WriteAllText(_folder.FilePath, $$"""{"VideoPresets":{{presets}},"VideoSettings":{"Height":721} }""");
        Assert.Equal(expected, _file.LoadAsUser().VideoSettings);
    }

    [Fact]
    public void RestoresVideoChoicesIncludingSourceBitrateAfterRestart()
    {
        var video = new VideoSettings(Reencode: false, Encoder: VideoEncoder.X265)
        {
            Preset = "fast",
            Height = 720,
            FrameRate = 30,
            BitrateKbps = null,
        };
        var profile = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = profile.CreateDraft();
        draft.SetVideo(video);
        Assert.True(profile.TrySaveAsDefault(draft));
        Assert.Equal(video, new SettingsFile(_folder.Path).LoadAsUser().VideoSettings);
    }

    [Theory]
    [InlineData("""{"Encoder":"libx264","Preset":"p7"}""")]
    [InlineData("""{"Encoder":"x264"}""")]
    [InlineData("""{"Encoder":"H.264 (CPU)"}""")]
    [InlineData("""{"Encoder":"libx264 -an"}""")]
    [InlineData("""{"Encoder":null}""")]
    [InlineData("""{"FrameRate":"broken"}""")]
    [InlineData("false")]
    public void RepairsInvalidVideoSettingsWithoutChangingTheOutputType(string section)
    {
        var defaults = _file.LoadAsUser().VideoSettings;
        var json = $$"""{"UserSettings":{"Saving":{"OutputExtension":".mov"} },"VideoSettings":{{section}} }""";
        File.WriteAllText(_folder.FilePath, json);
        var settings = _file.LoadAsUser();
        Assert.Equal(defaults, settings.VideoSettings);
        Assert.Equal(VideoExtension.Mov, settings.UserSettings.Saving.OutputExtension);

        var video = defaults with { Height = 1080 };
        var profile = new AdvancedSavePreferences(settings, _file);
        var draft = profile.CreateDraft();
        draft.SetVideo(video);
        Assert.True(profile.TrySaveAsDefault(draft));
        var repaired = _file.LoadAsUser();
        Assert.Equal(video, repaired.VideoSettings);
        Assert.Equal(settings.UserSettings, repaired.UserSettings);
    }

    [Fact]
    public void SavesWindowBoundsAndKeepsOtherChoicesInTheSameFile()
    {
        const string json = """{"UserSettings":{"Saving":{"OutputExtension":".mkv"}},"FFmpegSettings":{"TestedVersion":"12.3"},"Other":true}""";
        File.WriteAllText(_folder.FilePath, json);
        var window = new WindowSettings(120, -1000, 1100, 700, 144, true);
        Assert.True(_file.TrySaveWindow(window));
        Assert.True(_file.TrySaveSortKind(SortKindEnum.Descending));

        var settings = _file.LoadAsUser();
        Assert.Equal(window, settings.WindowSettings);
        Assert.Equal(VideoExtension.Mkv, settings.UserSettings.Saving.OutputExtension);
        Assert.Equal("Descending", settings.UserSettings.Files.SortKind);
        Assert.Equal(new Version(12, 3), settings.FFmpegSettings?.TestedVersion);
        Assert.Equal(_folder.FilePath, Assert.Single(Directory.GetFiles(_folder.Path)));
        using var saved = JsonDocument.Parse(File.ReadAllText(_folder.FilePath));
        Assert.True(saved.RootElement.GetProperty("Other").GetBoolean());
    }

    [Theory]
    [InlineData("""{"X":0,"Y":0,"Width":0,"Height":800,"Dpi":96,"Maximized":true}""")]
    [InlineData("""{"X":0,"Y":0,"Width":900,"Height":800,"Dpi":0,"Maximized":false}""")]
    [InlineData("""{"X":0,"Y":0,"Width":"bad","Height":800,"Dpi":96,"Maximized":false}""")]
    [InlineData("""{"Width":900,"Height":800,"Dpi":96,"Maximized":true}""")]
    public void IgnoresInvalidWindowSettingsWithoutResettingOtherChoices(string window)
    {
        File.WriteAllText(_folder.FilePath, $$"""{"UserSettings":{"Files":{"SortKind":"Descending"} },"WindowSettings":{{window}} }""");
        var settings = _file.LoadAsUser();
        Assert.Null(settings.WindowSettings);
        Assert.NotNull(settings.FFmpegSettings);
        Assert.Equal("Descending", settings.UserSettings.Files.SortKind);
    }

    [Fact]
    public void CreatesTheFileOnlyOnChangeAndRestoresTheSourceDefault()
    {
        var extension = VideoExtension.Mp4;
        Assert.Null(_file.LoadAsUser().UserSettings.Saving.OutputExtension);
        Assert.False(File.Exists(_folder.FilePath));

        Assert.True(SaveOutput(extension, null));
        using var saved = JsonDocument.Parse(File.ReadAllText(_folder.FilePath));
        var saving = saved.RootElement.GetProperty("UserSettings").GetProperty("Saving");
        Assert.Equal(".mp4", saving.GetProperty("OutputExtension").GetString());
        var restarted = new SettingsFile(_folder.Path);
        Assert.Equal(extension, restarted.LoadAsUser().UserSettings.Saving.OutputExtension);

        Assert.True(SaveOutput(null, null));
        Assert.Null(_file.LoadAsUser().UserSettings.Saving.OutputExtension);
    }

    [Fact]
    public void ReplacesAnInvalidWindowSectionOnClose()
    {
        File.WriteAllText(_folder.FilePath, """{"UserSettings":{"Files":{"SortKind":"Descending"}},"WindowSettings":[]}""");
        var window = new WindowSettings(10, 20, 900, 600, EditorDefaults.StandardDpi, true);

        Assert.True(_file.TrySaveWindow(window));
        var saved = _file.LoadAsUser();
        Assert.Equal(window, saved.WindowSettings);
        Assert.Equal("Descending", saved.UserSettings.Files.SortKind);
    }

    [Fact]
    public void PersistsTheSelectedFolderWithoutChangingTheReleaseOrUserSettings()
    {
        var settings = new
        {
            ffmpegsettings = new { Other = true, DownloadVersion = FFmpegTestFolder.SampleVersion },
            UserSettings = new { Saving = new { OutputExtension = ".mov" } },
        };
        File.WriteAllText(_folder.FilePath, JsonSerializer.Serialize(settings));
        var original = _file.LoadAsUser().FFmpegSettings;
        Assert.NotNull(original);
        Assert.Equal(Version.Parse(FFmpegTestFolder.SampleVersion), original.DownloadVersion);

        Assert.True(_file.TrySaveFFmpegFolder(_folder.Path));
        var restarted = new SettingsFile(_folder.Path).LoadAsUser();
        Assert.Equal(original with { ExistingFolder = _folder.Path }, restarted.FFmpegSettings);
        Assert.Equal(VideoExtension.Mov, restarted.UserSettings.Saving.OutputExtension);
        using var saved = JsonDocument.Parse(File.ReadAllText(_folder.FilePath));
        Assert.True(saved.RootElement.GetProperty("ffmpegsettings").GetProperty("Other").GetBoolean());
        Assert.Null(_file.Load(elevated: true).FFmpegSettings?.ExistingFolder);
    }

    [Fact]
    public void RejectsRelativeFolderBeforeWritingTheFirstFile()
    {
        Assert.False(_file.TrySaveFFmpegFolder("relative"));
        Assert.False(File.Exists(_folder.FilePath));
        Assert.True(_file.TrySaveFFmpegFolder(_folder.Path));
        Assert.Equal(_folder.Path, _file.LoadAsUser().FFmpegSettings?.ExistingFolder);
    }

    [Fact]
    public void FirstProfileWriteKeepsTheFFmpegDefaultsAndNestsTheFileType()
    {
        Assert.True(SaveOutput(VideoExtension.Mkv, null));

        using var saved = JsonDocument.Parse(File.ReadAllText(_folder.FilePath));
        var root = saved.RootElement;
        Assert.Equal(JsonValueKind.Object, root.GetProperty(nameof(FFmpegSettings)).ValueKind);
        var user = root.GetProperty("UserSettings");
        Assert.False(user.TryGetProperty("OutputExtension", out _));
        Assert.Equal(".mkv", user.GetProperty("Saving").GetProperty("OutputExtension").GetString());
    }

    [Fact]
    public void UpdatesTheExistingKeyAndKeepsOtherValues()
    {
        File.WriteAllText(_folder.FilePath, """
            {
              "UserSettings": { "saving": { "outputExtension": ".mov", "Extra": 17, "SaveHistoryEnabled": true } },
              "Other": { "Ids": [1,2] },
              "UserFolder": "Custom"
            }
            """);
        Assert.Equal(VideoExtension.Mov, _file.LoadAsUser().UserSettings.Saving.OutputExtension);
        Assert.True(SaveOutput(VideoExtension.WebM, null));

        using var saved = JsonDocument.Parse(File.ReadAllText(_folder.FilePath));
        var ids = saved.RootElement.GetProperty("Other").GetProperty("Ids");
        Assert.Equal([1, 2], ids.EnumerateArray().Select(id => id.GetInt32()));
        Assert.Equal("Custom", saved.RootElement.GetProperty("UserFolder").GetString());
        Assert.Equal(17, saved.RootElement.GetProperty("UserSettings").GetProperty("saving").GetProperty("Extra").GetInt32());
        var restarted = new SettingsFile(_folder.Path).LoadAsUser().UserSettings.Saving;
        Assert.Equal(VideoExtension.WebM, restarted.OutputExtension);
        Assert.True(restarted.SaveHistoryEnabled);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("""{"UserSettings":{"Saving":{"OutputExtension":".mov","outputExtension":".webm"}}}""")]
    public void KeepsAnInvalidFileIntact(string json)
    {
        File.WriteAllText(_folder.FilePath, json);
        Assert.Null(_file.LoadAsUser().UserSettings.Saving.OutputExtension);
        Assert.False(SaveOutput(VideoExtension.Mkv, null));
        Assert.Equal(json, File.ReadAllText(_folder.FilePath));
    }

    [Theory]
    [InlineData("""{"UserSettings":{"Saving":{"OutputExtension":{"value":".mkv"}}}}""")]
    [InlineData("""{"UserSettings":{"Saving":{"OutputExtension":[".mkv"]}}}""")]
    [InlineData("""{"UserSettings":{"Saving":{"OutputExtension":"mkv"}}}""")]
    [InlineData("""{"UserSettings":{"Saving":{"OutputExtension":".mp4 "}}}""")]
    public void ReplacesAnInvalidFileTypeWithAValidChoice(string json)
    {
        File.WriteAllText(_folder.FilePath, json);
        Assert.Null(_file.LoadAsUser().UserSettings.Saving.OutputExtension);
        Assert.True(SaveOutput(VideoExtension.Mov, null));
        Assert.Equal(VideoExtension.Mov, _file.LoadAsUser().UserSettings.Saving.OutputExtension);
    }

    [Fact]
    public void FolderAndSortChangesPreserveBothSections()
    {
        const string json = """{"FFmpegSettings":{"TestedVersion":"12.3"},"usersettings":{"Saving":{"OutputExtension":".mov"},"Other":true}}""";
        File.WriteAllText(_folder.FilePath, json);
        Assert.True(_file.TrySavePreviousPath(_folder.Path));
        Assert.True(_file.TrySaveSortAttribute(SortAttributeEnum.Size));
        Assert.True(_file.TrySaveSortKind(SortKindEnum.Descending));

        var settings = new SettingsFile(_folder.Path).LoadAsUser();
        var user = settings.UserSettings;
        Assert.Equal(new Version(12, 3), settings.FFmpegSettings?.TestedVersion);
        Assert.Equal(VideoExtension.Mov, user.Saving.OutputExtension);
        Assert.Equal(_folder.Path, user.Files.PreviousPath);
        Assert.Equal("Size", user.Files.SortAttribute);
        Assert.Equal("Descending", user.Files.SortKind);
        using var saved = JsonDocument.Parse(File.ReadAllText(_folder.FilePath));
        Assert.True(saved.RootElement.GetProperty("usersettings").GetProperty("Other").GetBoolean());
    }

    [Fact]
    public void InvalidUserChoiceDoesNotDisableFFmpegOrResetTheFolderAndOrder()
    {
        const string json = """
            {
              "UserSettings": {
                "Saving": { "OutputExtension": [".mov"] },
                "Files": { "SortKind": "Descending", "PreviousPath": "D:\\Clips" }
              }
            }
            """;
        File.WriteAllText(_folder.FilePath, json);
        var settings = _file.LoadAsUser();
        var user = settings.UserSettings;
        Assert.NotNull(settings.FFmpegSettings);
        Assert.Null(user.Saving.OutputExtension);
        Assert.Equal("Descending", user.Files.SortKind);
        Assert.Equal(@"D:\Clips", user.Files.PreviousPath);
    }

    [Theory]
    [InlineData("""{"UserSettings:Files:SortKind":"Ascending"}""")]
    [InlineData("""{"UserSettings":{"Files:SortKind":"Ascending"}}""")]
    [InlineData("""{"UserSettings:Files":{"SortKind":"Ascending"}}""")]
    public void UpdatingAFlatKeyDoesNotCreateADuplicate(string json)
    {
        File.WriteAllText(_folder.FilePath, json);
        Assert.Equal("Ascending", _file.LoadAsUser().UserSettings.Files.SortKind);
        Assert.True(_file.TrySaveSortKind(SortKindEnum.Descending));
        var restarted = new SettingsFile(_folder.Path).LoadAsUser();
        Assert.Equal(SortKindEnum.Descending, restarted.UserSettings.Files.Order);
    }

    [Fact]
    public void AppearanceSurvivesRestartAndResetKeepsUnknownFields()
    {
        File.WriteAllText(_folder.FilePath, """
            {
              "UserSettings:Appearance:Theme": "Light",
              "UserSettings": { "Appearance": { "Extra": 17 } }
            }
            """);
        var saved = new AppearanceSettings { Theme = AppTheme.Dark, UseMicaAlt = true };
        Assert.True(_file.TrySaveAppearance(saved));
        var restarted = new SettingsFile(_folder.Path).LoadAsUser();
        Assert.Equal(saved, restarted.UserSettings.Appearance);

        var preferences = new AdvancedSavePreferences(restarted, _file);
        Assert.NotNull(preferences.TryResetPreferences());
        var reset = new SettingsFile(_folder.Path).LoadAsUser().UserSettings.Appearance;
        Assert.Equal(AppTheme.System, reset.Theme);
        Assert.False(reset.UseMicaAlt);
        using var settings = JsonDocument.Parse(File.ReadAllText(_folder.FilePath));
        Assert.Equal(17, settings.RootElement.GetProperty("UserSettings").GetProperty("Appearance").GetProperty("Extra").GetInt32());
    }

    [Fact]
    public void InvalidUserChangesKeepTheSavedPreferencesIntact()
    {
        var editor = new EditorSettings { StartupVolume = 0, PreciseSeeking = SeekingMode.Always };
        Assert.True(_file.TrySaveEditor(editor));
        Assert.True(_file.TrySavePreviousPath(_folder.Path));
        Assert.True(SaveOutput(VideoExtension.Mov, _folder.Path));
        var before = File.ReadAllText(_folder.FilePath);

        Assert.False(_file.TrySavePreviousPath("relative"));
        Assert.False(_file.TrySaveSortAttribute((SortAttributeEnum)99));
        Assert.False(_file.TrySaveSortKind((SortKindEnum)99));
        Assert.Throws<ArgumentException>(() => SaveFolder.FromPath("relative"));
        Assert.False(_file.TrySaveEditor(editor with { StartupVolume = -1 }));
        Assert.False(_file.TrySaveEditor(editor with { FilesPaneWidth = 0 }));
        Assert.False(_file.TrySaveEditor(editor with { PreciseSeeking = (SeekingMode)99 }));
        Assert.False(_file.TrySaveAppearance(new AppearanceSettings { Theme = (AppTheme)99 }));

        Assert.Equal(before, File.ReadAllText(_folder.FilePath));
        var restarted = new SettingsFile(_folder.Path).LoadAsUser().UserSettings;
        Assert.Equal(editor, restarted.Editor);
        Assert.Equal(_folder.Path, restarted.Files.PreviousPath);
        Assert.Equal(VideoExtension.Mov, restarted.Saving.OutputExtension);
        Assert.Equal(SaveFolder.FromPath(_folder.Path), restarted.Saving.OutputFolder);
    }

    [Fact]
    public void AFailedReplacementLeavesNoTemporaryFile()
    {
        Assert.True(SaveOutput(VideoExtension.Mov, null));
        using var locked = File.OpenRead(_folder.FilePath);
        Assert.False(SaveOutput(VideoExtension.WebM, null));
        Assert.Equal(VideoExtension.Mov, _file.LoadAsUser().UserSettings.Saving.OutputExtension);
        Assert.Single(Directory.GetFiles(_folder.Path));
    }

    private bool SaveOutput(VideoExtension? extension, string? folder)
    {
        var profile = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = profile.CreateDraft();
        draft.SetOutputExtension(extension);
        draft.SetOutputFolder(folder == null ? SaveFolder.Source : SaveFolder.FromPath(folder));
        return profile.TrySaveAsDefault(draft);
    }

    public void Dispose()
    {
        _folder.Dispose();
    }
}
