using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using ClipChopper.WinUIApp.UiTests.Tests.Cases;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Pickers;

[Collection("UI")]
public sealed class PickerTests : PickerTestsBase
{
    public PickerTests(TestClipFixture clip)
        : base(clip)
    {
    }

    [UiTheory]
    [ClassData(typeof(PickerCases))]
    public void OpensPicker(PickerButton picker)
    {
        AssertPickerOpensAndCancels(picker, expectElevated: false);
    }
}
