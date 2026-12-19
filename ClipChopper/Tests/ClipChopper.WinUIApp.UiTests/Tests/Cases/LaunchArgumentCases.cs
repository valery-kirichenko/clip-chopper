using ClipChopper.WinUIApp.CommandLine;

namespace ClipChopper.WinUIApp.UiTests.Tests.Cases;

public sealed class LaunchArgumentCases : List<object?[]>
{
    internal const string ClipPath = @"C:\some folder\клип.mp4";

    public LaunchArgumentCases()
    {
        // xUnit v2 groups rows that pass a LaunchOptions record.
        Add([LaunchTheme.Dark, null, false, false]);
        Add([null, ClipPath, false, false]);
        Add([null, null, true, false]);
        Add([null, null, false, true]);
        Add([LaunchTheme.Light, ClipPath, true, true]);
    }
}
