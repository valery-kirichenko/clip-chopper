using System.Text.Json;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;
using ClipChopper.Domain.Selection;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Saving;

public sealed class AdvancedSavePreferencesTests : IDisposable
{
    private readonly TestSettingsFolder _folder = new();
    private readonly SettingsFile _file;

    public AdvancedSavePreferencesTests()
    {
        _file = new SettingsFile(_folder.Path);
    }

    [Fact]
    public void TargetSizeStaysInTheOpenDraftAndAcceptsEitherDecimalSeparator()
    {
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = preferences.CreateDraft();
        draft.SetVideo(draft.Settings.Video with { Reencode = true });
        draft.SetTargetSize("0,25");
        Assert.Equal(0.25m, draft.Settings.TargetMegabytes);
        Assert.False(preferences.TrySaveAsDefault(draft));
        Assert.Null(preferences.CreateDraft().Settings.TargetMegabytes);

        draft.SetTargetSize("0.25");
        Assert.Equal(0.25m, draft.Settings.TargetMegabytes);
        draft.SetTargetSize("1,2.3");
        Assert.Equal(0m, draft.Settings.TargetMegabytes);
        draft.SetTargetSize(null);
        Assert.Null(draft.Settings.TargetMegabytes);
    }

    [Fact]
    public void OneTimeNamesFollowTheirOwnOutputAndNeverBecomeDefaults()
    {
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = preferences.CreateDraft();
        var source = new FileInfo(Path.Combine(_folder.Path, "Replay.mkv"));
        draft.SetTrimName("Local edit");
        var naming = new NamingSettings("Cut <FILENAME>", "Send <FILENAME>", DuplicateSuffix.Underscore);

        Assert.True(preferences.TrySaveNaming(naming));
        Assert.Equal("Local edit", draft.Settings.ResolveTrimName(source).Stem);
        Assert.Equal("Send Replay", draft.Settings.ResolveShareName(source).Stem);
        draft.SetShareName("Highlights");
        draft.SetShareExtension(VideoExtension.Mov);
        Assert.True(preferences.TrySaveAsDefault(draft));

        var reloaded = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        foreach (var settings in new[] { preferences.Settings, reloaded.Settings })
        {
            Assert.Equal("Cut Replay", settings.ResolveTrimName(source).Stem);
            Assert.Equal("Send Replay", settings.ResolveShareName(source).Stem);
        }
        draft.SetTrimName(null);
        Assert.Equal("Cut Replay", draft.Settings.ResolveTrimName(source).Stem);
        Assert.Equal("Highlights", draft.Settings.ResolveShareName(source).Stem);
    }

    [Theory]
    [InlineData("<FILENAME>")]
    [InlineData("CON")]
    [InlineData("../clip")]
    [InlineData(" ")]
    [InlineData("Round.")]
    [InlineData("Round ")]
    public void InvalidLiteralLeavesTheLastNameIntact(string stem)
    {
        var draft = new AdvancedSavePreferences(_file.LoadAsUser(), _file).CreateDraft();
        draft.SetShareName("Replay");
        Assert.Throws<ArgumentException>(() => draft.SetShareName(stem));
        Assert.Equal("Replay", draft.Settings.ShareName?.Stem);
    }

    [Fact]
    public void LoadingTracksDoesNotApplyAStoredMixToCopiedVideo()
    {
        var app = _file.LoadAsUser() with { AudioSettings = new AudioSettings(AudioMode.Mix) };
        var draft = new AdvancedSavePreferences(app, _file).CreateDraft();
        int[] source = [1, 3];
        draft.LoadAudioTracks(source);
        Assert.Equal(SaveMode.Trim, draft.Settings.Mode);
        Assert.Equal(AudioMode.Copy, draft.ActiveAudioMode);

        draft.SetAudioMode(AudioMode.Copy);
        draft.SelectAudioTracks([]);
        draft.SetVideo(draft.Settings.Video with { Reencode = true });
        Assert.Equal(AudioMode.Mix, draft.ActiveAudioMode);
        Assert.Equal(source, draft.Settings.Audio.StreamIndices);

        int[] selected = [3];
        draft.SelectAudioTracks(selected);
        draft.SetVideo(draft.Settings.Video with { Reencode = false });
        Assert.Equal(AudioMode.Mix, draft.ActiveAudioMode);
        Assert.Equal(selected, draft.Settings.Audio.StreamIndices);
        Assert.Equal(SaveMode.ShareOnly, draft.Settings.Mode);
    }

    [Fact]
    public void ReusingTheSourceListCannotRestoreAnExcludedTrack()
    {
        var draft = new AdvancedSavePreferences(_file.LoadAsUser(), _file).CreateDraft();
        int[] source = [1, 3];
        draft.LoadAudioTracks(source);
        source[1] = 5;
        draft.SetAudioMode(AudioMode.Selected);
        Assert.Equal([1, 3], draft.Settings.Audio.StreamIndices);

        int[] selection = [3];
        draft.SelectAudioTracks(selection);
        selection[0] = 1;
        Assert.Equal([3], draft.Settings.Audio.StreamIndices);
    }

    [Fact]
    public void AudioModesShareTheSelectionUntilTheSourceChanges()
    {
        var draft = new AdvancedSavePreferences(_file.LoadAsUser(), _file).CreateDraft();
        draft.LoadAudioTracks([1, 3]);
        draft.SetAudioMode(AudioMode.Selected);
        int[] selected = [3];
        draft.SelectAudioTracks(selected);
        draft.SetAudioMode(AudioMode.Copy);
        draft.SetAudioMode(AudioMode.Mix);
        Assert.Equal(AudioMode.Mix, draft.ActiveAudioMode);
        Assert.Equal(selected, draft.Settings.Audio.StreamIndices);

        draft.SelectAudioTracks([]);
        draft.SetAudioMode(AudioMode.Copy);
        draft.SetAudioMode(AudioMode.Selected);
        Assert.Equal(AudioMode.Selected, draft.ActiveAudioMode);
        Assert.Equal(Array.Empty<int>(), draft.Settings.Audio.StreamIndices);

        int[] replacement = [2, 5];
        draft.LoadAudioTracks(replacement);
        Assert.Equal(AudioMode.Selected, draft.ActiveAudioMode);
        Assert.Equal(replacement, draft.Settings.Audio.StreamIndices);
    }

    [Fact]
    public void SwitchingVideoCannotAddAnUnrequestedTrimWithTheExcludedAudio()
    {
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = preferences.CreateDraft();
        draft.SetAudioMode(AudioMode.Selected);
        draft.SelectAudioTracks([2]);
        Assert.Equal(SaveMode.ShareOnly, draft.Settings.Mode);

        draft.SetVideo(draft.Settings.Video with { Reencode = true });
        Assert.Equal(SaveMode.ShareOnly, draft.Settings.Mode);
        draft.SetShare(new ShareSettings(SeparateFile: true));
        draft.SetVideo(draft.Settings.Video with { Reencode = false });
        Assert.Equal(SaveMode.TrimAndShare, draft.Settings.Mode);
        Assert.True(preferences.TrySaveAsDefault(draft));

        var restored = new AdvancedSavePreferences(_file.LoadAsUser(), _file).CreateDraft();
        restored.SetAudioMode(AudioMode.Mix);
        restored.SelectAudioTracks([1]);
        Assert.Equal(SaveMode.TrimAndShare, restored.Settings.Mode);
        Assert.Equal([1], restored.Settings.Audio.StreamIndices);
    }

    [Fact]
    public void IncompatibleVideoCannotReplaceTheQuickSaveProfile()
    {
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = preferences.CreateDraft();
        draft.SetVideo(new VideoSettings(true, VideoEncoder.X264) { Preset = "fast", BitrateKbps = 1000 });
        draft.SetShareExtension(VideoExtension.WebM);

        Assert.False(preferences.TrySaveAsDefault(draft));
        Assert.Equal(SaveMode.Trim, preferences.Settings.Mode);
        Assert.False(File.Exists(_folder.FilePath));

        draft.SetEncoder(VideoEncoder.Vp9);
        Assert.True(preferences.TrySaveAsDefault(draft));
        var saved = new AdvancedSavePreferences(_file.LoadAsUser(), _file).Settings;
        Assert.Equal(VideoExtension.WebM, saved.ShareExtension);
        Assert.Equal(VideoEncoder.Vp9, saved.Video.Encoder);
        using var json = JsonDocument.Parse(File.ReadAllText(_folder.FilePath));
        Assert.Equal("libvpx-vp9", json.RootElement.GetProperty("VideoSettings").GetProperty("Encoder").GetString());
    }

    [Fact]
    public void CleanProfileCopiesOneTrimInTheSourceFolderAndContainer()
    {
        var profile = new AdvancedSavePreferences(_file.LoadAsUser(), _file).Settings;

        Assert.Equal(SaveMode.Trim, profile.Mode);
        Assert.Null(profile.OutputExtension);
        Assert.Equal(SaveFolder.Source, profile.OutputFolder);
        Assert.Equal("Trimmed <FILENAME>", profile.Naming.TrimTemplate);
        Assert.False(File.Exists(_folder.FilePath));
    }

    [Theory]
    [InlineData("""{"Encoder":"libx264"}""")]
    [InlineData("""{"Reencode":false}""")]
    [InlineData("""{"Reencode":"broken"}""")]
    [InlineData("""{"Reencode":true,"Encoder":"unknown"}""")]
    public void OnlyAnExplicitValidReencodeChoiceEnablesCompressionInAVideoSection(string video)
    {
        File.WriteAllText(_folder.FilePath, $$"""
            {
              "VideoSettings": {{video}},
              "ShareSettings": { "SeparateFile": true, "UseTrimmedFile": true },
              "NamingSettings": { "TrimTemplate": "Cut <FILENAME>" },
              "AudioSettings": { "Mode": "Copy" }
            }
            """);

        var profile = new AdvancedSavePreferences(_file.LoadAsUser(), _file).Settings;
        Assert.Equal(SaveMode.Trim, profile.Mode);
        Assert.Equal("Cut <FILENAME>", profile.Naming.TrimTemplate);
        Assert.Equal(AudioMode.Copy, profile.Audio.Mode);
    }

    [Fact]
    public void ARejectedEditCannotReplaceTheSavedVideoValues()
    {
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = preferences.CreateDraft();
        const string height = "900";
        const string rate = "48";
        var profile = draft.Settings.Video with { Reencode = true };
        var video = profile.WithValues(height, rate, "1045");
        draft.SetVideo(video);

        Assert.NotEqual(video, preferences.Settings.Video);
        Assert.True(preferences.TrySaveAsDefault(draft));

        draft.SetVideo(video.WithValues(height, rate, string.Empty));
        Assert.False(preferences.TrySaveAsDefault(draft));
        Assert.Equal(video, preferences.Settings.Video);

        var file = new SettingsFile(_folder.Path);
        var restarted = new AdvancedSavePreferences(file.LoadAsUser(), file);
        Assert.Equal(video, restarted.CreateDraft().Settings.Video);
    }

    [Fact]
    public void OutputFlagsAloneDoNotEnableCompression()
    {
        File.WriteAllText(_folder.FilePath, """{"ShareSettings":{"SeparateFile":true,"UseTrimmedFile":true}}""");
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        Assert.Equal(SaveMode.Trim, preferences.Settings.Mode);
    }

    [Theory]
    [InlineData(true, SaveMode.TrimAndShare)]
    [InlineData(false, SaveMode.ShareOnly)]
    public void OlderProfilesKeepTheFileChoiceAfterRestart(bool separate, SaveMode expected)
    {
        var profile = new
        {
            VideoSettings = new { Reencode = true, Encoder = "libx264", Preset = "fast" },
            ShareSettings = new { SeparateFile = separate, UseTrimmedFile = true },
            AudioSettings = new { Mode = "Selected" },
        };
        File.WriteAllText(_folder.FilePath, JsonSerializer.Serialize(profile));
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        Assert.Equal(expected, preferences.Settings.Mode);
        Assert.True(preferences.TrySaveAsDefault(preferences.CreateDraft()));

        var file = new SettingsFile(_folder.Path);
        var restarted = new AdvancedSavePreferences(file.LoadAsUser(), file).Settings;
        Assert.Equal(expected, restarted.Mode);
        Assert.Equal(profile.VideoSettings.Encoder, restarted.Video.Encoder.Name);
        Assert.Equal(profile.VideoSettings.Preset, restarted.Video.Preset);
        Assert.Equal(AudioMode.Selected, restarted.Audio.Mode);
    }

    [Fact]
    public void SwitchingEncoderKeepsACompatiblePresetAndUsesTheConfiguredFallbackOtherwise()
    {
        const string manual = "fast";
        const string fallback = "p6";
        var app = _file.LoadAsUser() with
        {
            VideoSettings = new VideoSettings(true, VideoEncoder.X264) { Preset = manual, Height = 720 },
            VideoPresets = new VideoPresets("slower", fallback),
        };
        var preferences = new AdvancedSavePreferences(app, _file);

        var draft = preferences.CreateDraft();
        draft.SetEncoder(VideoEncoder.X265);
        Assert.Equal(manual, draft.Settings.Video.Preset);
        draft.SetEncoder(VideoEncoder.HevcNvenc);
        Assert.True(preferences.TrySaveAsDefault(draft));

        var saved = _file.LoadAsUser().VideoSettings;
        Assert.Equal(VideoEncoder.HevcNvenc, saved.Encoder);
        Assert.Equal(fallback, saved.Preset);
        Assert.Equal(app.VideoSettings.Height, saved.Height);
    }

    [Fact]
    public void KeepAsIsOverridesTheShareChoiceWithoutChangingIt()
    {
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = preferences.CreateDraft();
        draft.SetVideo(draft.Settings.Video with { Reencode = true });
        Assert.Equal(SaveMode.TrimAndShare, draft.Settings.Mode);

        draft.SetShare(draft.Settings.Share with { SeparateFile = false });
        Assert.Equal(SaveMode.ShareOnly, draft.Settings.Mode);
        draft.SetVideo(draft.Settings.Video with { Reencode = false });
        Assert.Equal(SaveMode.Trim, draft.Settings.Mode);

        Assert.True(preferences.TrySaveAsDefault(draft));
        var restarted = new AdvancedSavePreferences(_file.LoadAsUser(), _file).CreateDraft();
        Assert.Equal(SaveMode.Trim, restarted.Settings.Mode);
        restarted.SetVideo(restarted.Settings.Video with { Reencode = true });
        Assert.Equal(SaveMode.ShareOnly, restarted.Settings.Mode);
        restarted.SetShare(restarted.Settings.Share with { SeparateFile = true });
        Assert.Equal(SaveMode.TrimAndShare, restarted.Settings.Mode);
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
        draft.SetShareExtension(VideoExtension.WebM);
        draft.SetOutputExtension(VideoExtension.Mkv);
        draft.SetOutputFolder(SaveFolder.FromPath(_folder.Path));
        draft.SetShare(original.Share with { SeparateFile = !original.Share.SeparateFile });
        draft.SetAudioMode(AudioMode.Mix);
        draft.SelectAudioTracks([1, 3]);

        Assert.Equal(original, preferences.Settings);
        Assert.Equal(original, preferences.CreateDraft().Settings);
        Assert.Equal(before, File.ReadAllText(_folder.FilePath));
        Assert.True(preferences.TrySaveAsDefault(draft));
        Assert.Equal([1, 3], draft.Settings.Audio.StreamIndices);
        var expected = draft.Settings with
        {
            Video = draft.Settings.Video with { Height = 720 },
            Audio = new AudioSelection(AudioMode.Mix, null),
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
        draft.SetOutputFolder(SaveFolder.FromPath(_folder.Path));
        draft.SetOutputExtension(VideoExtension.Mkv);
        draft.SetAudioMode(AudioMode.Selected);
        draft.SelectAudioTracks([]);
        draft.SetShare(original.Share with { SeparateFile = !original.Share.SeparateFile });
        using (File.OpenRead(_folder.FilePath))
        {
            Assert.False(preferences.TrySaveAsDefault(draft));
        }

        Assert.Equal(original, preferences.Settings);
        Assert.Equal(before, File.ReadAllText(_folder.FilePath));
        Assert.Equal(original, new AdvancedSavePreferences(_file.LoadAsUser(), _file).Settings);
        Assert.True(preferences.TrySaveAsDefault(draft));
        Assert.Equal(draft.Settings, preferences.Settings);
        Assert.Equal(draft.Settings, new AdvancedSavePreferences(_file.LoadAsUser(), _file).Settings);
    }

    [Fact]
    public void RepairingTheSettingsFileAllowsTheSameDraftToBeSaved()
    {
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = preferences.CreateDraft();
        draft.SetOutputExtension(VideoExtension.Mov);
        Assert.True(preferences.TrySaveAsDefault(draft));
        var original = preferences.Settings;
        var previous = File.ReadAllText(_folder.FilePath);
        draft.SetOutputExtension(VideoExtension.Mkv);
        File.WriteAllText(_folder.FilePath, "{");

        Assert.False(preferences.TrySaveAsDefault(draft));
        Assert.Equal("{", File.ReadAllText(_folder.FilePath));
        File.WriteAllText(_folder.FilePath, previous);
        Assert.Equal(original, preferences.Settings);
        Assert.Equal(VideoExtension.Mov, _file.LoadAsUser().UserSettings.Saving.OutputExtension);

        Assert.True(preferences.TrySaveAsDefault(draft));
        Assert.Equal(VideoExtension.Mkv, new SettingsFile(_folder.Path).LoadAsUser().UserSettings.Saving.OutputExtension);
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
        draft.SetOutputFolder(SaveFolder.FromPath(_folder.Path));
        draft.SetAudioMode(AudioMode.Selected);
        draft.SelectAudioTracks([2]);
        draft.SetVideo(draft.Settings.Video with { Reencode = true });
        draft.SetShareExtension(VideoExtension.Mov);
        draft.SetShare(new ShareSettings(SeparateFile: false));
        Assert.True(preferences.TrySaveNaming(new NamingSettings("Cut <FILENAME>", "Share <FILENAME>", DuplicateSuffix.Underscore)));
        Assert.True(preferences.TrySaveAsDefault(draft));
        Assert.Equal(720, draft.Settings.Video.Height);

        Assert.True(preferences.TrySetHistoryEnabled(true));
        Assert.True(_file.LoadAsUser().UserSettings.Saving.SaveHistoryEnabled);
        Assert.Equal(defaults.UserSettings, preferences.TryResetPreferences());
        Assert.Equal(SaveMode.Trim, preferences.Settings.Mode);
        Assert.Null(preferences.Settings.HistoryDirectory);
        Assert.False(_file.LoadAsUser().UserSettings.Saving.SaveHistoryEnabled);
        var expected = new AdvancedSavePreferences(defaults, _file);
        Assert.Equal(expected.Settings, preferences.Settings);
        Assert.Equal(defaults.NamingSettings, preferences.CreateDraft().Settings.Naming);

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
        Assert.Equal(SaveMode.Trim, new AdvancedSavePreferences(restarted, _file).Settings.Mode);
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
    public void AFailedHistoryChangeKeepsThePreviousChoiceUntilRetry()
    {
        File.WriteAllText(_folder.FilePath, """{"UserSettings":{"Saving":{"OutputExtension":".mkv"}}}""");
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = preferences.CreateDraft();
        using (File.OpenRead(_folder.FilePath))
        {
            Assert.False(preferences.TrySetHistoryEnabled(true));
            Assert.Null(preferences.Settings.HistoryDirectory);
            Assert.Null(draft.Settings.HistoryDirectory);
        }

        Assert.False(_file.LoadAsUser().UserSettings.Saving.SaveHistoryEnabled);
        Assert.True(preferences.TrySetHistoryEnabled(true));
        Assert.Equal(_folder.Path, draft.Settings.HistoryDirectory);
        Assert.True(preferences.TrySaveAsDefault(draft));
        Assert.True(_file.LoadAsUser().UserSettings.Saving.SaveHistoryEnabled);
        Assert.True(preferences.TrySetHistoryEnabled(false));
        Assert.Null(draft.Settings.HistoryDirectory);
    }

    [Fact]
    public void FailedResetPreservesTheCurrentProfileAndHistoryChoice()
    {
        File.WriteAllText(_folder.FilePath, """{"UserSettings":{"Saving":{"OutputExtension":".mkv"}}}""");
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        Assert.True(preferences.TrySetHistoryEnabled(true));
        var saved = File.ReadAllText(_folder.FilePath);
        using (File.OpenRead(_folder.FilePath))
        {
            var before = preferences.Settings;
            Assert.Null(preferences.TryResetPreferences());
            Assert.Equal(before, preferences.Settings);
            Assert.Equal(_folder.Path, preferences.Settings.HistoryDirectory);
        }

        Assert.Equal(saved, File.ReadAllText(_folder.FilePath));
        Assert.NotNull(preferences.TryResetPreferences());
        Assert.Null(preferences.Settings.HistoryDirectory);
    }

    public void Dispose() => _folder.Dispose();
}
