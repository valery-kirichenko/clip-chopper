using ClipChopper.WinUIApp.UiTests.Driver;

namespace ClipChopper.WinUIApp.UiTests.Tests.Cases;

public sealed class PickerCases : List<object[]>
{
    public PickerCases()
    {
        Add([PickerButton.OpenFolder]);
        Add([PickerButton.TakeSnapshot]);
        Add([PickerButton.SaveClip]);
    }
}
