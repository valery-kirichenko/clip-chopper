using System.Diagnostics;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.TestHost;

public sealed class MediaToolTests
{
    public MediaToolTests()
    {
    }

    [Fact]
    public void TimeoutStopsFFmpegEvenWhenItIgnoresStandardInput()
    {
        // A surviving encoder keeps the host job busy beyond the test boundary.
        var duration = 3 * (int)Math.Ceiling(UiTiming.Timeout.TotalSeconds);
        var command = $"-nostdin -v error -re -f lavfi -i color=size=16x16:rate=1:duration={duration} -f null -";
        var start = new ProcessStartInfo(TestClipFixture.FFmpegPath, command);

        Assert.Throws<TimeoutException>(() => MediaTool.Run(start, "real-time video", TimeSpan.FromMilliseconds(300)));
    }

    [Fact]
    public void ReturnsBothStreamsAndTheExitCode()
    {
        const string command = "/d /c echo output&echo diagnostic 1>&2&exit /b 17";
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), command);

        var result = MediaTool.Run(start, "output capture", UiTiming.Timeout);

        Assert.Equal(17, result.ExitCode);
        Assert.Equal("output", result.Output.Trim());
        Assert.Equal("diagnostic", result.Error.Trim());
    }
}
