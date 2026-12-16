using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

[Collection("UI")]
public sealed class AdvancedSaveTests
{
    private readonly TestClipFixture _clip;

    public AdvancedSaveTests(TestClipFixture clip)
    {
        _clip = clip;
    }

    [UiFact]
    public void ReusesOneWindowWhileTheEditorStaysAvailable()
    {
        using var app = _clip.OpenInApp();
        var advanced = app.OpenAdvancedSave();

        const string videoHeading = "Video quality";
        const string audioHeading = "Audio tracks";
        Assert.True(advanced.ShowsOnlyHeading(videoHeading, audioHeading));
        Assert.False(advanced.HasSaveButton);

        advanced.SelectTab("Audio");
        Assert.True(advanced.ShowsOnlyHeading(audioHeading, videoHeading));

        advanced.SelectTab("Output");
        Assert.True(advanced.IsFileTypeSelected("Same as source"));
        Assert.True(advanced.ShowsOnlyHeading("Output file", audioHeading));
        Assert.False(advanced.HasSaveButton);

        app.Page.SeekTo(TestClipFixture.StartMs);
        app.Page.MarkStart(TestClipFixture.StartMs);
        var reopened = app.OpenAdvancedSave();

        Assert.Equal(advanced.Handle, reopened.Handle);
        Assert.True(app.CloseMainWindow(), "Closing the main window must exit the app.");
    }

    [UiFact]
    public void ReencodeShowsTheEncoderPresetAndSizeControls()
    {
        using var app = _clip.OpenInApp();
        var advanced = app.OpenAdvancedSave();

        advanced.SelectOption("Re-encode (slower)...");

        Assert.True(advanced.HasControl("Encoder"));
        Assert.True(advanced.HasControl("Preset"));
        Assert.True(advanced.HasControl("Bitrate"));
        Assert.True(advanced.HasControl("FileSize"));
    }

    [UiFact]
    public void AudioOffersMixingAndTrackSelection()
    {
        using var app = _clip.OpenInApp();
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Audio");

        advanced.SelectOption("Mix all tracks together");
        advanced.SelectOption("Keep only selected tracks...");

        Assert.True(advanced.HasControl("SelectAllTracks"));
        Assert.True(advanced.HasControl("Tracks"));
        advanced.ToggleAllTracks();
        Assert.True(advanced.IsFirstTrackSelected());
        advanced.ToggleAllTracks();
        Assert.False(advanced.IsFirstTrackSelected());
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
            Assert.True(advanced.IsFileTypeSelected("Same as source"));
            Assert.False(File.Exists(settings.FilePath));
            advanced.SelectOption(fileType);
            Assert.True(app.CloseMainWindow(), "Closing the main window must exit the app.");
        }

        using var restarted = _clip.OpenInAppWithSettings(settings.Path);
        var picker = restarted.OpenPicker(PickerButton.SaveClip);
        var selectedType = picker.ReadFileType();
        picker.Cancel();
        Assert.Contains("*.mkv", selectedType, StringComparison.OrdinalIgnoreCase);

        var restored = restarted.OpenAdvancedSave();
        restored.SelectTab("Output");
        Assert.True(restored.IsFileTypeSelected(fileType));
    }

    [UiFact]
    public void WarnsAboutAnUnsavedChoiceAfterReopeningOutput()
    {
        const string invalid = "{";
        using var settings = new TestSettingsFolder();
        using var app = _clip.OpenInAppWithSettings(settings.Path);
        File.WriteAllText(settings.FilePath, invalid);
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Output");
        advanced.SelectOption("MKV");
        Assert.True(advanced.HasControl("SaveError"));
        advanced.Close();
        Assert.Equal(invalid, File.ReadAllText(settings.FilePath));
        File.Delete(settings.FilePath);

        var reopened = app.OpenAdvancedSave();
        reopened.SelectTab("Output");
        Assert.True(reopened.IsFileTypeSelected("MKV"));
        Assert.True(reopened.HasControl("SaveError"));
        Assert.False(File.Exists(settings.FilePath));
        reopened.SelectOption("MOV");
        Assert.True(reopened.HasControl("SaveHint"));
        Assert.True(File.Exists(settings.FilePath));
    }

    [UiFact]
    public void SaveUsesTheCurrentFileTypeWhileAdvancedSaveIsOpenAndAfterItCloses()
    {
        const string fileType = "MKV";
        using var app = _clip.OpenInApp();
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Output");
        advanced.SelectOption(fileType);

        var current = app.OpenPicker(PickerButton.SaveClip);
        var currentType = current.ReadFileType();
        current.Cancel();
        Assert.Contains("*.mkv", currentType, StringComparison.OrdinalIgnoreCase);
        advanced.Close();

        var picker = app.OpenPicker(PickerButton.SaveClip);
        var selectedType = picker.ReadFileType();
        picker.Cancel();

        Assert.Equal(currentType, selectedType);
        var reopened = app.OpenAdvancedSave();
        reopened.SelectTab("Output");
        Assert.True(reopened.IsFileTypeSelected(fileType));
    }
}
