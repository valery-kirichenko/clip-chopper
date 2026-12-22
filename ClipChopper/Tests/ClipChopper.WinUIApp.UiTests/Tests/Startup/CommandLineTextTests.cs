using ClipChopper.WinUIApp.UiTests.Platform;
using ClipChopper.WinUIApp.UiTests.Tests.Cases;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Startup;

public sealed class CommandLineTextTests
{
    public CommandLineTextTests()
    {
    }

    [Theory]
    [ClassData(typeof(CommandLineTokenCases))]
    public void QuotesOneToken(string token, string expected)
    {
        Assert.Equal(expected, CommandLineText.Join([token]));
    }

    [Fact]
    public void JoinsTokensWithOneSpace()
    {
        Assert.Equal(@"a ""b c""", CommandLineText.Join(["a", "b c"]));
    }
}
