using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using ClipChopper.WinUIApp.UiTests.Tests.Cases;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Pickers;

[Collection("UI")]
public sealed class AdminPickerTests : PickerTestsBase
{
    public AdminPickerTests(TestClipFixture clip)
        : base(clip)
    {
    }

    /// <summary>
    /// Regression test for #60: as administrator, each file picker opens, and the app keeps running after Cancel.
    /// </summary>
    [AdminUiTheory]
    [ClassData(typeof(PickerCases))]
    public void OpensPickerAsAdministrator(PickerButton picker)
    {
        AssertPickerOpensAndCancels(picker, expectElevated: true);
    }
}
