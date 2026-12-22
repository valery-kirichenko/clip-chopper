using System.Diagnostics;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Platform;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.TestHost;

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
    public void ShutdownRejectsANonzeroExitEvenWhenTheJobIsEmpty()
    {
        const int exitCode = 17;
        using var editor = new Process
        {
            StartInfo = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), $"/d /c set /p ready=&exit /b {exitCode}")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
            },
        };
        Assert.True(editor.Start());
        using var job = KillOnCloseJob.Assign(editor);
        editor.StandardInput.WriteLine("ready");

        var failure = Assert.Throws<InvalidOperationException>(() => job.WaitForShutdown(editor, null, UiTiming.Timeout, UiTiming.PollInterval));
        Assert.Equal(exitCode, editor.ExitCode);
        Assert.Contains(exitCode.ToString(), failure.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(17)]
    public void ShutdownReportsAndStopsAChildThatOutlivesItsParent(int exitCode)
    {
        // The parent waits for job assignment. Its child inherits the input pipe.
        var shell = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        var command = $"/d /c set /p ready=&start \"\" /b \"{shell}\" /d /c set /p child=&exit /b {exitCode}";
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
        Assert.Equal(exitCode, parent.ExitCode);

        var error = Assert.Throws<TimeoutException>(() => job.WaitForShutdown(parent, null, TimeSpan.FromMilliseconds(300), UiTiming.PollInterval));
        if (exitCode != 0)
        {
            Assert.Contains($"0x{exitCode:X8}", error.Message);
        }
        else
        {
            job.WaitForShutdown(parent, null, TimeSpan.Zero, UiTiming.PollInterval);
        }
    }
}
