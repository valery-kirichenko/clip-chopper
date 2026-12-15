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
    public void SaveUsesTheCurrentFileTypeWhileAdvancedSaveIsOpenAndAfterItCloses()
    {
        const string fileType = "MKV";
        using var app = _clip.OpenInApp();
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Output");
        advanced.ChooseFileType(fileType);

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
