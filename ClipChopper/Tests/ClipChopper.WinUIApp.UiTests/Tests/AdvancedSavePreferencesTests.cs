using System.Text.Json;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class AdvancedSavePreferencesTests : IDisposable
{
    private readonly TestSettingsFolder _folder = new();
    private readonly SettingsFile _file;

    public AdvancedSavePreferencesTests()
    {
        _file = new SettingsFile(_folder.Path);
    }

    [Fact]
    public void SwitchingEncoderKeepsACompatiblePresetAndUsesTheConfiguredFallbackOtherwise()
    {
        const string manual = "fast";
        const string fallback = "p6";
        var app = _file.LoadAsUser() with
        {
            VideoSettings = new VideoSettings(true, "libx264") { Preset = manual, Height = 720 },
            VideoPresets = new VideoPresets("slower", fallback),
        };
        var preferences = new AdvancedSavePreferences(app, _file);

        preferences.SetEncoder("libx265");
        Assert.Equal(manual, preferences.Settings.Video.Preset);
        preferences.SetEncoder("hevc_nvenc");

        var saved = _file.LoadAsUser().VideoSettings;
        Assert.Equal("hevc_nvenc", saved.Encoder);
        Assert.Equal(fallback, saved.Preset);
        Assert.Equal(app.VideoSettings.Height, saved.Height);
    }

    [Fact]
    public void KeepAsIsOverridesTheShareChoiceWithoutChangingIt()
    {
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        preferences.SetVideo(preferences.Settings.Video with { Reencode = true });
        preferences.SetShare(new ShareSettings(SeparateFile: true, UseTrimmedFile: true));
        Assert.Equal(SaveMode.ShareFromTrim, preferences.Settings.Mode);

        preferences.SetShare(preferences.Settings.Share with { SeparateFile = false });
        Assert.Equal(SaveMode.ShareOnly, preferences.Settings.Mode);
        preferences.SetVideo(preferences.Settings.Video with { Reencode = false });
        Assert.Equal(SaveMode.Trim, preferences.Settings.Mode);

        var restarted = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        restarted.SetVideo(restarted.Settings.Video with { Reencode = true });
        restarted.SetShare(restarted.Settings.Share with { SeparateFile = true });
        Assert.Equal(SaveMode.ShareFromTrim, restarted.Settings.Mode);
    }

    [Fact]
    public void SavingShareOptionsDoesNotClearAFailedFolderChange()
    {
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        preferences.SetOutputExtension(VideoExtension.Mkv);
        using (File.OpenRead(_folder.FilePath))
        {
            preferences.SetOutputFolder(_folder.Path);
            Assert.True(preferences.HasUnsavedOutput);
            Assert.Equal(_folder.Path, preferences.Settings.OutputFolder);
        }

        var share = preferences.Settings.Share;
        preferences.SetShare(share with { SeparateFile = !share.SeparateFile });
        Assert.Equal(preferences.Settings.Share, _file.LoadAsUser().ShareSettings);
        Assert.True(preferences.HasUnsavedOutput);

        preferences.SetOutputFolder(_folder.Path);
        Assert.False(preferences.HasUnsavedOutput);
        var saved = _file.LoadAsUser().UserSettings.Saving;
        Assert.Equal(_folder.Path, saved.OutputFolder);
        Assert.Equal(VideoExtension.Mkv, saved.OutputExtension);
    }

    [Fact]
    public void ResetRestoresTheEmbeddedProfileNowAndAfterRestart()
    {
        var defaults = _file.LoadAsUser();
        File.WriteAllText(_folder.FilePath, """
            {
              "VideoPresets": { "Cpu": "fast", "Nvenc": "p6" },
              "VideoSettings:Height": 720,
              "UserSettings:Files:SortKind": "Descending",
              "UserSettings": {
                "Files": { "Extra": "first" },
                "Editor": { "Extra": "second", "StartupVolume": 0 },
                "Editor:PreciseSeeking": "Always",
                "Saving": { "Extra": "third" }
              },
              "Other": "keep"
            }
            """);
        Assert.True(_file.TrySavePreviousPath(_folder.Path));
        Assert.True(_file.TrySaveFFmpegFolder(_folder.Path));
        Assert.True(_file.TrySaveWindow(new WindowSettings(10, 20, 800, 600, 96, false)));
        Assert.True(_file.TrySaveSortAttribute(SortAttributeEnum.Size));
        var app = _file.LoadAsUser();
        Assert.Equal(SortKindEnum.Descending, app.UserSettings.Files.Order);
        Assert.Equal(0, app.UserSettings.Editor.StartupVolume);
        Assert.Equal(SeekingMode.Always, app.UserSettings.Editor.PreciseSeeking);
        var preferences = new AdvancedSavePreferences(app, _file);
        preferences.SetOutputExtension(VideoExtension.Mkv);
        preferences.SetOutputFolder(_folder.Path);
        preferences.SetAudioMode(AudioMode.Selected);
        preferences.SelectTracks([2]);
        preferences.SetShare(new ShareSettings(false, true));
        preferences.SetNaming(new NamingSettings("Cut <FILENAME>", "Share <FILENAME>", DuplicateSuffix.Underscore));
        preferences.SaveNaming();
        preferences.SetNaming(preferences.Settings.Naming with { TrimTemplate = "<UNKNOWN>" });
        Assert.NotNull(preferences.NamingError);
        Assert.Equal(720, preferences.Settings.Video.Height);

        preferences.SetHistoryEnabled(true);
        Assert.True(_file.LoadAsUser().UserSettings.Saving.SaveHistoryEnabled);
        Assert.Equal(defaults.UserSettings, preferences.TryResetPreferences());
        Assert.Null(preferences.Settings.HistoryDirectory);
        Assert.False(_file.LoadAsUser().UserSettings.Saving.SaveHistoryEnabled);
        var expected = new AdvancedSavePreferences(defaults, _file);
        expected.SelectTracks(preferences.Settings.Audio.StreamIndices);
        Assert.Equal([2], preferences.Settings.Audio.StreamIndices);
        Assert.Equal(expected.Settings, preferences.Settings);
        Assert.Null(preferences.NamingError);
        preferences.SaveNaming();

        var restarted = new SettingsFile(_folder.Path).LoadAsUser();
        var expectedApp = defaults with
        {
            UserSettings = defaults.UserSettings with
            {
                Files = defaults.UserSettings.Files with { PreviousPath = _folder.Path },
            },
            FFmpegSettings = app.FFmpegSettings,
            WindowSettings = app.WindowSettings,
        };
        Assert.Equal(expectedApp, restarted);
        Assert.Equal(_folder.Path, restarted.FFmpegSettings?.ExistingFolder);
        using var saved = JsonDocument.Parse(File.ReadAllText(_folder.FilePath));
        Assert.Equal("keep", saved.RootElement.GetProperty("Other").GetString());
        var user = saved.RootElement.GetProperty("UserSettings");
        Assert.Equal("first", user.GetProperty("Files").GetProperty("Extra").GetString());
        Assert.Equal("second", user.GetProperty("Editor").GetProperty("Extra").GetString());
        Assert.Equal("third", user.GetProperty("Saving").GetProperty("Extra").GetString());
    }

    [Fact]
    public void ResetLetsTheUserSaveAgainAfterDamageToOneGroup()
    {
        File.WriteAllText(_folder.FilePath, """
            {
              "UserSettings": {
                "Saving": false,
                "Files": { "PreviousPath": "D:\\Videos" }
              }
            }
            """);
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        Assert.False(_file.TrySaveOutput(VideoExtension.Mov, null));

        Assert.NotNull(preferences.TryResetPreferences());
        Assert.True(_file.TrySaveOutput(VideoExtension.Mov, null));
        var restarted = new SettingsFile(_folder.Path).LoadAsUser().UserSettings;
        Assert.Equal(VideoExtension.Mov, restarted.Saving.OutputExtension);
        Assert.Equal(@"D:\Videos", restarted.Files.PreviousPath);
    }

    [Fact]
    public void ResetClearsThePendingHistoryChangeAfterAWriteFailure()
    {
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        preferences.SetOutputExtension(VideoExtension.Mkv);
        using (File.OpenRead(_folder.FilePath))
        {
            preferences.SetHistoryEnabled(true);
            Assert.True(preferences.HasUnsavedOutput);
        }

        Assert.NotNull(preferences.TryResetPreferences());
        Assert.Null(preferences.Settings.HistoryDirectory);
        Assert.False(preferences.HasUnsavedOutput);
    }

    [Fact]
    public void FailedResetPreservesTheCurrentProfileAndUnsavedChanges()
    {
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        preferences.SetOutputExtension(VideoExtension.Mkv);
        var saved = File.ReadAllText(_folder.FilePath);
        using (File.OpenRead(_folder.FilePath))
        {
            preferences.SetAudioMode(AudioMode.Copy);
            preferences.SetVideo(preferences.Settings.Video with { Height = 720 });
            preferences.SetOutputFolder(_folder.Path);
            var before = preferences.Settings;
            Assert.Null(preferences.TryResetPreferences());
            Assert.Equal(before, preferences.Settings);
            Assert.True(preferences.HasUnsavedAudio);
            Assert.True(preferences.HasUnsavedVideo);
            Assert.True(preferences.HasUnsavedOutput);
        }

        Assert.Equal(saved, File.ReadAllText(_folder.FilePath));
        Assert.NotNull(preferences.TryResetPreferences());
        Assert.False(preferences.HasUnsavedAudio);
        Assert.False(preferences.HasUnsavedVideo);
        Assert.False(preferences.HasUnsavedOutput);
    }

    public void Dispose() => _folder.Dispose();
}
