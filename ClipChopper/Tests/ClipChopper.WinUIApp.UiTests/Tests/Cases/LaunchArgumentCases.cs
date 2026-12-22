using ClipChopper.WinUIApp.CommandLine;

namespace ClipChopper.WinUIApp.UiTests.Tests.Cases;

public sealed class LaunchArgumentCases : List<object?[]>
{
    internal const string ClipPath = @"C:\some folder\клип.mp4";

    public LaunchArgumentCases()
    {
        AddCase(theme: LaunchTheme.Dark, openFile: null, exposeRange: false, uiTest: false);
        AddCase(theme: null, openFile: ClipPath, exposeRange: false, uiTest: false);
        AddCase(theme: null, openFile: null, exposeRange: true, uiTest: false);
        AddCase(theme: null, openFile: null, exposeRange: false, uiTest: true);
        AddCase(theme: LaunchTheme.Light, openFile: ClipPath, exposeRange: true, uiTest: true);
    }

    // xUnit v2 can discover these values separately but groups rows that pass a LaunchOptions record.
    private void AddCase(LaunchTheme? theme, string? openFile, bool exposeRange, bool uiTest)
    {
        Add([theme, openFile, exposeRange, uiTest]);
    }
}
