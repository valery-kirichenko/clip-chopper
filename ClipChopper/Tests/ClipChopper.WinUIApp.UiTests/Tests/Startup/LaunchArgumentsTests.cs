using ClipChopper.WinUIApp.CommandLine;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Tests.Cases;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Startup;

public sealed class LaunchArgumentsTests
{
    public LaunchArgumentsTests()
    {
    }

    [Fact]
    public void BuildsNoTokensForNormalStart()
    {
        Assert.Empty(LaunchArguments.From(new LaunchOptions()));
    }

    [Theory]
    [ClassData(typeof(LaunchArgumentCases))]
    public void ParserReadsWhatTheBuilderWrites(LaunchTheme? theme, string? openFile, bool exposeRange, bool uiTest)
    {
        // Arrange.
        var options = new LaunchOptions
        {
            Theme = theme,
            OpenFile = openFile,
            ExposeRange = exposeRange,
            UiTest = uiTest,
        };

        // Act.
        var arguments = LaunchArguments.From(options);

        // Assert.
        Assert.Equal(options, LaunchOptionsParser.Parse(arguments));
    }

    [Fact]
    public void BuildsTokensInFixedOrder()
    {
        const string openFile = "x";
        var options = new LaunchOptions { Theme = LaunchTheme.Dark, OpenFile = openFile, ExposeRange = true, UiTest = true };

        var arguments = LaunchArguments.From(options);

        Assert.Equal(
            [LaunchOptionNames.Theme, nameof(LaunchTheme.Dark), LaunchOptionNames.Open, openFile, LaunchOptionNames.ExposeRange, LaunchOptionNames.UiTest],
            arguments
        );
    }
}
