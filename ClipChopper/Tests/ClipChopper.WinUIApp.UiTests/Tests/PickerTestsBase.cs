using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public abstract class PickerTestsBase
{
    private readonly TestClipFixture _clip;

    protected PickerTestsBase(TestClipFixture clip)
    {
        _clip = clip;
    }

    protected void AssertPickerOpensAndCancels(PickerButton picker, bool expectElevated)
    {
        // Arrange.
        using var app = _clip.OpenInApp();
        Assert.Equal(expectElevated, app.IsElevated);
        if (picker == PickerButton.SaveClip)
        {
            var advanced = app.OpenAdvancedSave();
            advanced.SelectOption("Keep as is (faster)");
            advanced.Close();
        }

        // Act.
        var dialog = app.OpenPicker(picker);
        dialog.Cancel();

        // Assert.
        Assert.False(app.HasExited, "The app exited after the picker closed.");
        var state = app.Page.ReadState();
        Assert.True(state.IsOpened, "The play button must stay enabled after the picker closes.");
        Assert.Equal(_clip.FileName, state.SelectedFileName);
    }
}
