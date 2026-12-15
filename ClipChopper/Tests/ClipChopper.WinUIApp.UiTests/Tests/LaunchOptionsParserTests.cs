using ClipChopper.WinUIApp.CommandLine;
using ClipChopper.WinUIApp.UiTests.Tests.Cases;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class LaunchOptionsParserTests
{
    private const string SamplePath = "x";

    public LaunchOptionsParserTests()
    {
    }

    [Fact]
    public void ReturnsNormalStartForNoArguments()
    {
        Assert.Equal(new LaunchOptions(), LaunchOptionsParser.Parse([]));
    }

    [Theory]
    [InlineData(LaunchTheme.Light)]
    [InlineData(LaunchTheme.Dark)]
    public void ReadsTheme(LaunchTheme theme)
    {
        var options = LaunchOptionsParser.Parse([LaunchOptionNames.Theme, theme.ToString()]);

        Assert.Equal(theme, options.Theme);
    }

    [Theory]
    [InlineData("dark", LaunchTheme.Dark)]
    [InlineData("LIGHT", LaunchTheme.Light)]
    public void ReadsThemeInAnyCase(string value, LaunchTheme expected)
    {
        var options = LaunchOptionsParser.Parse([LaunchOptionNames.Theme, value]);

        Assert.Equal(expected, options.Theme);
    }

    [Theory]
    [InlineData("Blue")]
    [InlineData("1")]
    [InlineData("Default")]
    public void IgnoresBadTheme(string value)
    {
        var options = LaunchOptionsParser.Parse([LaunchOptionNames.Theme, value]);

        Assert.Null(options.Theme);
    }

    [Theory]
    [InlineData(@"C:\a.mp4")]
    [InlineData(LaunchArgumentCases.ClipPath)]
    public void ReadsOpenPathAsOneToken(string path)
    {
        var options = LaunchOptionsParser.Parse([LaunchOptionNames.Open, path]);

        Assert.Equal(path, options.OpenFile);
    }

    [Fact]
    public void ReadsExposeRangeFlag()
    {
        var options = LaunchOptionsParser.Parse([LaunchOptionNames.ExposeRange]);

        Assert.True(options.ExposeRange);
    }

    [Fact]
    public void ReadsUiTestFlag()
    {
        var options = LaunchOptionsParser.Parse([LaunchOptionNames.UiTest]);

        Assert.True(options.UiTest);
    }

    [Fact]
    public void ReadsAllOptionsWhenFlagComesFirst()
    {
        AssertAllOptionsRead(
            LaunchOptionNames.ExposeRange,
            LaunchOptionNames.Open,
            SamplePath,
            LaunchOptionNames.Theme,
            nameof(LaunchTheme.Dark)
        );
    }

    [Fact]
    public void ReadsAllOptionsWhenFlagComesLast()
    {
        AssertAllOptionsRead(
            LaunchOptionNames.Theme,
            nameof(LaunchTheme.Dark),
            LaunchOptionNames.Open,
            SamplePath,
            LaunchOptionNames.ExposeRange
        );
    }

    [Theory]
    [InlineData(LaunchOptionNames.Theme)]
    [InlineData(LaunchOptionNames.Open)]
    public void IgnoresOptionWithoutValueAtTheEnd(string name)
    {
        Assert.Equal(new LaunchOptions(), LaunchOptionsParser.Parse([name]));
    }

    [Fact]
    public void ReadsNextOptionWhenThemeValueIsMissing()
    {
        var options = LaunchOptionsParser.Parse([LaunchOptionNames.Theme, LaunchOptionNames.Open, SamplePath]);

        Assert.Equal(new LaunchOptions { OpenFile = SamplePath }, options);
    }

    [Fact]
    public void ReadsNextOptionWhenOpenValueIsMissing()
    {
        var options = LaunchOptionsParser.Parse([LaunchOptionNames.Open, LaunchOptionNames.ExposeRange]);

        Assert.Equal(new LaunchOptions { ExposeRange = true }, options);
    }

    [Fact]
    public void IgnoresEmptyThemeValue()
    {
        var options = LaunchOptionsParser.Parse([LaunchOptionNames.Theme, string.Empty]);

        Assert.Null(options.Theme);
    }

    [Fact]
    public void IgnoresEmptyOpenPath()
    {
        var options = LaunchOptionsParser.Parse([LaunchOptionNames.Open, string.Empty]);

        Assert.Null(options.OpenFile);
    }

    [Fact]
    public void UsesLastOpenPathOfRepeatedOption()
    {
        const string lastPath = "b";
        var options = LaunchOptionsParser.Parse([LaunchOptionNames.Open, "a", LaunchOptionNames.Open, lastPath]);

        Assert.Equal(lastPath, options.OpenFile);
    }

    [Fact]
    public void UsesLastThemeOfRepeatedOption()
    {
        var options = LaunchOptionsParser.Parse([LaunchOptionNames.Theme, nameof(LaunchTheme.Light), LaunchOptionNames.Theme, nameof(LaunchTheme.Dark)]);

        Assert.Equal(LaunchTheme.Dark, options.Theme);
    }

    [Fact]
    public void KeepsEarlierThemeWhenLaterThemeIsBad()
    {
        var options = LaunchOptionsParser.Parse([LaunchOptionNames.Theme, nameof(LaunchTheme.Dark), LaunchOptionNames.Theme, "Blue"]);

        Assert.Equal(LaunchTheme.Dark, options.Theme);
    }

    [Fact]
    public void KeepsExposeRangeWhenFlagRepeats()
    {
        var options = LaunchOptionsParser.Parse([LaunchOptionNames.ExposeRange, LaunchOptionNames.ExposeRange]);

        Assert.True(options.ExposeRange);
    }

    [Theory]
    [InlineData("--unknown")]
    [InlineData("clip.mp4")]
    [InlineData("--open=clip.mp4")]
    public void IgnoresUnknownAndPositionalTokens(string token)
    {
        Assert.Equal(new LaunchOptions(), LaunchOptionsParser.Parse([token]));
    }

    [Fact]
    public void ComparesOptionNamesWithCase()
    {
        var options = LaunchOptionsParser.Parse([LaunchOptionNames.Open.ToUpperInvariant(), SamplePath]);

        Assert.Equal(new LaunchOptions(), options);
    }

    private static void AssertAllOptionsRead(params string[] arguments)
    {
        var options = LaunchOptionsParser.Parse(arguments);

        Assert.Equal(new LaunchOptions { Theme = LaunchTheme.Dark, OpenFile = SamplePath, ExposeRange = true }, options);
    }
}
