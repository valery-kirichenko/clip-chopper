using System.Diagnostics;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class MediaToolTests
{
    public MediaToolTests()
    {
    }

    [Fact]
    public void AChildThatWaitsForInputCannotBlockTheRun()
    {
        // The child waits for input until the parent closes the pipe.
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /c set /p value=")
        {
            RedirectStandardInput = true,
        };

        Assert.Throws<TimeoutException>(() => MediaTool.Run(start, "input wait", TimeSpan.FromMilliseconds(100)));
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
