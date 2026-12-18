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

    [Fact]
    public void ASecondHostCannotJoinAnActiveRun()
    {
        using var host = Process.GetCurrentProcess();
        Assert.Throws<InvalidOperationException>(() => KillOnCloseJob.AssignHost(host));
    }

    [Fact]
    public void ShutdownReportsAndStopsAChildThatOutlivesItsParent()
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

        Assert.Throws<TimeoutException>(() => job.WaitForShutdown(parent, TimeSpan.FromMilliseconds(300), UiTiming.PollInterval));
        job.WaitForShutdown(parent, TimeSpan.Zero, UiTiming.PollInterval);
    }
}
