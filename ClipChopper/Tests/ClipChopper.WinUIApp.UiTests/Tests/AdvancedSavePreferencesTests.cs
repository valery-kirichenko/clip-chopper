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

        var draft = preferences.CreateDraft();
        draft.SetEncoder("libx265");
        Assert.Equal(manual, draft.Settings.Video.Preset);
        draft.SetEncoder("hevc_nvenc");
        Assert.True(preferences.TrySaveAsDefault(draft));

        var saved = _file.LoadAsUser().VideoSettings;
        Assert.Equal("hevc_nvenc", saved.Encoder);
        Assert.Equal(fallback, saved.Preset);
        Assert.Equal(app.VideoSettings.Height, saved.Height);
    }

    [Fact]
    public void KeepAsIsOverridesTheShareChoiceWithoutChangingIt()
    {
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = preferences.CreateDraft();
        draft.SetVideo(draft.Settings.Video with { Reencode = true });
        draft.SetShare(new ShareSettings(SeparateFile: true, UseTrimmedFile: true));
        Assert.Equal(SaveMode.ShareFromTrim, draft.Settings.Mode);

        draft.SetShare(draft.Settings.Share with { SeparateFile = false });
        Assert.Equal(SaveMode.ShareOnly, draft.Settings.Mode);
        draft.SetVideo(draft.Settings.Video with { Reencode = false });
        Assert.Equal(SaveMode.Trim, draft.Settings.Mode);

        Assert.True(preferences.TrySaveAsDefault(draft));
        var restarted = new AdvancedSavePreferences(_file.LoadAsUser(), _file).CreateDraft();
        restarted.SetVideo(restarted.Settings.Video with { Reencode = true });
        restarted.SetShare(restarted.Settings.Share with { SeparateFile = true });
        Assert.Equal(SaveMode.ShareFromTrim, restarted.Settings.Mode);
    }

    [Fact]
    public void OnlyAnExplicitDefaultChangesQuickSaveAndItNeverIncludesTrackNumbers()
    {
        File.WriteAllText(_folder.FilePath, """
            {
              "UserSettings": {
                "Editor": { "StartupVolume": 17 },
                "Saving": { "SaveHistoryEnabled": true, "Other": "keep" }
              },
              "UserSettings:Saving:OutputExtension": ".mov",
              "VideoSettings:Height": 480,
              "AudioSettings": { "Mode": "Copy" }
            }
            """);
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var original = preferences.Settings;
        var before = File.ReadAllText(_folder.FilePath);
        var draft = preferences.CreateDraft();
        draft.SetVideo(original.Video with { Height = 720 });
        draft.SetOutputExtension(VideoExtension.Mkv);
        draft.SetOutputFolder(_folder.Path);
        draft.SetShare(original.Share with { SeparateFile = !original.Share.SeparateFile });
        draft.SetAudioMode(AudioMode.MixSelected);
        draft.SelectTracks([1, 3]);
        draft.SetNaming(original.Naming with { TrimTemplate = "Cut <FILENAME>" });

        Assert.Equal(original, preferences.Settings);
        Assert.Equal(original, preferences.CreateDraft().Settings);
        Assert.Equal(before, File.ReadAllText(_folder.FilePath));
        Assert.True(preferences.TrySaveAsDefault(draft));
        Assert.Equal([1, 3], draft.Settings.Audio.StreamIndices);
        var expected = draft.Settings with
        {
            Video = draft.Settings.Video with { Height = 720 },
            Audio = new AudioSelection(AudioMode.MixSelected, []),
        };
        Assert.Equal(expected, preferences.Settings);
        draft.Settings.Video.Height = 1080;
        Assert.Equal(720, preferences.Settings.Video.Height);

        var app = new SettingsFile(_folder.Path).LoadAsUser();
        Assert.Equal(17, app.UserSettings.Editor.StartupVolume);
        Assert.True(app.UserSettings.Saving.SaveHistoryEnabled);
        Assert.Equal(expected, new AdvancedSavePreferences(app, _file).Settings);
        using var saved = JsonDocument.Parse(File.ReadAllText(_folder.FilePath));
        Assert.Equal("keep", saved.RootElement.GetProperty("UserSettings").GetProperty("Saving").GetProperty("Other").GetString());
        Assert.False(saved.RootElement.GetProperty("AudioSettings").TryGetProperty("StreamIndices", out _));
    }

    [Fact]
    public void FailedReplacementKeepsTheWholeProfileAndAllowsRetry()
    {
        File.WriteAllText(_folder.FilePath, """{"UserSettings":{"Saving":{"OutputExtension":".mov"}}}""");
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var original = preferences.Settings;
        var before = File.ReadAllText(_folder.FilePath);
        var draft = preferences.CreateDraft();
        draft.SetVideo(original.Video with { Reencode = !original.Video.Reencode });
        draft.SetOutputFolder(_folder.Path);
        draft.SetOutputExtension(VideoExtension.Mkv);
        draft.SetAudioMode(AudioMode.Selected);
        draft.SetShare(original.Share with { SeparateFile = !original.Share.SeparateFile });
        using (File.OpenRead(_folder.FilePath))
        {
            Assert.False(preferences.TrySaveAsDefault(draft));
        }

        Assert.Equal(original, preferences.Settings);
        Assert.Equal(before, File.ReadAllText(_folder.FilePath));
        Assert.True(preferences.TrySaveAsDefault(draft));
        Assert.Equal(draft.Settings, preferences.Settings);
        Assert.Equal(draft.Settings, new AdvancedSavePreferences(_file.LoadAsUser(), _file).Settings);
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
        var draft = preferences.CreateDraft();
        draft.SetOutputExtension(VideoExtension.Mkv);
        draft.SetOutputFolder(_folder.Path);
        draft.SetAudioMode(AudioMode.Selected);
        draft.SelectTracks([2]);
        draft.SetShare(new ShareSettings(false, true));
        draft.SetNaming(new NamingSettings("Cut <FILENAME>", "Share <FILENAME>", DuplicateSuffix.Underscore));
        Assert.True(preferences.TrySaveAsDefault(draft));
        draft.SetNaming(draft.Settings.Naming with { TrimTemplate = "<UNKNOWN>" });
        Assert.NotNull(draft.NamingError);
        Assert.Equal(720, draft.Settings.Video.Height);

        preferences.SetHistoryEnabled(true);
        Assert.True(_file.LoadAsUser().UserSettings.Saving.SaveHistoryEnabled);
        Assert.Equal(defaults.UserSettings, preferences.TryResetPreferences());
        Assert.Null(preferences.Settings.HistoryDirectory);
        Assert.False(_file.LoadAsUser().UserSettings.Saving.SaveHistoryEnabled);
        var expected = new AdvancedSavePreferences(defaults, _file);
        Assert.Equal(expected.Settings, preferences.Settings);
        Assert.Null(preferences.CreateDraft().NamingError);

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
        var draft = preferences.CreateDraft();
        draft.SetOutputExtension(VideoExtension.Mov);
        Assert.False(preferences.TrySaveAsDefault(draft));

        Assert.NotNull(preferences.TryResetPreferences());
        Assert.True(preferences.TrySaveAsDefault(draft));
        var restarted = new SettingsFile(_folder.Path).LoadAsUser().UserSettings;
        Assert.Equal(VideoExtension.Mov, restarted.Saving.OutputExtension);
        Assert.Equal(@"D:\Videos", restarted.Files.PreviousPath);
    }

    [Fact]
    public void ResetClearsThePendingHistoryChangeAfterAWriteFailure()
    {
        File.WriteAllText(_folder.FilePath, """{"UserSettings":{"Saving":{"OutputExtension":".mkv"}}}""");
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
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
        File.WriteAllText(_folder.FilePath, """{"UserSettings":{"Saving":{"OutputExtension":".mkv"}}}""");
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var saved = File.ReadAllText(_folder.FilePath);
        using (File.OpenRead(_folder.FilePath))
        {
            preferences.SetHistoryEnabled(true);
            var before = preferences.Settings;
            Assert.Null(preferences.TryResetPreferences());
            Assert.Equal(before, preferences.Settings);
            Assert.True(preferences.HasUnsavedOutput);
        }

        Assert.Equal(saved, File.ReadAllText(_folder.FilePath));
        Assert.NotNull(preferences.TryResetPreferences());
        Assert.False(preferences.HasUnsavedOutput);
    }

    public void Dispose() => _folder.Dispose();
}
