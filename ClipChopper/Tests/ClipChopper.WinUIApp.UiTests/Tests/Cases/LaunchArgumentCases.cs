using ClipChopper.WinUIApp.CommandLine;

namespace ClipChopper.WinUIApp.UiTests.Tests.Cases;

public sealed class LaunchArgumentCases : List<object?[]>
{
    internal const string ClipPath = @"C:\some folder\клип.mp4";

    public LaunchArgumentCases()
    {
        AddCase(theme: LaunchTheme.Dark);
        AddCase(openFile: ClipPath);
        AddCase(exposeRange: true);
        AddCase(uiTest: true);
        AddCase(theme: LaunchTheme.Light, openFile: ClipPath, exposeRange: true, uiTest: true);
    }

    // xUnit v2 can discover these values separately but groups rows that pass a LaunchOptions record.
    private void AddCase(LaunchTheme? theme = null, string? openFile = null, bool exposeRange = false, bool uiTest = false)
    {
        Add([theme, openFile, exposeRange, uiTest]);
    }
}
