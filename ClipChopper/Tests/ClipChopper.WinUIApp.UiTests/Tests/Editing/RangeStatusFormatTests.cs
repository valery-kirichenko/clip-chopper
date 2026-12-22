using ClipChopper.WinUIApp.UiTests.Driver;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Editing;

public sealed class RangeStatusFormatTests
{
    private const int StartMs = 2000;
    private const int StopMs = 7000;

    public RangeStatusFormatTests()
    {
    }

    [Fact]
    public void ReadsBothMarksFromTheSliderStatus()
    {
        Assert.Equal(new MarkedRange(StartMs, StopMs), MarkedRange.Parse("start=2000;stop=7000"));
    }

    [Theory]
    [InlineData("start=1")]
    [InlineData("stop=1")]
    [InlineData("start=a;stop=1")]
    [InlineData("start=1;stop")]
    [InlineData("start=1=2;stop=3")]
    public void RejectsBadStatus(string status)
    {
        Assert.Throws<FormatException>(() => MarkedRange.Parse(status));
    }
}
