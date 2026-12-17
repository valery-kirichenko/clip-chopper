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
        var app = _file.Load() with
        {
            VideoSettings = new VideoSettings(true, "libx264") { Preset = manual, Height = 720 },
            VideoPresets = new VideoPresets("slower", fallback),
        };
        var preferences = new AdvancedSavePreferences(app, _file);

        preferences.SetEncoder("libx265");
        Assert.Equal(manual, preferences.Settings.Video.Preset);
        preferences.SetEncoder("hevc_nvenc");

        var saved = _file.Load().VideoSettings;
        Assert.Equal("hevc_nvenc", saved.Encoder);
        Assert.Equal(fallback, saved.Preset);
        Assert.Equal(app.VideoSettings.Height, saved.Height);
    }

    [Fact]
    public void CropAndCopyOverrideTheShareChoiceWithoutChangingIt()
    {
        var preferences = new AdvancedSavePreferences(_file.Load(), _file);
        preferences.SetVideo(preferences.Settings.Video with { Reencode = true });
        preferences.SetShare(new ShareSettings(SeparateFile: true, UseTrimmedFile: true));
        Assert.Equal(SaveMode.ShareFromTrim, preferences.Settings.Mode(crop: false));

        preferences.SetShare(preferences.Settings.Share with { SeparateFile = false });
        Assert.Equal(SaveMode.Crop, preferences.Settings.Mode(crop: true));
        Assert.Equal(SaveMode.ShareOnly, preferences.Settings.Mode(crop: false));
        preferences.SetVideo(preferences.Settings.Video with { Reencode = false });
        Assert.Equal(SaveMode.Trim, preferences.Settings.Mode(crop: false));

        var restarted = new AdvancedSavePreferences(_file.Load(), _file);
        restarted.SetVideo(restarted.Settings.Video with { Reencode = true });
        restarted.SetShare(restarted.Settings.Share with { SeparateFile = true });
        Assert.Equal(SaveMode.ShareFromTrim, restarted.Settings.Mode(crop: false));
    }

    [Fact]
    public void SavingShareOptionsDoesNotClearAFailedFolderChange()
    {
        var preferences = new AdvancedSavePreferences(_file.Load(), _file);
        preferences.SetOutputExtension(VideoExtension.Mkv);
        using (File.OpenRead(_folder.FilePath))
        {
            preferences.SetOutputFolder(_folder.Path);
            Assert.True(preferences.HasUnsavedOutput);
            Assert.Equal(_folder.Path, preferences.Settings.OutputFolder);
        }

        var share = preferences.Settings.Share;
        preferences.SetShare(share with { SeparateFile = !share.SeparateFile });
        Assert.Equal(preferences.Settings.Share, _file.Load().ShareSettings);
        Assert.True(preferences.HasUnsavedOutput);

        preferences.SetOutputFolder(_folder.Path);
        Assert.False(preferences.HasUnsavedOutput);
        var saved = _file.Load().UserSettings;
        Assert.Equal(_folder.Path, saved.OutputFolder);
        Assert.Equal(VideoExtension.Mkv, saved.OutputExtension);
    }

    public void Dispose() => _folder.Dispose();
}
