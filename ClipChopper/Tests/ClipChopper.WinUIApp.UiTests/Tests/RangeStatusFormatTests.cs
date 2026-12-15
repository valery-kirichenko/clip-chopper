using ClipChopper.WinUIApp.Automation;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class RangeStatusFormatTests
{
    private const int StartMs = 2000;
    private const int StopMs = 7000;

    public RangeStatusFormatTests()
    {
    }

    [Fact]
    public void FormatsStartAndStop()
    {
        Assert.Equal("start=2000;stop=7000", RangeStatusFormat.Format(StartMs, StopMs));
    }

    [Fact]
    public void ParsesWhatFormatWrites()
    {
        var parsed = RangeStatusFormat.TryParse(RangeStatusFormat.Format(StartMs, StopMs), out var startMs, out var stopMs);

        Assert.True(parsed);
        Assert.Equal(StartMs, startMs);
        Assert.Equal(StopMs, stopMs);
    }

    [Theory]
    [InlineData("start=1")]
    [InlineData("stop=1")]
    [InlineData("start=a;stop=1")]
    [InlineData("start=1;stop")]
    [InlineData("start=1=2;stop=3")]
    public void RejectsBadStatus(string status)
    {
        Assert.False(RangeStatusFormat.TryParse(status, out _, out _));
    }
}
