using System.Text.Json;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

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
        var defaults = _file.Load(elevated: false).ShareSettings;
        var json = $$"""{"ShareSettings":{{section}},"UserSettings":{"OutputExtension":".mkv"} }""";
        File.WriteAllText(_folder.FilePath, json);
        Assert.Equal(defaults, _file.Load(elevated: false).ShareSettings);

        var changed = new ShareSettings(!defaults.SeparateFile, !defaults.UseTrimmedFile);
        Assert.True(_file.TrySaveShare(changed));
        var saved = new SettingsFile(_folder.Path).Load(elevated: false);
        Assert.Equal(changed, saved.ShareSettings);
        Assert.Equal(VideoExtension.Mkv, saved.UserSettings.OutputExtension);
    }

    [Theory]
    [InlineData("""{"Mode":"unknown"}""")]
    [InlineData("false")]
    public void RepairingAnInvalidAudioModePreservesVideoOverrides(string section)
    {
        var defaults = _file.Load(elevated: false);
        var json = $$"""{"AudioSettings":{{section}},"VideoSettings":{"FrameRate":30} }""";
        File.WriteAllText(_folder.FilePath, json);
        var loaded = _file.Load(elevated: false);
        Assert.Equal(defaults.AudioSettings, loaded.AudioSettings);
        Assert.Equal(30, loaded.VideoSettings.FrameRate);

        Assert.True(_file.TrySaveAudio(AudioMode.Selected));
        var restarted = new SettingsFile(_folder.Path).Load(elevated: false);
        Assert.Equal(AudioMode.Selected, restarted.AudioSettings.Mode);
        Assert.Equal(loaded.VideoSettings, restarted.VideoSettings);
    }

    [Fact]
    public void PartialVideoOverridesKeepTheOtherSettingsAndDistinguishSourceFromMissingBitrate()
    {
        var defaults = _file.Load(elevated: false).VideoSettings;
        File.WriteAllText(_folder.FilePath, """{"VideoSettings":{"FrameRate":30}}""");
        var changed = _file.Load(elevated: false).VideoSettings;
        Assert.Equal(defaults with { FrameRate = 30 }, changed);

        File.WriteAllText(_folder.FilePath, """{"VideoSettings":{"FrameRate":30,"BitrateKbps":null}}""");
        Assert.Equal(changed with { BitrateKbps = null }, _file.Load(elevated: false).VideoSettings);
        File.Delete(_folder.FilePath);
        Assert.Equal(defaults, _file.Load(elevated: false).VideoSettings);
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
        var defaults = _file.Load(elevated: false).VideoSettings;
        File.WriteAllText(_folder.FilePath, json);
        Assert.Equal(defaults with { Encoder = encoder, Preset = preset }, _file.Load(elevated: false).VideoSettings);
    }

    [Fact]
    public void DamagedUserFileRestoresTheEmbeddedVideoProfile()
    {
        var defaults = _file.Load(elevated: false).VideoSettings;
        Assert.True(_file.TrySaveVideo(defaults with { Reencode = !defaults.Reencode }));
        File.WriteAllText(_folder.FilePath, "{");

        Assert.Equal(defaults, _file.Load(elevated: false).VideoSettings);
    }

    [Fact]
    public void IncompatibleFamilyPresetsCannotReachTheEncoder()
    {
        var defaults = _file.Load(elevated: false);
        File.WriteAllText(_folder.FilePath, """
            {
              "VideoPresets": { "Cpu": "p7", "Nvenc": "fast" },
              "VideoSettings": { "Encoder": "libx264", "Height": 720 }
            }
            """);

        var loaded = _file.Load(elevated: false);
        Assert.Equal(defaults.VideoPresets, loaded.VideoPresets);
        Assert.Equal(defaults.VideoSettings with { Encoder = "libx264", Preset = defaults.VideoPresets.Cpu, Height = 720 }, loaded.VideoSettings);
    }

    [Fact]
    public void InvalidProfileKeepsValidFamilyPresets()
    {
        const string presets = """{"Cpu":"slower","Nvenc":"p6"}""";
        File.WriteAllText(_folder.FilePath, $$"""{"VideoPresets":{{presets}} }""");
        var expected = _file.Load(elevated: false).VideoSettings;

        File.WriteAllText(_folder.FilePath, $$"""{"VideoPresets":{{presets}},"VideoSettings":{"Height":721} }""");
        Assert.Equal(expected, _file.Load(elevated: false).VideoSettings);
    }

    [Fact]
    public void RestoresVideoChoicesIncludingSourceBitrateAfterRestart()
    {
        var video = new VideoSettings(Reencode: false, Encoder: "libx265")
        {
            Preset = "fast",
            Height = 720,
            FrameRate = 30,
            BitrateKbps = null,
        };
        Assert.True(_file.TrySaveVideo(video));
        Assert.Equal(video, new SettingsFile(_folder.Path).Load(elevated: false).VideoSettings);
    }

    [Theory]
    [InlineData("""{"Encoder":"libx264","Preset":"p7"}""")]
    [InlineData("""{"Encoder":"x264"}""")]
    [InlineData("""{"Encoder":null}""")]
    [InlineData("""{"FrameRate":"broken"}""")]
    [InlineData("false")]
    public void RepairsInvalidVideoSettingsWithoutChangingTheOutputType(string section)
    {
        var defaults = _file.Load(elevated: false).VideoSettings;
        var json = $$"""{"UserSettings":{"OutputExtension":".mov"},"VideoSettings":{{section}} }""";
        File.WriteAllText(_folder.FilePath, json);
        var settings = _file.Load(elevated: false);
        Assert.Equal(defaults, settings.VideoSettings);
        Assert.Equal(VideoExtension.Mov, settings.UserSettings.OutputExtension);

        var video = defaults with { Height = 1080 };
        Assert.True(_file.TrySaveVideo(video));
        var repaired = _file.Load(elevated: false);
        Assert.Equal(video, repaired.VideoSettings);
        Assert.Equal(settings.UserSettings, repaired.UserSettings);
    }

    [Fact]
    public void SavesWindowBoundsAndKeepsOtherChoicesInTheSameFile()
    {
        const string json = """{"UserSettings":{"OutputExtension":".mkv"},"FFmpegSettings":{"TestedVersion":"12.3"},"Other":true}""";
        File.WriteAllText(_folder.FilePath, json);
        var window = new WindowSettings(120, -1000, 1100, 700, 144, true);
        Assert.True(_file.TrySaveWindow(window));
        Assert.True(_file.TrySaveSortKind(SortKindEnum.Descending));

        var settings = _file.Load(elevated: false);
        Assert.Equal(window, settings.WindowSettings);
        Assert.Equal(VideoExtension.Mkv, settings.UserSettings.OutputExtension);
        Assert.Equal("Descending", settings.UserSettings.SortKind);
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
        File.WriteAllText(_folder.FilePath, $$"""{"UserSettings":{"SortKind":"Descending"},"WindowSettings":{{window}}}""");
        var settings = _file.Load(elevated: false);
        Assert.Null(settings.WindowSettings);
        Assert.NotNull(settings.FFmpegSettings);
        Assert.Equal("Descending", settings.UserSettings.SortKind);
    }

    [Fact]
    public void CreatesTheFileOnlyOnChangeAndRestoresTheSourceDefault()
    {
        var extension = VideoExtension.Mp4;
        Assert.Null(_file.Load(elevated: false).UserSettings.OutputExtension);
        Assert.False(File.Exists(_folder.FilePath));

        Assert.True(_file.TrySaveOutput(extension, null));
        using var saved = JsonDocument.Parse(File.ReadAllText(_folder.FilePath));
        Assert.Equal(".mp4", saved.RootElement.GetProperty("UserSettings").GetProperty("OutputExtension").GetString());
        var restarted = new SettingsFile(_folder.Path);
        Assert.Equal(extension, restarted.Load(elevated: false).UserSettings.OutputExtension);

        Assert.True(restarted.TrySaveOutput(null, null));
        Assert.Null(_file.Load(elevated: false).UserSettings.OutputExtension);
    }

    [Fact]
    public void ReplacesAnInvalidWindowSectionOnClose()
    {
        File.WriteAllText(_folder.FilePath, """{"UserSettings":{"SortKind":"Descending"},"WindowSettings":[]}""");
        var window = new WindowSettings(10, 20, 900, 600, EditorDefaults.StandardDpi, true);

        Assert.True(_file.TrySaveWindow(window));
        var saved = _file.Load(elevated: false);
        Assert.Equal(window, saved.WindowSettings);
        Assert.Equal("Descending", saved.UserSettings.SortKind);
    }

    [Fact]
    public void PersistsTheSelectedFolderWithoutChangingTheReleaseOrUserSettings()
    {
        var settings = new
        {
            ffmpegsettings = new { Other = true, DownloadVersion = FFmpegTestFolder.SampleVersion },
            UserSettings = new { OutputExtension = ".mov" },
        };
        File.WriteAllText(_folder.FilePath, JsonSerializer.Serialize(settings));
        var original = _file.Load(elevated: false).FFmpegSettings;
        Assert.NotNull(original);
        Assert.Equal(Version.Parse(FFmpegTestFolder.SampleVersion), original.DownloadVersion);

        Assert.True(_file.TrySaveFFmpegFolder(_folder.Path));
        var restarted = new SettingsFile(_folder.Path).Load(elevated: false);
        Assert.Equal(original with { ExistingFolder = _folder.Path }, restarted.FFmpegSettings);
        Assert.Equal(VideoExtension.Mov, restarted.UserSettings.OutputExtension);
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
        Assert.Equal(_folder.Path, _file.Load(elevated: false).FFmpegSettings?.ExistingFolder);
    }

    [Fact]
    public void WritesOnlyTheTwoNamedSectionsOnFirstChange()
    {
        Assert.True(_file.TrySaveOutput(VideoExtension.Mkv, null));

        using var saved = JsonDocument.Parse(File.ReadAllText(_folder.FilePath));
        var root = saved.RootElement;
        Assert.Equal(2, root.EnumerateObject().Count());
        Assert.Equal(JsonValueKind.Object, root.GetProperty(nameof(FFmpegSettings)).ValueKind);
        Assert.Equal(".mkv", root.GetProperty(nameof(UserSettings)).GetProperty(nameof(UserSettings.OutputExtension)).GetString());
    }

    [Fact]
    public void UpdatesTheExistingKeyAndKeepsOtherValues()
    {
        File.WriteAllText(_folder.FilePath, """{"UserSettings":{"outputExtension":".mov"},"Other":{"Ids":[1,2]},"UserFolder":"Custom"}""");
        Assert.Equal(VideoExtension.Mov, _file.Load(elevated: false).UserSettings.OutputExtension);
        Assert.True(_file.TrySaveOutput(VideoExtension.WebM, null));

        using var saved = JsonDocument.Parse(File.ReadAllText(_folder.FilePath));
        var ids = saved.RootElement.GetProperty("Other").GetProperty("Ids");
        Assert.Equal([1, 2], ids.EnumerateArray().Select(id => id.GetInt32()));
        Assert.Equal("Custom", saved.RootElement.GetProperty("UserFolder").GetString());
        Assert.Equal(VideoExtension.WebM, _file.Load(elevated: false).UserSettings.OutputExtension);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("""{"UserSettings":{"OutputExtension":".mov","outputExtension":".webm"}}""")]
    public void KeepsAnInvalidFileIntact(string json)
    {
        File.WriteAllText(_folder.FilePath, json);
        Assert.Null(_file.Load(elevated: false).UserSettings.OutputExtension);
        Assert.False(_file.TrySaveOutput(VideoExtension.Mkv, null));
        Assert.Equal(json, File.ReadAllText(_folder.FilePath));
    }

    [Theory]
    [InlineData("""{"UserSettings":{"OutputExtension":{"value":".mkv"}}}""")]
    [InlineData("""{"UserSettings":{"OutputExtension":[".mkv"]}}""")]
    [InlineData("""{"UserSettings":{"OutputExtension":"mkv"}}""")]
    [InlineData("""{"UserSettings":{"OutputExtension":".mp4 "}}""")]
    public void ReplacesAnInvalidFileTypeWithAValidChoice(string json)
    {
        File.WriteAllText(_folder.FilePath, json);
        Assert.Null(_file.Load(elevated: false).UserSettings.OutputExtension);
        Assert.True(_file.TrySaveOutput(VideoExtension.Mov, null));
        Assert.Equal(VideoExtension.Mov, _file.Load(elevated: false).UserSettings.OutputExtension);
    }

    [Fact]
    public void FolderAndSortChangesPreserveBothSections()
    {
        const string json = """{"FFmpegSettings":{"TestedVersion":"12.3"},"usersettings":{"OutputExtension":".mov","Other":true}}""";
        File.WriteAllText(_folder.FilePath, json);
        Assert.True(_file.TrySavePreviousPath(_folder.Path));
        Assert.True(_file.TrySaveSortAttribute(SortAttributeEnum.Size));
        Assert.True(_file.TrySaveSortKind(SortKindEnum.Descending));

        var settings = new SettingsFile(_folder.Path).Load(elevated: false);
        var user = settings.UserSettings;
        Assert.Equal(new Version(12, 3), settings.FFmpegSettings?.TestedVersion);
        Assert.Equal(VideoExtension.Mov, user.OutputExtension);
        Assert.Equal(_folder.Path, user.PreviousPath);
        Assert.Equal("Size", user.SortAttribute);
        Assert.Equal("Descending", user.SortKind);
        using var saved = JsonDocument.Parse(File.ReadAllText(_folder.FilePath));
        Assert.True(saved.RootElement.GetProperty("usersettings").GetProperty("Other").GetBoolean());
    }

    [Fact]
    public void InvalidUserChoiceDoesNotDisableFFmpegOrResetTheFolderAndOrder()
    {
        const string json = """{"UserSettings":{"OutputExtension":[".mov"],"SortKind":"Descending","PreviousPath":"D:\\Clips"}}""";
        File.WriteAllText(_folder.FilePath, json);
        var settings = _file.Load(elevated: false);
        var user = settings.UserSettings;
        Assert.NotNull(settings.FFmpegSettings);
        Assert.Null(user.OutputExtension);
        Assert.Equal("Descending", user.SortKind);
        Assert.Equal(@"D:\Clips", user.PreviousPath);
    }

    [Fact]
    public void UpdatingAFlatKeyDoesNotCreateADuplicate()
    {
        File.WriteAllText(_folder.FilePath, """{"UserSettings:SortKind":"Ascending"}""");
        Assert.Equal("Ascending", _file.Load(elevated: false).UserSettings.SortKind);
        Assert.True(_file.TrySaveSortKind(SortKindEnum.Descending));
        Assert.Equal("Descending", _file.Load(elevated: false).UserSettings.SortKind);
    }

    [Fact]
    public void AFailedReplacementLeavesNoTemporaryFile()
    {
        Assert.True(_file.TrySaveOutput(VideoExtension.Mov, null));
        using var locked = File.OpenRead(_folder.FilePath);
        Assert.False(_file.TrySaveOutput(VideoExtension.WebM, null));
        Assert.Equal(VideoExtension.Mov, _file.Load(elevated: false).UserSettings.OutputExtension);
        Assert.Single(Directory.GetFiles(_folder.Path));
    }

    public void Dispose()
    {
        _folder.Dispose();
    }
}
