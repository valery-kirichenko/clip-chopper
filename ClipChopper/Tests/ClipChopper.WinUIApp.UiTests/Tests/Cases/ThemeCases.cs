using ClipChopper.WinUIApp.CommandLine;

namespace ClipChopper.WinUIApp.UiTests.Tests.Cases;

public sealed class ThemeCases : List<object[]>
{
    public ThemeCases()
    {
        Add([LaunchTheme.Light]);
        Add([LaunchTheme.Dark]);
    }
}
