using System.Diagnostics;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Platform;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class EditorShutdownTests
{
    public EditorShutdownTests()
    {
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheJobStaysActiveUntilTheChildAlsoExits(bool forceStop)
    {
        // The parent waits for job assignment. Its child inherits the input pipe.
        var shell = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        var command = $"/d /c set /p ready=&start \"\" /b \"{shell}\" /d /c set /p child=";
        using var parent = new Process
        {
            StartInfo = new ProcessStartInfo(shell, command)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
            },
        };
        Assert.True(parent.Start());
        using var job = KillOnCloseJob.Assign(parent);
        parent.StandardInput.WriteLine("start");
        Assert.True(parent.WaitForExit(UiTiming.Timeout));
        Assert.Equal(0, parent.ExitCode);
        Assert.False(job.WaitForExit(parent, TimeSpan.Zero, UiTiming.PollInterval));

        if (forceStop)
        {
            job.Terminate();
        }
        else
        {
            parent.StandardInput.Close();
        }
        Assert.True(job.WaitForExit(parent, UiTiming.Timeout, UiTiming.PollInterval));
    }

    [Fact]
    public void RequestsCloseBeforeWaitingForTheWholeJob()
    {
        var closed = false;
        var waited = false;
        EditorShutdown.Close(
            () => closed = true,
            timeout =>
            {
                Assert.True(closed);
                Assert.Equal(UiTiming.Timeout, timeout);
                waited = true;
                return true;
            },
            () => Assert.Fail("The app closed normally.")
        );
        Assert.True(waited);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReportsATimeoutEvenIfTheChildExitsAfterTheForcedStop(bool childExits)
    {
        var steps = new List<string>();
        var error = Assert.Throws<TimeoutException>(() => EditorShutdown.Close(
            requestClose: null,
            timeout =>
            {
                Assert.Equal(UiTiming.Timeout, timeout);
                steps.Add("wait");
                return steps.Count > 1 && childExits;
            },
            () => steps.Add("terminate")
        ));

        Assert.Equal(["wait", "terminate", "wait"], steps);
        Assert.Contains(childExits ? "forced stop" : "still active", error.Message);
    }
}
