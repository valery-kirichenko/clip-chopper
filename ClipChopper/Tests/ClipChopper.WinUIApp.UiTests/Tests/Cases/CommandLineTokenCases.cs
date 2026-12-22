namespace ClipChopper.WinUIApp.UiTests.Tests.Cases;

public sealed class CommandLineTokenCases : List<object[]>
{
    public CommandLineTokenCases()
    {
        Add(["a", "a"]);
        Add([LaunchArgumentCases.ClipPath, @"""C:\some folder\клип.mp4"""]);
        Add([string.Empty, @""""""]);
        Add([@"a""b", @"""a\""b"""]);
        Add([@"C:\dir with space\", @"""C:\dir with space\\"""]);
        Add(["a\tb", "\"a\tb\""]);
        Add([@"say \""hi""", @"""say \\\""hi\"""""]);
    }
}
